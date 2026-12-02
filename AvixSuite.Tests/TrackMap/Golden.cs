using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Avix.TrackMap.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Avix.TrackMap.Tests
{
    /// <summary>Genere golden_packets.json : paquets produits par l'encodeur du plugin, pour tester le firmware de facon croisee.</summary>
    static class Golden
    {
        static string H(byte[] b) { return T.Hex(b); }

        static JObject Entry(string name, string dir, byte type, ushort seq, string desc, byte[] raw, bool valid, JObject decoded, string expect = null)
        {
            var o = new JObject
            {
                ["name"] = name, ["direction"] = dir, ["type"] = "0x" + type.ToString("X2"), ["type_name"] = Proto.TypeName(type), ["seq"] = seq,
                ["description"] = desc, ["valid"] = valid, ["length"] = raw.Length, ["hex"] = H(raw), ["cobs_hex"] = H(Cobs.EncodeFramed(raw))
            };
            if (decoded != null) o["decoded"] = decoded;
            if (expect != null) o["firmware_should"] = expect;
            return o;
        }

        static JObject P(byte type, ushort seq, byte[] payload, string name, string desc, JObject dec)
        {
            return Entry(name, "P->E", type, seq, desc, Wire.Build(type, seq, payload), true, dec);
        }

        public static void Write(string path)
        {
            var root = new JObject();
            root["format"] = "avix-trackmap-golden"; root["version"] = 1;
            root["generator"] = "encodeur C# du plugin AvixTrackMap (Core/Protocol.cs)";
            root["spec"] = "SPEC.md section 3 : paquet = 'A' 'T' 01 type seq(u16) len(u16) payload crc(u16), tout en little-endian ; CRC-16/CCITT-FALSE ; serie = COBS puis 0x00";
            root["crc16_ccitt_false"] = new JObject { ["input_ascii"] = "123456789", ["crc"] = "0x29B1" };
            root["fnv1a32"] = new JArray(new[] { "", "a", "foobar", "LMU|lemans|24h", "ACC|monza|" }.Select(s => new JObject { ["input_utf8"] = s, ["hash"] = "0x" + Fmt.Hex32(Wire.Fnv1a(s)) }));

            // ---- vecteurs COBS (octets bruts -> code, sans le 0x00 final)
            var cv = new JArray();
            Action<string, byte[], string> addCobs = (n, raw, note) => cv.Add(new JObject { ["name"] = n, ["raw_hex"] = H(raw), ["cobs_hex"] = H(Cobs.Encode(raw)), ["note"] = note });
            addCobs("zero", new byte[] { 0 }, "");
            addCobs("deux zeros", new byte[] { 0, 0 }, "");
            addCobs("00 11 00", new byte[] { 0, 0x11, 0 }, "");
            addCobs("11 22 00 33", new byte[] { 0x11, 0x22, 0, 0x33 }, "");
            addCobs("11 22 33 44", new byte[] { 0x11, 0x22, 0x33, 0x44 }, "");
            var b254 = Enumerable.Range(1, 254).Select(i => (byte)i).ToArray();
            addCobs("254 octets non nuls", b254, "bloc plein : code FF, pas de 01 final (les decodeurs acceptent aussi la forme avec 01 final)");
            addCobs("00 puis 254 octets", new byte[] { 0 }.Concat(b254).ToArray(), "vecteur Wikipedia");
            addCobs("255 octets 01..FF", Enumerable.Range(1, 255).Select(i => (byte)i).ToArray(), "vecteur Wikipedia : FF 01..FE 02 FF");
            addCobs("02..FF puis 00", Enumerable.Range(2, 254).Select(i => (byte)i).Concat(new byte[] { 0 }).ToArray(), "vecteur Wikipedia");
            root["cobs_vectors"] = cv;

            // ---- un trace realiste (ovale deforme) pour TRACK_*
            var oval = Tracks.FromPolyline(Tracks.DeformedOval(), 1800, 0.2);
            var built = TrackBuilder.Build(oval, 0, false);
            var pts = built.Points; uint tid = Wire.TrackId("LMU", "lemans", "24h"); ushort pcrc = Wire.PointsCrc(pts);
            int s1 = 20327, s2 = 43919;
            root["track"] = new JObject
            {
                ["trackId_key"] = "LMU|lemans|24h", ["trackId"] = "0x" + Fmt.Hex32(tid), ["name"] = "Circuit de la Sarthe", ["pointCount"] = pts.Length,
                ["s1End"] = s1, ["s2End"] = s2, ["pointsCrc"] = "0x" + pcrc.ToString("X4"),
                ["points_x_y_frac"] = new JArray(pts.Select(p => (JToken)(p.X + "," + p.Y + "," + p.Frac)))
            };

            var list = new JArray();
            ushort seq = 0x1000;
            list.Add(P(Proto.Discover, seq++, null, "discover", "DISCOVER : payload vide ; l'ESP32 repond HELLO en unicast", new JObject()));
            list.Add(P(Proto.Ping, seq++, null, "ping", "PING : payload vide ; l'ESP32 repond ACK(ackedType=0x20) et fait clignoter l'ecran", new JObject()));
            list.Add(P(Proto.TrackSelect, seq++, Wire.TrackSelectPayload(tid), "track_select", "TRACK_SELECT du circuit LMU|lemans|24h ; reponse TRACK_STATUS", new JObject { ["trackId"] = "0x" + Fmt.Hex32(tid) }));
            list.Add(P(Proto.TrackBegin, seq++, Wire.TrackBeginPayload(tid, pts.Length, s1, s2, "Circuit de la Sarthe"), "track_begin", "TRACK_BEGIN : " + pts.Length + " points, secteurs du jeu, nom ASCII zero-complete sur 24 octets",
                new JObject { ["trackId"] = "0x" + Fmt.Hex32(tid), ["pointCount"] = pts.Length, ["s1End"] = s1, ["s2End"] = s2, ["name"] = "Circuit de la Sarthe" }));
            for (int off = 0, k = 0; off < pts.Length; off += Proto.MaxChunkPoints, k++)
            {
                int n = Math.Min(Proto.MaxChunkPoints, pts.Length - off);
                list.Add(P(Proto.TrackChunk, seq++, Wire.TrackChunkPayload(tid, off, pts, off, n), "track_chunk_" + k, "TRACK_CHUNK offset " + off + ", " + n + " points {x,y,frac}" + (n == Proto.MaxChunkPoints ? " (chunk plein : 100 points)" : " (dernier chunk)"),
                    new JObject { ["trackId"] = "0x" + Fmt.Hex32(tid), ["offset"] = off, ["count"] = n }));
            }
            list.Add(P(Proto.TrackEnd, seq++, Wire.TrackEndPayload(tid, pcrc), "track_end", "TRACK_END avec pointsCrc = CRC-16/CCITT-FALSE de tous les triplets {x,y,frac LE} ; l'ESP32 enregistre puis repond TRACK_STATUS(present=1)",
                new JObject { ["trackId"] = "0x" + Fmt.Hex32(tid), ["pointsCrc"] = "0x" + pcrc.ToString("X4") }));

            // FRAME : cas varies
            Func<FrameData, JObject> dec = f => new JObject
            {
                ["flags"] = "0x" + f.Flags.ToString("X2"), ["sectorYellow"] = f.SectorYellow, ["posMode"] = f.PosMode, ["position"] = f.Position, ["total"] = f.Total, ["label"] = f.Label, ["lap"] = f.Lap,
                ["cars"] = new JArray(f.Cars.Select(c => (JToken)new JObject { ["frac"] = c.Frac, ["cls"] = c.Cls, ["st"] = "0x" + c.St.ToString("X2") }))
            };
            var f1 = ProtocolTests.SampleFrame();
            list.Add(P(Proto.Frame, seq++, Wire.FramePayload(f1), "frame_3_cars", "FRAME : en session + rival + drapeau bleu, jaune secteur 2, categorie GT3 P14/20, tour 291, 3 voitures (pilote, rival, voiture aux stands)", dec(f1)));
            var f2 = new FrameData { Flags = Proto.FlagInSession | Proto.FlagYellowAll | Proto.FlagPlayerInPit, SectorYellow = 7, PosMode = 0, Position = 0, Total = 33, Label = "GEN", Lap = 0, Cars = new[] { new CarData(0, 0, 0x05) } };
            list.Add(P(Proto.Frame, seq++, Wire.FramePayload(f2), "frame_unknown_pos", "FRAME : jaune general, pilote aux stands, position inconnue (0), tour inconnu (0), 1 voiture a frac 0", dec(f2)));
            var f3 = new FrameData { Flags = Proto.FlagInSession, SectorYellow = 0, PosMode = 1, Position = 1, Total = 1, Label = "LMP2", Lap = 65535, Cars = new CarData[0] };
            list.Add(P(Proto.Frame, seq++, Wire.FramePayload(f3), "frame_0_cars_label4", "FRAME : 0 voiture, libelle de 4 caracteres (champ plein, sans zero final), tour 65535", dec(f3)));
            var rnd = new Random(7); var cars64 = new List<CarData>();
            for (int i = 0; i < 64; i++) cars64.Add(new CarData(rnd.Next(0, 65536), rnd.Next(0, 8), (i == 0 ? 0x09 : (i == 1 ? 0x0A : (rnd.Next(0, 4) == 0 ? 0x04 : 0)) | (rnd.Next(0, 2) == 0 ? 0x08 : 0))));
            var f4 = new FrameData { Flags = 0x17, SectorYellow = 5, PosMode = 1, Position = 22, Total = 64, Label = "HYP", Lap = 123, Cars = cars64.ToArray() };
            list.Add(P(Proto.Frame, seq++, Wire.FramePayload(f4), "frame_64_cars", "FRAME maximale : 64 voitures (268 octets de payload), toutes classes", dec(f4)));

            var st = ProtocolTests.DefaultSettings();
            list.Add(P(Proto.Settings, seq++, Wire.SettingsPayload(st), "settings_default", "SETTINGS : palette par defaut de la spec, luminosite 128, horloge de veille, compteur de tours affiche", new JObject { ["brightness"] = 128, ["idleMode"] = 0, ["showLap"] = 1 }));
            var st2 = new DeviceSettings { Brightness = 255, IdleMode = 2, ShowLap = 0 };
            for (int i = 0; i < 8; i++) st2.ClassColors[i] = new Rgb((byte)(10 + 30 * i), (byte)(250 - 31 * i), (byte)(i * 37));
            st2.Player = new Rgb(1, 2, 3); st2.Rival = new Rgb(250, 251, 252); st2.Track = new Rgb(0x10, 0x20, 0x30);
            list.Add(P(Proto.Settings, seq++, Wire.SettingsPayload(st2), "settings_custom", "SETTINGS : valeurs non triviales (luminosite 255, ecran eteint en veille, couleurs distinctes)", new JObject { ["brightness"] = 255, ["idleMode"] = 2, ["showLap"] = 0 }));
            var local = new DateTime(2026, 12, 1, 14, 30, 5, DateTimeKind.Unspecified); uint epoch = DeviceLink.LocalEpoch(local);
            list.Add(P(Proto.Time, seq++, Wire.TimePayload(epoch), "time", "TIME : 2026-12-01 14:30:05 (heure locale exprimee comme si elle etait UTC) = " + epoch, new JObject { ["localEpoch"] = epoch, ["as_local_time"] = "2026-12-01T14:30:05" }));

            // ---- E -> P : le firmware doit produire exactement ces octets (le plugin les decode)
            var hi = new HelloInfo { DeviceId = 0x00A1B2C3, FwMajor = 1, FwMinor = 2, Width = 64, Height = 64, Transport = 0, Name = "AVIX-TM-1A2B" };
            list.Add(Entry("hello_wifi", "E->P", Proto.Hello, 5, "HELLO Wi-Fi : deviceId A1B2C3, firmware 1.2, 64x64, nom AVIX-TM-1A2B", Wire.Build(Proto.Hello, 5, Wire.HelloPayload(hi)), true, new JObject { ["deviceId"] = "0x00A1B2C3", ["fw"] = "1.2", ["transport"] = 0, ["name"] = "AVIX-TM-1A2B" }));
            hi.Transport = 1; hi.Name = "AVIX-TM-FFFFFFFFFF";
            list.Add(Entry("hello_serial", "E->P", Proto.Hello, 6, "HELLO serie (transport = 1) avec un nom de 16 octets sans zero final", Wire.Build(Proto.Hello, 6, Wire.HelloPayload(hi)), true, new JObject { ["transport"] = 1, ["name"] = hi.Name.Substring(0, 16) }));
            list.Add(Entry("ack_ok", "E->P", Proto.Ack, 7, "ACK status 0 d'un TRACK_CHUNK (ackedSeq 0x1005)", Wire.Build(Proto.Ack, 7, Wire.AckPayload(Proto.TrackChunk, 0x1005, 0)), true, new JObject { ["ackedType"] = "0x02", ["ackedSeq"] = "0x1005", ["status"] = 0 }));
            list.Add(Entry("ack_storage_error", "E->P", Proto.Ack, 8, "ACK status 3 (erreur de stockage) en reponse a TRACK_END", Wire.Build(Proto.Ack, 8, Wire.AckPayload(Proto.TrackEnd, 0x1009, 3)), true, new JObject { ["ackedType"] = "0x03", ["status"] = 3 }));
            list.Add(Entry("track_status_present", "E->P", Proto.TrackStatus, 9, "TRACK_STATUS present=1, " + pts.Length + " points", Wire.Build(Proto.TrackStatus, 9, Wire.TrackStatusPayload(tid, true, pts.Length)), true, new JObject { ["trackId"] = "0x" + Fmt.Hex32(tid), ["present"] = 1, ["pointCount"] = pts.Length }));
            list.Add(Entry("track_status_absent", "E->P", Proto.TrackStatus, 10, "TRACK_STATUS present=0 (tracé inconnu)", Wire.Build(Proto.TrackStatus, 10, Wire.TrackStatusPayload(0xDEADBEEF, false, 0)), true, new JObject { ["trackId"] = "0xDEADBEEF", ["present"] = 0, ["pointCount"] = 0 }));

            // ---- paquets INVALIDES : le firmware doit les ignorer (ou repondre ACK status 1 si le type est lisible)
            byte[] good = Wire.Build(Proto.Ping, 0x2000, null);
            Func<Action<byte[]>, byte[]> mut = a => { var c = (byte[])good.Clone(); a(c); return c; };
            list.Add(Entry("invalid_magic", "P->E", Proto.Ping, 0x2000, "magic 'A','T' remplace par 'B','T'", mut(c => c[0] = 0x42), false, null, "ignorer le paquet"));
            list.Add(Entry("invalid_version", "P->E", Proto.Ping, 0x2000, "version = 2", mut(c => c[2] = 2), false, null, "ignorer le paquet (ou ACK status 1)"));
            list.Add(Entry("invalid_crc", "P->E", Proto.Ping, 0x2000, "un bit du CRC inverse", mut(c => c[c.Length - 1] ^= 0x01), false, null, "ignorer le paquet (ou ACK status 1)"));
            list.Add(Entry("invalid_len_too_big", "P->E", Proto.Frame, 1, "len = 1025 (> 1024) dans l'en-tete, taille reelle coherente avec le CRC", BuildRaw(Proto.Frame, 1, new byte[1025]), false, null, "ignorer le paquet"));
            list.Add(Entry("invalid_len_mismatch", "P->E", Proto.Ping, 0x2000, "len annonce 4 mais aucun payload (paquet tronque)", mut(c => c[6] = 4), false, null, "ignorer le paquet"));
            var trunc = good.Take(good.Length - 3).ToArray();
            list.Add(Entry("invalid_truncated", "P->E", Proto.Ping, 0x2000, "paquet coupe (3 derniers octets manquants)", trunc, false, null, "ignorer le paquet"));
            list.Add(Entry("unknown_type", "P->E", 0x7F, 0x2001, "paquet valide (CRC ok) de type inconnu 0x7F", Wire.Build(0x7F, 0x2001, new byte[] { 1, 2, 3 }), true, null, "ignorer ou ACK status 1 ; ne doit jamais planter"));

            root["packets"] = list;
            root["notes"] = new JArray(
                "hex = paquet brut (UDP : un datagramme).",
                "cobs_hex = COBS(hex) suivi de 00, exactement ce qui circule sur le port serie.",
                "valid=false : le firmware doit ignorer ces paquets (CRC / magic / version / longueur).",
                "Pour 'track_*' : l'ESP32 doit retrouver pointsCrc = CRC16(CCITT-FALSE) de la concatenation des triplets x(u8) y(u8) frac(u16 LE) ; la liste complete des points est dans 'track'.");
            File.WriteAllText(path, root.ToString(Formatting.Indented), new UTF8Encoding(false));
            Console.WriteLine("golden_packets.json : " + list.Count + " paquets ecrits dans " + path);
        }

        /// <summary>Construit un paquet en laissant l'en-tete annoncer la vraie longueur, sans controle (pour fabriquer un len hors limite).</summary>
        static byte[] BuildRaw(byte type, ushort seq, byte[] payload)
        {
            int n = Proto.HeaderLen + payload.Length; var b = new byte[n + 2];
            b[0] = 0x41; b[1] = 0x54; b[2] = 1; b[3] = type; b[4] = (byte)seq; b[5] = (byte)(seq >> 8); b[6] = (byte)payload.Length; b[7] = (byte)(payload.Length >> 8);
            Array.Copy(payload, 0, b, 8, payload.Length);
            ushort crc = Crc16.Ccitt(b, 0, n); b[n] = (byte)crc; b[n + 1] = (byte)(crc >> 8);
            return b;
        }
    }
}
