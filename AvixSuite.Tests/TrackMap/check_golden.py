#!/usr/bin/env python3
"""Verification INDEPENDANTE de golden_packets.json (aucun code C# reutilise) : CRC, COBS, structure, pointsCrc.
Usage : python3 check_golden.py [golden_packets.json]
Peut aussi servir de modele pour les tests du firmware."""
import json, struct, sys

def crc16(data, crc=0xFFFF):
    for b in data:
        crc ^= b << 8
        for _ in range(8):
            crc = ((crc << 1) ^ 0x1021) & 0xFFFF if crc & 0x8000 else (crc << 1) & 0xFFFF
    return crc

def cobs_encode(data):
    out = bytearray([0]); ci = 0; code = 1; i = 0
    while i < len(data):
        if code != 0xFF:
            b = data[i]; i += 1
            if b != 0: out.append(b); code += 1; continue
        out[ci] = code; ci = len(out); out.append(0); code = 1
    out[ci] = code
    return bytes(out)

def cobs_decode(enc):
    out = bytearray(); i = 0
    while i < len(enc):
        code = enc[i]; i += 1
        if code == 0 or i + code - 1 > len(enc): raise ValueError('cobs invalide')
        out += enc[i:i + code - 1]; i += code - 1
        if code < 0xFF and i < len(enc): out.append(0)
    return bytes(out)

def parse(raw):
    """Renvoie (type, seq, payload) ou None si invalide (magic, version, len, crc)."""
    if len(raw) < 10 or raw[0:2] != b'AT' or raw[2] != 1: return None
    ln = struct.unpack_from('<H', raw, 6)[0]
    if ln > 1024 or len(raw) != 8 + ln + 2: return None
    if crc16(raw[:8 + ln]) != struct.unpack_from('<H', raw, 8 + ln)[0]: return None
    return raw[3], struct.unpack_from('<H', raw, 4)[0], raw[8:8 + ln]

def main(path):
    g = json.load(open(path)); errors = []
    def check(c, msg):
        if not c: errors.append(msg)
    check(crc16(b'123456789') == 0x29B1, 'CRC vecteur 123456789')
    for v in g['cobs_vectors']:
        raw = bytes.fromhex(v['raw_hex']); enc = bytes.fromhex(v['cobs_hex'])
        check(cobs_encode(raw) == enc, 'cobs vecteur ' + v['name'])
        check(cobs_decode(enc) == raw, 'cobs decodage ' + v['name'])
    t = g['track']; pts = [tuple(int(x) for x in s.split(',')) for s in t['points_x_y_frac']]
    blob = b''.join(struct.pack('<BBH', *p) for p in pts)
    check(crc16(blob) == int(t['pointsCrc'], 16), 'track.pointsCrc')
    check(len(pts) == t['pointCount'], 'track.pointCount')
    check(all(2 <= x <= 61 and 12 <= y <= 61 for x, y, _ in pts), 'points dans la zone')
    check(len(set((x, y) for x, y, _ in pts)) == len(pts), 'pixels distincts')
    check(all(pts[i][2] <= pts[i + 1][2] for i in range(len(pts) - 1)) and pts[0][2] == 0, 'frac non decroissant, index 0 a 0')
    chunks = {}; end_crc = None; begin = None
    for p in g['packets']:
        raw = bytes.fromhex(p['hex']); r = parse(raw)
        check((r is not None) == p['valid'], p['name'] + ' : validite')
        enc = bytes.fromhex(p['cobs_hex'])
        check(enc[-1] == 0 and 0 not in enc[:-1] and cobs_encode(raw) + b'\0' == enc, p['name'] + ' : COBS+0x00')
        check(cobs_decode(enc[:-1]) == raw, p['name'] + ' : decodage COBS')
        if r is None: continue
        typ, seq, pl = r
        check(typ == int(p['type'], 16) and seq == p['seq'], p['name'] + ' : type/seq')
        if typ == 0x10 and p['name'].startswith('frame'):
            n = pl[11]; check(len(pl) == 12 + 4 * n and n <= 64, p['name'] + ' : taille FRAME'); check(n == len(p['decoded']['cars']), p['name'] + ' : nombre de voitures')
        if typ == 0x11: check(len(pl) == 36, p['name'] + ' : taille SETTINGS')
        if typ == 0x12: check(len(pl) == 4, p['name'] + ' : taille TIME')
        if typ == 0x01:
            begin = struct.unpack_from('<IHHH', pl); check(len(pl) == 34 and pl[10:].rstrip(b'\0').decode('ascii') == p['decoded']['name'], 'TRACK_BEGIN')
        if typ == 0x02:
            tid, off, cnt = struct.unpack_from('<IHB', pl); check(len(pl) == 7 + 4 * cnt and 1 <= cnt <= 100, 'TRACK_CHUNK taille')
            for i in range(cnt): chunks[off + i] = struct.unpack_from('<BBH', pl, 7 + 4 * i)
        if typ == 0x03: end_crc = struct.unpack_from('<IH', pl)[1]
        if typ == 0x80: check(len(pl) == 25, 'HELLO taille')
        if typ == 0x81: check(len(pl) == 4, 'ACK taille')
        if typ == 0x82: check(len(pl) == 7, 'TRACK_STATUS taille')
    check(begin is not None and begin[1] == len(pts), 'TRACK_BEGIN : pointCount')
    check([chunks.get(i) for i in range(len(pts))] == pts, 'les TRACK_CHUNK recomposent exactement les points')
    check(end_crc == crc16(blob), 'TRACK_END.pointsCrc = CRC des triplets')
    if errors:
        print('ECHEC :'); [print('  -', e) for e in errors]; return 1
    print('golden_packets.json : %d paquets verifies de facon independante (CRC, COBS, structure, pointsCrc) : OK' % len(g['packets']))
    return 0

if __name__ == '__main__':
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else 'golden_packets.json'))
