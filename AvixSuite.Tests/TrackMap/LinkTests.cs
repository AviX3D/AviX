using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    sealed class FixedSource : IFrameSource
    {
        public volatile FrameData Frame;
        public FrameData GetFrame() { return Frame; }
    }

    static class LinkTests
    {
        static int FreePort()
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); int p = ((IPEndPoint)s.LocalEndPoint).Port; s.Close(); return p;
        }

        public static TrackUpload MakeUpload(int count = 250, uint id = 0xCAFE0001)
        {
            var oval = Tracks.FromPolyline(Tracks.DeformedOval(), 1800, 0.2);
            var r = TrackBuilder.Build(oval, 0, false);
            var pts = r.Points.Take(count).ToArray();
            if (count < r.Points.Length) { pts = Enumerable.Range(0, count).Select(i => r.Points[i]).ToArray(); }
            return new TrackUpload { TrackId = id, Name = "Test Oval", Points = pts, S1End = 20000, S2End = 41000, Crc = Wire.PointsCrc(pts) };
        }

        static DeviceLink NewLink(int devPort, int helloPort, LinkConfig cfg, out Func<ITransport> last)
        {
            ITransport lastT = null;
            var link = new DeviceLink(c =>
            {
                ITransport t;
                if (c.Mode == ConnMode.ManualIp) t = new UdpTransport(new IPEndPoint(IPAddress.Parse(c.Ip), devPort), devPort, 0);
                else t = new UdpTransport(null, devPort, helloPort);
                lastT = t; return t;
            });
            link.DevicePort = devPort; link.DiscoverIntervalMs = 100; link.PingIntervalMs = 300; link.DeadAfterMs = 1200; link.AckTimeoutMs = 120; link.RetryTrackAfterMs = 300; link.EndTimeoutMs = 600;
            link.SetConfig(cfg);
            last = () => lastT;
            return link;
        }

        public static void Run()
        {
            T.Section("Lien UDP : decouverte HELLO, SETTINGS, TIME, trace, FRAME 20 Hz");
            {
                int dp = FreePort(), hp = FreePort();
                using (var dev = new UdpFakeDevice(dp))
                {
                    Func<ITransport> lt; var link = NewLink(dp, hp, new LinkConfig { Mode = ConnMode.Auto }, out lt);
                    var store = new Dictionary<string, int>(); link.GetUploadedCrc = k => store.ContainsKey(k) ? (int?)store[k] : null; link.SetUploadedCrc = (k, v) => store[k] = v;
                    var up = MakeUpload(250); var src = new FixedSource { Frame = ProtocolTests.SampleFrame() };
                    var sett = ProtocolTests.DefaultSettings();
                    link.TimeIntervalMs = 400; link.SetSettings(sett); link.SetTrack(up); link.SetFrameSource(src);
                    link.Start();
                    T.True(!T.WaitUntil(() => link.GetStatus().State == LinkState.Connected, 400), "sans HELLO ni DISCOVER repondu : pas connecte");
                    bool ok = T.WaitUntil(() => { dev.SendHelloTo(hp); return link.GetStatus().State == LinkState.Connected; }, 3000);
                    T.True(ok, "HELLO recu sur le port d'ecoute : connecte (" + link.GetStatus().Text + ")");
                    var st = link.GetStatus();
                    T.True(st.DeviceName == "AVIX-TM-TEST" && st.DeviceId == 0x00A1B2C3 && st.Firmware == "1.0", "etat : nom, deviceId et firmware de l'ecran");
                    T.True(T.WaitUntil(() => dev.SettingsCount >= 1 && dev.TimeCount >= 1, 2000), "SETTINGS et TIME envoyes au branchement");
                    T.True(dev.LastSettings != null && dev.LastSettings.Brightness == 128 && dev.LastSettings.ClassColors[2].R == 0xFF && dev.LastSettings.Player.G == 0xC1, "SETTINGS recus identiques");
                    var now = DateTime.Now; long expected = (long)(new DateTime(now.Ticks, DateTimeKind.Unspecified) - new DateTime(1970, 1, 1)).TotalSeconds;
                    T.True(Math.Abs((long)dev.LastTime - expected) < 5, "TIME = heure LOCALE du PC en secondes depuis 1970 (ecart " + ((long)dev.LastTime - expected) + " s)");
                    T.True(T.WaitUntil(() => dev.Stored.ContainsKey(up.TrackId), 3000), "trace envoye : TRACK_SELECT -> BEGIN -> CHUNK x3 -> END");
                    lock (dev.Lock)
                    {
                        T.True(dev.Stored.ContainsKey(up.TrackId) && dev.Stored[up.TrackId].SequenceEqual(up.Points), "points stockes par l'ecran = points envoyes (" + up.Points.Length + ")");
                        T.True(dev.BeginCount == 1 && dev.EndCount == 1 && dev.ChunkReceived == 3 && dev.StoredSectors[up.TrackId][0] == 20000 && dev.StoredSectors[up.TrackId][1] == 41000, "1 BEGIN, 3 CHUNK (100+100+50), 1 END, secteurs 20000 / 41000");
                        T.True(dev.LastName == "Test Oval", "nom du trace transmis");
                    }
                    T.True(T.WaitUntil(() => link.GetStatus().TrackReady, 2000), "etat : trace pret");
                    int f0 = dev.FrameCount; var t0 = DateTime.UtcNow;
                    Thread.Sleep(1000);
                    int n = dev.FrameCount - f0; double secs = (DateTime.UtcNow - t0).TotalSeconds;
                    T.True(n >= 15 && n <= 24, "FRAME a ~20 Hz : " + n + " trames en " + secs.ToString("0.0") + " s");
                    var lf = dev.LastFrame;
                    T.True(lf != null && lf.Position == 14 && lf.Label == "GT3" && lf.Cars.Length == 3 && lf.Cars[1].Frac == 0x1234, "FRAME recue identique (3 voitures)");
                    // frame source qui change : l'ecran voit la nouvelle valeur
                    var f2 = ProtocolTests.SampleFrame(); f2.Position = 3; src.Frame = f2;
                    T.True(T.WaitUntil(() => dev.LastFrame != null && dev.LastFrame.Position == 3, 1000), "nouvelle FRAME prise en compte");
                    src.Frame = null; int before = dev.FrameCount; Thread.Sleep(300);
                    T.True(dev.FrameCount - before <= 1, "source sans frame (jeu arrete) : plus d'envoi");
                    src.Frame = f2;

                    // ---- test (PING)
                    int pings = dev.PingCount; link.RequestTest();
                    T.True(T.WaitUntil(() => link.GetStatus().TestResult.StartsWith("OK"), 2000) && dev.PingCount > pings, "bouton Tester : PING -> ACK (" + link.GetStatus().TestResult + ")");

                    // ---- changement de reglages -> nouveau SETTINGS
                    int sc = dev.SettingsCount; var s2 = ProtocolTests.DefaultSettings(); s2.Brightness = 40; link.SetSettings(s2);
                    T.True(T.WaitUntil(() => dev.SettingsCount > sc && dev.LastSettings.Brightness == 40, 1500), "chaque changement de reglage renvoie SETTINGS");

                    // ---- TIME toutes les minutes (delai reduit pour le test)
                    int tc = dev.TimeCount;
                    T.True(T.WaitUntil(() => dev.TimeCount >= tc + 2, 2500), "TIME renvoye periodiquement");

                    // ---- deconnexion : l'ecran se tait
                    dev.Silent = true;
                    T.True(T.WaitUntil(() => link.GetStatus().State == LinkState.Searching, 4000), "ecran muet : lien declare perdu (" + link.GetStatus().Text + ")");
                    // ---- reconnexion : ecran de retour, il a garde le trace -> pas de nouvel envoi
                    int begins = dev.BeginCount; int framesBefore = dev.FrameCount; int setBefore = dev.SettingsCount;
                    dev.Silent = false;
                    ok = T.WaitUntil(() => { dev.SendHelloTo(hp); return link.GetStatus().State == LinkState.Connected; }, 3000);
                    T.True(ok, "ecran rebranche : reconnexion automatique");
                    T.True(T.WaitUntil(() => dev.SettingsCount > setBefore && dev.FrameCount > framesBefore + 3, 3000), "SETTINGS renvoyes et FRAME reprises apres reconnexion");
                    T.True(dev.BeginCount == begins, "trace deja present et identique (CRC memorise) : pas de renvoi");
                    // ---- redemarrage de l'ecran : il a perdu ses traces -> renvoi
                    Thread.Sleep(1000); dev.Reboot(); dev.SendHelloTo(hp);
                    T.True(T.WaitUntil(() => dev.Stored.ContainsKey(up.TrackId), 4000), "ecran redemarre (HELLO, memoire vide) : trace renvoye automatiquement");
                    // ---- nouveau trace (rotation / autre circuit) : meme id mais points differents -> renvoye
                    var up2 = MakeUpload(180); up2.TrackId = up.TrackId;
                    int e0 = dev.EndCount; link.SetTrack(up2);
                    T.True(T.WaitUntil(() => dev.EndCount > e0 && dev.Stored[up.TrackId].Length == 180, 3000), "trace modifie (meme id, points differents) : renvoye et remplace");
                    // ---- circuit different
                    var up3 = MakeUpload(120, 0xCAFE0002); e0 = dev.EndCount; link.SetTrack(up3);
                    T.True(T.WaitUntil(() => dev.Stored.ContainsKey(up3.TrackId), 3000), "changement de circuit : nouveau trace envoye");
                    // ---- retour au 1er circuit : deja stocke, pas de renvoi
                    e0 = dev.EndCount; link.SetTrack(up2); Thread.Sleep(600);
                    T.True(dev.EndCount == e0 && link.GetStatus().TrackReady, "retour a un circuit deja stocke : simple TRACK_SELECT");
                    link.SetTrack(null); Thread.Sleep(150);
                    int fb = dev.FrameCount; Thread.Sleep(300);
                    T.True(dev.FrameCount - fb <= 1, "aucun trace pour le circuit : pas de FRAME");
                    link.Dispose();
                }
            }

            T.Section("Lien UDP : paquets perdus, trace refuse, IP manuelle");
            {
                int dp = FreePort();
                using (var dev = new UdpFakeDevice(dp))
                {
                    dev.DropChunkAcks = 2;                          // les 2 premiers ACK de CHUNK sont perdus -> renvoi sur timeout
                    dev.FailEnd = 1;                                // le premier TRACK_END echoue (ACK status 3 : erreur de stockage)
                    Func<ITransport> lt; var link = NewLink(dp, 0, new LinkConfig { Mode = ConnMode.ManualIp, Ip = "127.0.0.1" }, out lt);
                    var up = MakeUpload(230); link.SetTrack(up); link.SetSettings(ProtocolTests.DefaultSettings()); link.Start();
                    T.True(T.WaitUntil(() => link.GetStatus().State == LinkState.Connected, 3000), "IP manuelle : DISCOVER unicast -> HELLO -> connecte");
                    T.True(T.WaitUntil(() => dev.Stored.ContainsKey(up.TrackId), 6000), "trace finalement envoye malgre 2 ACK perdus et un refus de stockage");
                    lock (dev.Lock)
                    {
                        T.True(dev.ChunkReceived >= 3 + 2, "ACK perdus : TRACK_CHUNK renvoye (" + dev.ChunkReceived + " recus pour 3 distincts)");
                        T.True(dev.EndCount >= 2 && dev.Stored[up.TrackId].SequenceEqual(up.Points), "refus de stockage (status 3) : l'envoi est repris et le trace final est correct (" + dev.EndCount + " END)");
                    }
                    link.Dispose();
                }
            }
            {
                // pas d'ACK du tout pour les chunks (6 essais x 120 ms) : echec propre, message, pas de blocage des FRAME apres
                int dp = FreePort();
                using (var dev = new UdpFakeDevice(dp))
                {
                    dev.AckChunks = false;
                    Func<ITransport> lt; var link = NewLink(dp, 0, new LinkConfig { Mode = ConnMode.ManualIp, Ip = "127.0.0.1" }, out lt);
                    link.AckRetries = 5; var up = MakeUpload(150); link.SetTrack(up); link.Start();
                    T.True(T.WaitUntil(() => link.GetStatus().TrackText.Contains("pas d'ACK"), 5000), "UDP sans ACK de CHUNK : echec signale apres 5 essais (" + link.GetStatus().TrackText + ")");
                    T.True(!link.GetStatus().TrackReady && !dev.Stored.ContainsKey(up.TrackId), "le trace n'est pas declare pret");
                    link.Dispose();
                }
            }
            {
                // adresse IP invalide / port ferme : message, pas d'exception
                var link = new DeviceLink(c => { throw new InvalidOperationException("adresse IP invalide : \"abc\""); });
                link.SetConfig(new LinkConfig { Mode = ConnMode.ManualIp, Ip = "abc" }); link.Start();
                T.True(T.WaitUntil(() => link.GetStatus().Text.Contains("invalide"), 1500), "IP invalide : message clair, le thread continue (" + link.GetStatus().Text + ")");
                link.Dispose();
            }

            T.Section("Lien serie COBS : meme protocole, ACK facultatifs, port qui disparait");
            {
                var dev = new FakeDevice { TransportCode = 1, AckBegin = false, AckChunks = false };
                MemSerialTransport tr = null; int opens = 0;
                var link = new DeviceLink(c => { opens++; tr = new MemSerialTransport(dev); return tr; });
                link.DiscoverIntervalMs = 100; link.PingIntervalMs = 300; link.DeadAfterMs = 1200; link.AckTimeoutMs = 60; link.RetryTrackAfterMs = 300;
                link.SetConfig(new LinkConfig { Mode = ConnMode.SerialPort, Com = "COM7" });
                var up = MakeUpload(250); var src = new FixedSource { Frame = ProtocolTests.SampleFrame() };
                link.SetTrack(up); link.SetSettings(ProtocolTests.DefaultSettings()); link.SetFrameSource(src); link.Start();
                T.True(T.WaitUntil(() => link.GetStatus().State == LinkState.Connected && link.GetStatus().Text.Contains("USB"), 3000), "serie : DISCOVER -> HELLO (transport = 1, USB) -> connecte");
                T.True(T.WaitUntil(() => dev.Stored.ContainsKey(up.TrackId), 5000) && dev.Stored[up.TrackId].SequenceEqual(up.Points), "serie : trace envoye meme si l'ecran n'envoie pas d'ACK de BEGIN/CHUNK");
                T.True(T.WaitUntil(() => dev.FrameCount > 10, 2000), "serie : FRAME recues (via COBS)");
                // le port disparait (debranche) : Send leve une exception -> lien recree
                int o0 = opens; tr.Fail = true;
                T.True(T.WaitUntil(() => opens > o0, 6000), "port serie perdu : le transport est recree (reconnexion automatique)");
                T.True(T.WaitUntil(() => link.GetStatus().State == LinkState.Connected && dev.FrameCount > 20, 6000), "reconnecte apres perte du port");
                link.Dispose();
            }
            Console.WriteLine();
        }
    }
}
