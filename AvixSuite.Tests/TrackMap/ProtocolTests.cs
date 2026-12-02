using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    static class ProtocolTests
    {
        // Octets attendus : calcules par une implementation independante (Python, struct + CRC bit a bit) depuis SPEC.md section 3.
        // En-tete a la main : 41 54 | 01 | type | seq LE | len LE | payload | crc LE.
        public const string PingHex = "4154012001000000CC90";
        public const string DiscoverHex = "4154010502010000C317";
        public const string SelectHex = "4154010407000400EFBEADDE1BDC";
        public const string BeginHex = "41540101030222007856341205005555AAAA4C65204D616E732032346800000000000000000000000000A36A";
        public const string ChunkHex = "4154010204021B0078563412000005020C00003D0C00403D3D0080023D00C01F25FFFF32A4";
        public const string EndHex = "415401030502060078563412D068D5EC";
        public const string FrameHex = "41540110000318000702010E1447543300230103001002093412020AFFFF0504B605";
        public const string SettingsHex = "415401110103240080000178C8FF3C6EFFFF8214FFD00030D070A0A0A0C060FFFFFFFFC1C107FF00C8464A5A9B40";
        public const string TimeHex = "41540112020304003D2C1B6A9745";
        public const string HelloHex = "4154018005001900C3B2A1000102404000415649582D544D2D3141324200000000A553";
        public const string AckHex = "41540181060004000204020017F0";
        public const string TrackStatusHex = "4154018208000700785634120105008D71";

        public static readonly TrackPoint[] Pts5 = { new TrackPoint(2, 12, 0), new TrackPoint(61, 12, 16384), new TrackPoint(61, 61, 32768), new TrackPoint(2, 61, 49152), new TrackPoint(31, 37, 65535) };

        public static FrameData SampleFrame()
        {
            return new FrameData
            {
                Flags = 0x07, SectorYellow = 0x02, PosMode = 1, Position = 14, Total = 20, Label = "GT3", Lap = 291,
                Cars = new[] { new CarData(0x1000, 2, 0x09), new CarData(0x1234, 2, 0x0A), new CarData(0xFFFF, 5, 0x04) }
            };
        }

        public static DeviceSettings DefaultSettings()
        {
            var d = new DeviceSettings { Brightness = 128, IdleMode = 0, ShowLap = 1 };
            string[] cols = { "78C8FF", "3C6EFF", "FF8214", "FFD000", "30D070", "A0A0A0", "C060FF", "FFFFFF" };
            for (int i = 0; i < 8; i++) d.ClassColors[i] = Rgb.Parse(cols[i], new Rgb());
            d.Player = Rgb.Parse("C1C107", new Rgb()); d.Rival = Rgb.Parse("FF00C8", new Rgb()); d.Track = Rgb.Parse("464A5A", new Rgb());
            return d;
        }

        public static void Run()
        {
            T.Section("CRC-16/CCITT-FALSE");
            var v = Encoding.ASCII.GetBytes("123456789");
            T.True(Crc16.Ccitt(v) == 0x29B1, "CRC(\"123456789\") = 0x29B1");
            T.True(Crc16.Ccitt(new byte[0]) == 0xFFFF, "CRC(vide) = init 0xFFFF");
            T.True(Crc16.Update(Crc16.Update(0xFFFF, v, 0, 4), v, 4, 5) == 0x29B1, "CRC incremental = CRC d'un bloc");
            T.True(Crc16.Ccitt(new byte[] { 0x00 }) == 0xE1F0, "CRC(00) = 0xE1F0 (valeur connue CCITT-FALSE)");

            T.Section("COBS");
            CobsVec("00", "0101"); CobsVec("0000", "010101"); CobsVec("001100", "01021101");
            CobsVec("11220033", "0311220233"); CobsVec("11223344", "0511223344"); CobsVec("11000000", "0211010101");
            var b254 = Enumerable.Range(1, 254).Select(i => (byte)i).ToArray();
            T.Eq("FF" + T.Hex(b254), T.Hex(Cobs.Encode(b254)), "254 octets non nuls -> FF + donnees (bloc plein)");
            var z254 = new byte[] { 0 }.Concat(b254).ToArray();
            T.Eq("01FF" + T.Hex(b254), T.Hex(Cobs.Encode(z254)), "00 + 254 octets (vecteur Wikipedia 00..FE) -> 01 FF 01..FE");
            var b255 = Enumerable.Range(1, 255).Select(i => (byte)i).ToArray();
            T.Eq("FF" + T.Hex(b254) + "02FF", T.Hex(Cobs.Encode(b255)), "01..FF (255 octets, vecteur Wikipedia) -> FF 01..FE 02 FF");
            var c = Enumerable.Range(2, 254).Select(i => (byte)i).Concat(new byte[] { 0 }).ToArray();
            T.Eq("FF" + T.Hex(Enumerable.Range(2, 254).Select(i => (byte)i).ToArray()) + "0101", T.Hex(Cobs.Encode(c)), "02..FF,00 (vecteur Wikipedia) -> FF 02..FF 01 01");
            var d3 = Enumerable.Range(3, 253).Select(i => (byte)i).Concat(new byte[] { 0, 1 }).ToArray();
            T.Eq("FE" + T.Hex(Enumerable.Range(3, 253).Select(i => (byte)i).ToArray()) + "0201", T.Hex(Cobs.Encode(d3)), "03..FF,00,01 (vecteur Wikipedia) -> FE 03..FF 02 01");
            // decodage : accepte aussi la forme avec 01 final (PacketSerial)
            byte[] dec;
            T.True(Cobs.TryDecode(T.FromHex("FF" + T.Hex(b254) + "01"), out dec) && dec.SequenceEqual(b254), "decodeur accepte la forme avec 01 final apres un bloc plein");
            T.True(!Cobs.TryDecode(new byte[] { 0x05, 1, 2 }, out dec), "bloc tronque refuse");
            T.True(!Cobs.TryDecode(new byte[] { 0x03, 1, 0, 2 }, out dec), "zero dans le bloc refuse");
            T.True(!Cobs.TryDecode(new byte[] { 0x00, 1 }, out dec), "code 0 refuse");
            // aller-retour aleatoire (zeros frequents, longues series sans zero)
            var rnd = new Random(42); bool allOk = true; int tested = 0;
            for (int it = 0; it < 3000 && allOk; it++)
            {
                int len = rnd.Next(0, it % 10 == 0 ? 1200 : 40);
                var data = new byte[len]; int mode = it % 4;
                for (int i = 0; i < len; i++) data[i] = mode == 0 ? (byte)rnd.Next(0, 256) : (mode == 1 ? (byte)(rnd.Next(0, 20) == 0 ? 0 : rnd.Next(1, 256)) : (mode == 2 ? (byte)(rnd.Next(0, 3) == 0 ? 0 : 7) : (byte)rnd.Next(1, 256)));
                var e = Cobs.Encode(data);
                if (e.Any(x => x == 0)) allOk = false;
                if (e.Length > len + len / 254 + 1) allOk = false;
                byte[] back; if (!Cobs.TryDecode(e, out back) || !back.SequenceEqual(data)) allOk = false;
                tested++;
            }
            T.True(allOk, "aller-retour COBS sur " + tested + " blocs aleatoires (jamais de 0 dans le code, surcharge <= 1 octet / 254)");
            // flux serie : bruit + paquets, delimiteur 0x00
            {
                var got = new List<byte[]>(); var sd = new CobsStreamDecoder(); sd.PacketDecoded += p => got.Add(p);
                var p1 = Wire.Build(Proto.Ping, 1, null); var p2 = Wire.Build(Proto.Frame, 2, Wire.FramePayload(SampleFrame()));
                var stream = new List<byte>(); stream.AddRange(Encoding.ASCII.GetBytes("boot log\r\n")); stream.Add(0);
                stream.AddRange(Cobs.EncodeFramed(p1)); stream.AddRange(Cobs.EncodeFramed(p2)); stream.Add(0); stream.Add(0);
                var arr = stream.ToArray();
                for (int i = 0; i < arr.Length; i += 3) sd.Push(arr, i, Math.Min(3, arr.Length - i));   // arrivee par morceaux de 3 octets
                T.True(got.Count == 2 && got[0].SequenceEqual(p1) && got[1].SequenceEqual(p2), "flux serie : 2 paquets retrouves malgre du bruit texte et des 0x00 vides");
            }

            T.Section("FNV-1a 32 et trackId");
            T.True(Wire.Fnv1a("") == 0x811C9DC5, "FNV1a(\"\") = 811C9DC5");
            T.True(Wire.Fnv1a("a") == 0xE40C292C, "FNV1a(\"a\") = E40C292C");
            T.True(Wire.Fnv1a("foobar") == 0xBF9CF968, "FNV1a(\"foobar\") = BF9CF968");
            T.True(Wire.TrackId("LMU", "Le Mans", "24h") == Wire.Fnv1a("LMU|Le Mans|24h"), "trackId = FNV-1a de \"jeu|circuit|trace\"");
            T.True(Wire.Fnv1a("é") == Wire.Fnv1a(Encoding.UTF8.GetString(new byte[] { 0xC3, 0xA9 })) && Wire.Fnv1a("é") != Wire.Fnv1a("e"), "FNV sur les octets UTF-8");

            T.Section("Octets exacts des paquets P -> E");
            T.Eq(PingHex, T.Hex(Wire.Build(Proto.Ping, 1, null)), "PING seq 1");
            T.Eq(DiscoverHex, T.Hex(Wire.Build(Proto.Discover, 0x0102, null)), "DISCOVER seq 0x0102");
            T.Eq(SelectHex, T.Hex(Wire.Build(Proto.TrackSelect, 7, Wire.TrackSelectPayload(0xDEADBEEF))), "TRACK_SELECT");
            T.Eq(BeginHex, T.Hex(Wire.Build(Proto.TrackBegin, 0x0203, Wire.TrackBeginPayload(0x12345678, 5, 21845, 43690, "Le Mans 24h"))), "TRACK_BEGIN (nom zero-complete sur 24 octets)");
            T.Eq(ChunkHex, T.Hex(Wire.Build(Proto.TrackChunk, 0x0204, Wire.TrackChunkPayload(0x12345678, 0, Pts5, 0, 5))), "TRACK_CHUNK 5 points");
            T.True(Wire.PointsCrc(Pts5) == 0x68D0, "pointsCrc des 5 points = 0x68D0 (CRC de 5 x {x,y,frac LE})");
            T.Eq(EndHex, T.Hex(Wire.Build(Proto.TrackEnd, 0x0205, Wire.TrackEndPayload(0x12345678, Wire.PointsCrc(Pts5)))), "TRACK_END avec pointsCrc");
            T.Eq(FrameHex, T.Hex(Wire.Build(Proto.Frame, 0x0300, Wire.FramePayload(SampleFrame()))), "FRAME avec 3 voitures");
            T.Eq(SettingsHex, T.Hex(Wire.Build(Proto.Settings, 0x0301, Wire.SettingsPayload(DefaultSettings()))), "SETTINGS (palette par defaut)");
            T.Eq(TimeHex, T.Hex(Wire.Build(Proto.Time, 0x0302, Wire.TimePayload(0x6A1B2C3D))), "TIME");
            // longueurs de payload de la spec
            T.True(Wire.FramePayload(SampleFrame()).Length == 12 + 3 * 4, "FRAME : 12 octets + 4 par voiture");
            T.True(Wire.SettingsPayload(DefaultSettings()).Length == 3 + 24 + 9, "SETTINGS : 36 octets");
            T.True(Wire.TrackBeginPayload(1, 1, 1, 2, "x").Length == 34, "TRACK_BEGIN : 34 octets");

            T.Section("Decodage des paquets E -> P et rejets");
            Packet p;
            T.True(Wire.TryParse(T.FromHex(HelloHex), out p) == ParseResult.Ok && p.Type == Proto.Hello && p.Seq == 5, "HELLO : en-tete");
            HelloInfo h; T.True(Wire.TryParseHello(p.Payload, out h) && h.DeviceId == 0x00A1B2C3 && h.FwMajor == 1 && h.FwMinor == 2 && h.Width == 64 && h.Height == 64 && h.Transport == 0 && h.Name == "AVIX-TM-1A2B", "HELLO : deviceId, firmware 1.2, 64x64, Wi-Fi, nom");
            T.True(Wire.TryParse(T.FromHex(AckHex), out p) == ParseResult.Ok && p.Type == Proto.Ack, "ACK : parse");
            AckInfo ak; T.True(Wire.TryParseAck(p.Payload, out ak) && ak.AckedType == 0x02 && ak.AckedSeq == 0x0204 && ak.Status == 0, "ACK : type, seq, status");
            T.True(Wire.TryParse(T.FromHex(TrackStatusHex), out p) == ParseResult.Ok, "TRACK_STATUS : parse");
            TrackStatusInfo ts; T.True(Wire.TryParseTrackStatus(p.Payload, out ts) && ts.TrackId == 0x12345678 && ts.Present && ts.PointCount == 5, "TRACK_STATUS : id, present, 5 points");
            T.True(Wire.TryParse(T.FromHex(FrameHex), out p) == ParseResult.Ok, "FRAME : parse");
            FrameData fr; T.True(Wire.TryParseFrame(p.Payload, out fr) && fr.Position == 14 && fr.Total == 20 && fr.Label == "GT3" && fr.Lap == 291 && fr.Cars.Length == 3 && fr.Cars[1].Frac == 0x1234 && fr.Cars[2].Cls == 5 && fr.Cars[0].St == 9, "FRAME : champs relus");
            byte[] bad = T.FromHex(PingHex);
            var b1 = (byte[])bad.Clone(); b1[0] = 0x42; T.True(Wire.TryParse(b1, out p) == ParseResult.BadMagic, "magic invalide rejete");
            b1 = (byte[])bad.Clone(); b1[2] = 2; T.True(Wire.TryParse(b1, out p) == ParseResult.BadVersion, "version invalide rejetee");
            b1 = (byte[])bad.Clone(); b1[8] ^= 1; T.True(Wire.TryParse(b1, out p) == ParseResult.BadCrc, "CRC invalide rejete");
            b1 = (byte[])bad.Clone(); b1[6] = 3; T.True(Wire.TryParse(b1, out p) == ParseResult.BadLength, "len incoherent rejete");
            T.True(Wire.TryParse(new byte[5], out p) == ParseResult.TooShort, "paquet trop court rejete");
            var big = new byte[Proto.HeaderLen + 1025 + 2]; big[0] = 0x41; big[1] = 0x54; big[2] = 1; big[6] = 0x01; big[7] = 0x04;
            T.True(Wire.TryParse(big, out p) == ParseResult.BadLength, "len > 1024 rejete");
            var longpl = new byte[1024];
            var lp = Wire.Build(Proto.Frame, 1, longpl); T.True(lp.Length == 1034 && Wire.TryParse(lp, out p) == ParseResult.Ok, "payload de 1024 octets accepte");
            bool threw = false; try { Wire.Build(Proto.Frame, 1, new byte[1025]); } catch (ArgumentException) { threw = true; }
            T.True(threw, "payload de 1025 octets refuse a l'encodage");

            T.Section("Chaines et plafonds");
            T.Eq("4C65204D616E7320E9", T.Hex(Encoding.GetEncoding("iso-8859-1").GetBytes("Le Mans é")), "(reference latin-1)");
            var nm = Wire.TrackBeginPayload(1, 1, 1, 2, "Circuit de la Sarthe éè Le Mans 24 heures");
            T.True(nm.Skip(10).All(x => x < 128) && nm.Length == 34, "nom du trace : ASCII uniquement (accents retires), tronque a 24 octets");
            T.Eq("Circuit de la Sarthe ee ", Encoding.ASCII.GetString(nm, 10, 24), "accents retires proprement");
            var many = new FrameData { Label = "LMGT3", Cars = Enumerable.Range(0, 70).Select(i => new CarData(i, 0, 0)).ToArray() };
            var mp = Wire.FramePayload(many);
            T.True(mp[11] == 64 && mp.Length == 12 + 64 * 4, "FRAME : plafonne a 64 voitures");
            T.Eq("LMGT", Encoding.ASCII.GetString(mp, 5, 4), "label tronque a 4 caracteres");
        }

        static void CobsVec(string raw, string enc)
        {
            T.Eq(enc, T.Hex(Cobs.Encode(T.FromHex(raw))), "COBS encode " + raw + " -> " + enc);
            byte[] d; bool ok = Cobs.TryDecode(T.FromHex(enc), out d);
            T.True(ok && T.Hex(d) == raw, "COBS decode " + enc + " -> " + raw);
        }
    }
}
