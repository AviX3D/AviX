using System;
using System.Collections.Generic;
using System.Text;

namespace Avix.TrackMap.Core
{
    /// <summary>Constantes du protocole plugin &lt;-&gt; ESP32 (SPEC.md section 3).</summary>
    public static class Proto
    {
        public const byte Magic0 = 0x41, Magic1 = 0x54, Version = 1;
        public const int HeaderLen = 8, CrcLen = 2, MaxPayload = 1024;
        public const int UdpDevicePort = 51075, UdpHelloPort = 51076;

        public const byte Discover = 0x05, Ping = 0x20, Hello = 0x80, Ack = 0x81;
        public const byte TrackSelect = 0x04, TrackStatus = 0x82, TrackBegin = 0x01, TrackChunk = 0x02, TrackEnd = 0x03;
        public const byte Frame = 0x10, Settings = 0x11, Time = 0x12;

        // FRAME.flags
        public const byte FlagInSession = 1, FlagRival = 2, FlagBlue = 4, FlagYellowAll = 8, FlagPlayerInPit = 16;
        // FRAME.cars[].st
        public const byte StPlayer = 1, StRival = 2, StPit = 4, StSameClass = 8, StYellow = 16;

        public const int MaxCars = 64, MaxPoints = 1024, MaxChunkPoints = 100;
        public const int ZoneX0 = 2, ZoneX1 = 61, ZoneY0 = 12, ZoneY1 = 61;

        // ACK.status
        public const byte AckOk = 0, AckFormat = 1, AckUnknownTrack = 2, AckStorage = 3, AckBusy = 4;

        public static string TypeName(byte t)
        {
            switch (t)
            {
                case Discover: return "DISCOVER"; case Ping: return "PING"; case Hello: return "HELLO"; case Ack: return "ACK";
                case TrackSelect: return "TRACK_SELECT"; case TrackStatus: return "TRACK_STATUS"; case TrackBegin: return "TRACK_BEGIN";
                case TrackChunk: return "TRACK_CHUNK"; case TrackEnd: return "TRACK_END"; case Frame: return "FRAME";
                case Settings: return "SETTINGS"; case Time: return "TIME";
                default: return "0x" + t.ToString("X2");
            }
        }
    }

    public enum ParseResult { Ok, TooShort, BadMagic, BadVersion, BadLength, BadCrc }

    public sealed class Packet
    {
        public byte Type;
        public ushort Seq;
        public byte[] Payload = new byte[0];
    }

    public struct TrackPoint
    {
        public byte X, Y; public ushort Frac;
        public TrackPoint(int x, int y, int frac) { X = (byte)x; Y = (byte)y; Frac = (ushort)frac; }
    }

    public sealed class HelloInfo
    {
        public uint DeviceId; public byte FwMajor, FwMinor, Width, Height, Transport; public string Name = "";
        public string DeviceKey { get { return Fmt.Hex32(DeviceId); } }
    }
    public sealed class AckInfo { public byte AckedType; public ushort AckedSeq; public byte Status; }
    public sealed class TrackStatusInfo { public uint TrackId; public bool Present; public ushort PointCount; }

    public sealed class CarData
    {
        public ushort Frac; public byte Cls; public byte St;
        public CarData() { }
        public CarData(int frac, int cls, int st) { Frac = (ushort)frac; Cls = (byte)cls; St = (byte)st; }
    }

    public sealed class FrameData
    {
        public byte Flags, SectorYellow, PosMode, Position, Total;
        public string Label = "";
        public ushort Lap;
        public CarData[] Cars = new CarData[0];
        public uint LastLapMs;   // facultatif, en fin de FRAME : dernier tour (0 = rien a afficher)
        public byte LapFlags;    // bit0 : meilleur tour de la session
    }

    public sealed class DeviceSettings
    {
        public byte Brightness, IdleMode, ShowLap;
        public Rgb[] ClassColors = new Rgb[8];
        public Rgb Player, Rival, Track;
    }

    /// <summary>Ecriture little-endian.</summary>
    public sealed class ByteWriter
    {
        readonly List<byte> _b = new List<byte>();
        public ByteWriter U8(int v) { _b.Add((byte)v); return this; }
        public ByteWriter U16(int v) { _b.Add((byte)(v & 0xFF)); _b.Add((byte)((v >> 8) & 0xFF)); return this; }
        public ByteWriter U32(uint v) { for (int i = 0; i < 4; i++) _b.Add((byte)((v >> (8 * i)) & 0xFF)); return this; }
        public ByteWriter Bytes(byte[] d, int off, int n) { for (int i = 0; i < n; i++) _b.Add(d[off + i]); return this; }
        public ByteWriter Rgb(Rgb c) { _b.Add(c.R); _b.Add(c.G); _b.Add(c.B); return this; }
        /// <summary>Chaine ASCII (accents retires) zero-completee sur exactement n octets (tronquee si trop longue).</summary>
        public ByteWriter FixedString(string s, int n)
        {
            string a = Ascii.Fold(s ?? "");
            for (int i = 0; i < n; i++) _b.Add(i < a.Length ? (byte)a[i] : (byte)0);
            return this;
        }
        public int Length { get { return _b.Count; } }
        public byte[] ToArray() { return _b.ToArray(); }
    }

    /// <summary>Lecture little-endian avec controle de bornes (jette FormatException si trop court).</summary>
    public sealed class ByteReader
    {
        readonly byte[] _d; int _p; readonly int _end;
        public ByteReader(byte[] d) { _d = d; _p = 0; _end = d.Length; }
        void Need(int n) { if (_p + n > _end) throw new FormatException("payload trop court"); }
        public byte U8() { Need(1); return _d[_p++]; }
        public ushort U16() { Need(2); ushort v = (ushort)(_d[_p] | (_d[_p + 1] << 8)); _p += 2; return v; }
        public uint U32() { Need(4); uint v = (uint)_d[_p] | ((uint)_d[_p + 1] << 8) | ((uint)_d[_p + 2] << 16) | ((uint)_d[_p + 3] << 24); _p += 4; return v; }
        public Rgb Rgb() { Need(3); var c = new Rgb(_d[_p], _d[_p + 1], _d[_p + 2]); _p += 3; return c; }
        public string FixedString(int n)
        {
            Need(n);
            int len = 0; while (len < n && _d[_p + len] != 0) len++;
            string s = Encoding.UTF8.GetString(_d, _p, len); _p += n; return s;
        }
        public int Remaining { get { return _end - _p; } }
    }

    /// <summary>Encodage / decodage des paquets et des payloads.</summary>
    public static class Wire
    {
        public static byte[] Build(byte type, ushort seq, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            if (payload.Length > Proto.MaxPayload) throw new ArgumentException("payload > 1024");
            int n = Proto.HeaderLen + payload.Length;
            var b = new byte[n + Proto.CrcLen];
            b[0] = Proto.Magic0; b[1] = Proto.Magic1; b[2] = Proto.Version; b[3] = type;
            b[4] = (byte)(seq & 0xFF); b[5] = (byte)(seq >> 8);
            b[6] = (byte)(payload.Length & 0xFF); b[7] = (byte)(payload.Length >> 8);
            Array.Copy(payload, 0, b, Proto.HeaderLen, payload.Length);
            ushort crc = Crc16.Ccitt(b, 0, n);
            b[n] = (byte)(crc & 0xFF); b[n + 1] = (byte)(crc >> 8);
            return b;
        }

        public static ParseResult TryParse(byte[] buf, int off, int len, out Packet p)
        {
            p = null;
            if (buf == null || len < Proto.HeaderLen + Proto.CrcLen) return ParseResult.TooShort;
            if (buf[off] != Proto.Magic0 || buf[off + 1] != Proto.Magic1) return ParseResult.BadMagic;
            if (buf[off + 2] != Proto.Version) return ParseResult.BadVersion;
            int plen = buf[off + 6] | (buf[off + 7] << 8);
            if (plen > Proto.MaxPayload || len != Proto.HeaderLen + plen + Proto.CrcLen) return ParseResult.BadLength;
            int n = Proto.HeaderLen + plen;
            ushort crc = Crc16.Ccitt(buf, off, n);
            ushort got = (ushort)(buf[off + n] | (buf[off + n + 1] << 8));
            if (crc != got) return ParseResult.BadCrc;
            p = new Packet { Type = buf[off + 3], Seq = (ushort)(buf[off + 4] | (buf[off + 5] << 8)), Payload = new byte[plen] };
            Array.Copy(buf, off + Proto.HeaderLen, p.Payload, 0, plen);
            return ParseResult.Ok;
        }

        public static ParseResult TryParse(byte[] buf, out Packet p) { return TryParse(buf, 0, buf == null ? 0 : buf.Length, out p); }

        // ------------------------------------------------------------------ payloads P -> E

        public static byte[] TrackSelectPayload(uint trackId) { return new ByteWriter().U32(trackId).ToArray(); }

        public static byte[] TrackBeginPayload(uint trackId, int pointCount, int s1End, int s2End, string name)
        {
            return new ByteWriter().U32(trackId).U16(pointCount).U16(s1End).U16(s2End).FixedString(name, 24).ToArray();
        }

        public static byte[] TrackChunkPayload(uint trackId, int offset, TrackPoint[] pts, int start, int count)
        {
            if (count < 1 || count > Proto.MaxChunkPoints) throw new ArgumentException("count 1..100");
            var w = new ByteWriter().U32(trackId).U16(offset).U8(count);
            for (int i = 0; i < count; i++) { var p = pts[start + i]; w.U8(p.X).U8(p.Y).U16(p.Frac); }
            return w.ToArray();
        }

        public static byte[] TrackEndPayload(uint trackId, ushort pointsCrc) { return new ByteWriter().U32(trackId).U16(pointsCrc).ToArray(); }

        public static byte[] FramePayload(FrameData f)
        {
            var cars = f.Cars ?? new CarData[0];
            int n = Math.Min(cars.Length, Proto.MaxCars);
            var w = new ByteWriter().U8(f.Flags).U8(f.SectorYellow).U8(f.PosMode).U8(f.Position).U8(f.Total)
                .FixedString(f.Label, 4).U16(f.Lap).U8(n);
            for (int i = 0; i < n; i++) w.U16(cars[i].Frac).U8(cars[i].Cls).U8(cars[i].St);
            if (f.LastLapMs != 0) w.U32(f.LastLapMs).U8(f.LapFlags);   // extension facultative : absente = trame d'origine
            return w.ToArray();
        }

        public static byte[] SettingsPayload(DeviceSettings s)
        {
            var w = new ByteWriter().U8(s.Brightness).U8(s.IdleMode).U8(s.ShowLap);
            for (int i = 0; i < 8; i++) w.Rgb(s.ClassColors[i]);
            w.Rgb(s.Player).Rgb(s.Rival).Rgb(s.Track);
            return w.ToArray();
        }

        public static byte[] TimePayload(uint localEpoch) { return new ByteWriter().U32(localEpoch).ToArray(); }

        // ------------------------------------------------------------------ payloads E -> P (decodage) et P -> E (decodage, pour les tests)

        public static bool TryParseHello(byte[] pl, out HelloInfo h)
        {
            h = null;
            try
            {
                var r = new ByteReader(pl);
                var x = new HelloInfo { DeviceId = r.U32(), FwMajor = r.U8(), FwMinor = r.U8(), Width = r.U8(), Height = r.U8(), Transport = r.U8() };
                x.Name = r.FixedString(16);
                h = x; return true;
            }
            catch (FormatException) { return false; }
        }

        public static bool TryParseAck(byte[] pl, out AckInfo a)
        {
            a = null;
            try { var r = new ByteReader(pl); a = new AckInfo { AckedType = r.U8(), AckedSeq = r.U16(), Status = r.U8() }; return true; }
            catch (FormatException) { return false; }
        }

        public static bool TryParseTrackStatus(byte[] pl, out TrackStatusInfo s)
        {
            s = null;
            try { var r = new ByteReader(pl); s = new TrackStatusInfo { TrackId = r.U32(), Present = r.U8() == 1, PointCount = r.U16() }; return true; }
            catch (FormatException) { return false; }
        }

        public static byte[] HelloPayload(HelloInfo h)
        {
            return new ByteWriter().U32(h.DeviceId).U8(h.FwMajor).U8(h.FwMinor).U8(h.Width).U8(h.Height).U8(h.Transport).FixedString(h.Name, 16).ToArray();
        }
        public static byte[] AckPayload(byte ackedType, ushort ackedSeq, byte status) { return new ByteWriter().U8(ackedType).U16(ackedSeq).U8(status).ToArray(); }
        public static byte[] TrackStatusPayload(uint id, bool present, int count) { return new ByteWriter().U32(id).U8(present ? 1 : 0).U16(count).ToArray(); }

        public static bool TryParseFrame(byte[] pl, out FrameData f)
        {
            f = null;
            try
            {
                var r = new ByteReader(pl);
                var x = new FrameData { Flags = r.U8(), SectorYellow = r.U8(), PosMode = r.U8(), Position = r.U8(), Total = r.U8() };
                x.Label = r.FixedString(4); x.Lap = r.U16();
                int n = r.U8();
                if (n > Proto.MaxCars || (r.Remaining != n * 4 && r.Remaining != n * 4 + 5)) return false;
                x.Cars = new CarData[n];
                for (int i = 0; i < n; i++) x.Cars[i] = new CarData { Frac = r.U16(), Cls = r.U8(), St = r.U8() };
                if (r.Remaining >= 5) { x.LastLapMs = r.U32(); x.LapFlags = r.U8(); }
                f = x; return true;
            }
            catch (FormatException) { return false; }
        }

        public static bool TryParseSettings(byte[] pl, out DeviceSettings s)
        {
            s = null;
            try
            {
                var r = new ByteReader(pl);
                var x = new DeviceSettings { Brightness = r.U8(), IdleMode = r.U8(), ShowLap = r.U8() };
                for (int i = 0; i < 8; i++) x.ClassColors[i] = r.Rgb();
                x.Player = r.Rgb(); x.Rival = r.Rgb(); x.Track = r.Rgb();
                if (r.Remaining != 0) return false;
                s = x; return true;
            }
            catch (FormatException) { return false; }
        }

        public static bool TryParseTrackBegin(byte[] pl, out uint id, out int count, out int s1, out int s2, out string name)
        {
            id = 0; count = s1 = s2 = 0; name = null;
            try
            {
                var r = new ByteReader(pl);
                id = r.U32(); count = r.U16(); s1 = r.U16(); s2 = r.U16(); name = r.FixedString(24);
                return r.Remaining == 0;
            }
            catch (FormatException) { return false; }
        }

        public static bool TryParseTrackChunk(byte[] pl, out uint id, out int offset, out TrackPoint[] pts)
        {
            id = 0; offset = 0; pts = null;
            try
            {
                var r = new ByteReader(pl);
                id = r.U32(); offset = r.U16(); int n = r.U8();
                if (n < 1 || n > Proto.MaxChunkPoints || r.Remaining != n * 4) return false;
                pts = new TrackPoint[n];
                for (int i = 0; i < n; i++) { byte x = r.U8(), y = r.U8(); ushort f = r.U16(); pts[i] = new TrackPoint { X = x, Y = y, Frac = f }; }
                return true;
            }
            catch (FormatException) { return false; }
        }

        public static bool TryParseTrackEnd(byte[] pl, out uint id, out ushort crc)
        {
            id = 0; crc = 0;
            try { var r = new ByteReader(pl); id = r.U32(); crc = r.U16(); return r.Remaining == 0; }
            catch (FormatException) { return false; }
        }

        /// <summary>trackId = FNV-1a 32 bits de la chaine UTF-8 « jeu|circuit|trace ».</summary>
        public static uint Fnv1a(string s)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(s ?? ""))
            {
                h ^= b;
                h *= 16777619;
            }
            return h;
        }

        public static uint TrackId(string game, string circuit, string layout) { return Fnv1a((game ?? "") + "|" + (circuit ?? "") + "|" + (layout ?? "")); }

        /// <summary>CRC-16/CCITT-FALSE de tous les triplets {x,y,frac} (4 octets, frac little-endian) dans l'ordre des index.</summary>
        public static ushort PointsCrc(TrackPoint[] pts)
        {
            ushort crc = Crc16.Init;
            var b = new byte[4];
            for (int i = 0; i < pts.Length; i++)
            {
                b[0] = pts[i].X; b[1] = pts[i].Y; b[2] = (byte)(pts[i].Frac & 0xFF); b[3] = (byte)(pts[i].Frac >> 8);
                crc = Crc16.Update(crc, b, 0, 4);
            }
            return crc;
        }
    }
}
