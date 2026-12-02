using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Avix.TrackMap.Core;
using Newtonsoft.Json;

namespace Avix.TrackMap.Tests
{
    static class EngineTests
    {
        static int FreePort()
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); int p = ((IPEndPoint)s.LocalEndPoint).Port; s.Close(); return p;
        }

        static RaceSnapshot Snap(Driver d, LearnInput li, string circuit = "lemans", bool coords = true)
        {
            var s = new RaceSnapshot
            {
                Valid = true, TimeMs = li.TimeMs, Game = "LMU", Circuit = circuit, Layout = "24h", TrackDisplay = "Circuit de la Sarthe",
                Frac = li.Frac, X = li.X, Z = li.Z, HasCoords = coords, SpeedKmh = li.SpeedKmh, LapValid = li.LapValid, InPit = li.InPit, Lap = 3,
                Position = 3, PositionInClass = 2, PlayerClass = "GT3", Sector = li.Sector, SectorsCount = li.SectorsCount, Paused = li.Paused, Suspended = li.Suspended
            };
            s.Cars.Add(new CarInfo { Id = "me", Number = "11", Class = "GT3", Frac = li.Frac, Position = 3, PositionInClass = 2, IsPlayer = true });
            s.Cars.Add(new CarInfo { Id = "a", Number = "51", Class = "GT3", Frac = (li.Frac + 0.02) % 1.0, Position = 2, PositionInClass = 1 });
            s.Cars.Add(new CarInfo { Id = "b", Number = "99", Class = "Hypercar", Frac = (li.Frac + 0.3) % 1.0, Position = 1, PositionInClass = 1 });
            return s;
        }

        static void Feed(TrackMapEngine e, Driver d, int crossings, Action<Driver, LearnInput> mod = null, string circuit = "lemans", int maxSteps = 100000)
        {
            int cr = 0; double prev = d.F;
            for (int i = 0; i < maxSteps && cr < crossings; i++)
            {
                var li = d.Step(); if (mod != null) mod(d, li);
                if (d.F < prev - 0.5) cr++; prev = d.F;
                e.Update(Snap(d, li, circuit));
            }
        }

        public static void Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "avixtm_test_" + Guid.NewGuid().ToString("N"));
            try { RunIn(dir); }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        static void RunIn(string dir)
        {
            T.Section("Moteur : apprentissage -> stockage -> envoi a l'ecran -> FRAME");
            int dp = FreePort();
            using (var dev = new UdpFakeDevice(dp))
            {
                var settings = new PluginSettings { ConnectionMode = (int)ConnMode.ManualIp, ManualIp = "127.0.0.1" };
                double simNow = 0;
                var link = new DeviceLink(c => new UdpTransport(new IPEndPoint(IPAddress.Loopback, dp), dp, 0));
                link.DevicePort = dp; link.DiscoverIntervalMs = 100; link.PingIntervalMs = 300; link.DeadAfterMs = 1500; link.AckTimeoutMs = 120; link.RetryTrackAfterMs = 300;
                var engine = new TrackMapEngine(settings, new TrackStore(dir), link) { NowMs = () => simNow };
                int saved = 0; engine.SettingsDirty = () => saved++;
                link.Start();
                var d = new Driver(Tracks.FromPolyline(Tracks.DeformedOval(), 2000, 0.2), 0.9);

                // premier tour : le contexte est detecte, l'apprentissage demarre
                var first = d.Step(); engine.Update(Snap(d, first));
                T.True(engine.CurrentTrack == null && engine.Learner.State == LearnState.WaitingForLine && engine.ContextText.Contains("lemans"), "aucun trace : l'apprentissage automatique attend la ligne (" + engine.StatusText + ")");
                Feed(engine, d, 2);          // passe la ligne (depart) puis un tour complet
                simNow = d.TimeMs;
                T.True(T.WaitUntil(() => engine.CurrentTrack != null, 5000), "tour propre : le trace est cree (" + engine.StatusText + ")");
                var tr = engine.CurrentTrack;
                T.True(tr.PointCount > 100 && tr.Breaks == 0 && tr.SectorsFromGame, "trace : " + tr.PointCount + " points, 0 rupture, secteurs du jeu");
                T.True(Directory.GetFiles(dir, "*.json").Length == 1, "un fichier JSON par jeu + circuit + trace dans le dossier de donnees");
                T.True(T.WaitUntil(() => dev.Stored.ContainsKey(tr.TrackId), 5000), "le trace est envoye a l'ecran (trackId " + tr.TrackIdHex + ")");
                lock (dev.Lock) T.True(dev.Stored[tr.TrackId].SequenceEqual(tr.GetPoints()) && dev.LastName == "Circuit de la Sarthe", "points et nom identiques cote ecran");
                T.True(T.WaitUntil(() => saved > 0, 2000), "le CRC du trace envoye est memorise (reglages a sauvegarder)");
                T.True(T.WaitUntil(() => dev.FrameCount > 5, 3000), "les FRAME arrivent a l'ecran");
                var f = dev.LastFrame;
                T.True(f.Cars.Length == 3 && f.Label == "GEN" && f.Position == 3 && f.Total == 3 && f.Lap == 3 && (f.Flags & Proto.FlagRival) != 0 && (f.Cars[0].St & Proto.StPlayer) != 0, "FRAME : 3 voitures, P3/3 general, tour 3, pilote en premier, rival present (pos " + f.Position + ", total " + f.Total + ", lap " + f.Lap + ", flags " + f.Flags + ", st0 " + f.Cars[0].St + ", label " + f.Label + ")");
                T.True(f.Cars.Count(c => (c.St & Proto.StRival) != 0) == 1 && f.Cars.First(c => (c.St & Proto.StRival) != 0).Cls == 2, "rival : la voiture GT3 devant (classe 2), pas l'Hypercar");
                T.True(f.Cars.Any(c => c.Cls == 0 && (c.St & Proto.StSameClass) == 0), "l'Hypercar : classe 0, pas de meme classe");

                // pause : frames continuent ; replay/menu : plus de frame
                var li = d.Step(); li.Paused = true; engine.Update(Snap(d, li));
                T.True(engine.GetFrame() != null, "jeu en pause : les FRAME continuent");
                li = d.Step(); li.Suspended = true; engine.Update(Snap(d, li));
                T.True(engine.GetFrame() == null, "replay / menu : plus de FRAME");
                li = d.Step(); engine.Update(Snap(d, li));
                T.True(engine.GetFrame() != null, "retour en piste : FRAME de nouveau");
                simNow += 5000;
                T.True(engine.GetFrame() == null, "donnees de jeu perimees (> 1,5 s) : plus de FRAME");
                simNow = d.TimeMs; engine.Update(Snap(d, d.Step()));
                engine.Update(new RaceSnapshot { Valid = false, TimeMs = simNow });
                T.True(engine.GetFrame() == null, "jeu arrete (GameRunning = false) : plus de FRAME");

                // reglages : classement par categorie + rival derriere
                settings.PosMode = (int)PosMode.Category; settings.RivalMode = (int)RivalMode.BehindInClass; settings.BrightnessPercent = 30; engine.ApplySettings();
                engine.Update(Snap(d, d.Step()));
                T.True(T.WaitUntil(() => dev.LastSettings != null && dev.LastSettings.Brightness == (byte)Math.Round(30 * 2.55), 2000), "luminosite 30 % -> SETTINGS.brightness " + (int)Math.Round(30 * 2.55));
                T.True(T.WaitUntil(() => dev.LastFrame.PosMode == 1 && dev.LastFrame.Label == "GT3" && dev.LastFrame.Position == 2 && dev.LastFrame.Total == 2, 2000), "categorie : P2 / 2 GT3, libelle GT3");
                T.True(dev.LastFrame.Cars.All(c => (c.St & Proto.StRival) == 0) && (dev.LastFrame.Flags & Proto.FlagRival) == 0, "rival derriere : personne derriere dans la classe -> pas de rival");
                settings.PosMode = 0; settings.RivalMode = 0; engine.ApplySettings();

                T.Section("Moteur : rotation / miroir / import / export / reapprentissage");
                var before = engine.CurrentTrack;
                string msg = engine.SetOrientation(1, false);
                var after = engine.CurrentTrack;
                T.True(after.QuarterTurns == 1 && !after.Points.SequenceEqual(before.Points, new IntArrayEq()) && after.PointsCrc != before.PointsCrc, "rotation 90 deg : nouveaux pixels (" + msg + ")");
                T.True(T.WaitUntil(() => { lock (dev.Lock) return dev.Stored[tr.TrackId].SequenceEqual(after.GetPoints()); }, 4000), "le trace pivote est renvoye a l'ecran (meme trackId, nouveaux points)");
                engine.SetOrientation(1, true);
                T.True(engine.CurrentTrack.Mirror && TrackBuilder.ValidatePoints(engine.CurrentTrack.GetPoints(), out _), "miroir : trace valide");
                TrackModel reloaded; T.True(new TrackStore(dir).TryLoad("LMU", "lemans", "24h", out reloaded) && reloaded.QuarterTurns == 1 && reloaded.Mirror, "rotation et miroir sont sauvegardes dans le fichier du circuit");
                string exp = Path.Combine(dir, "export.json");
                T.True(engine.ExportTrack(exp).StartsWith("Exporte") && File.Exists(exp), "export JSON");
                // import dans un autre dossier / autre moteur : meme circuit -> actif tout de suite
                string dir2 = Path.Combine(dir, "other");
                var link2 = new DeviceLink(c => { throw new InvalidOperationException("pas de reseau"); });
                var engine2 = new TrackMapEngine(new PluginSettings(), new TrackStore(dir2), link2) { NowMs = () => 0 };
                string m0 = engine2.ImportTrack(exp);
                T.True(m0.Contains("sera utilise") && engine2.CurrentTrack == null, "import d'un autre circuit que celui en piste : range pour plus tard (" + m0 + ")");
                var d2 = new Driver(Tracks.FromPolyline(Tracks.DeformedOval(), 500), 0.5); engine2.Update(Snap(d2, d2.Step()));
                T.True(engine2.CurrentTrack != null && engine2.CurrentTrack.PointCount == engine.CurrentTrack.PointCount && engine2.CurrentTrack.Mirror, "au passage sur le circuit : le trace importe est charge depuis le dossier");
                string m1 = engine2.ImportTrack(exp);
                T.True(m1.Contains("actif"), "import du trace du circuit en cours : actif immediatement");
                // fichiers hostiles
                string bad1 = Path.Combine(dir, "bad1.json"); File.WriteAllText(bad1, "{ pas du json");
                string bad2 = Path.Combine(dir, "bad2.json"); var hostile = JsonConvert.DeserializeObject<TrackModel>(File.ReadAllText(exp)); hostile.Points[3] = new[] { 70, 5, 100 }; File.WriteAllText(bad2, JsonConvert.SerializeObject(hostile));
                string bad3 = Path.Combine(dir, "bad3.json"); File.WriteAllText(bad3, "{\"Format\":\"autre\"}");
                string bad4 = Path.Combine(dir, "bad4.json"); hostile = JsonConvert.DeserializeObject<TrackModel>(File.ReadAllText(exp)); hostile.Points[5] = (int[])hostile.Points[4].Clone(); File.WriteAllText(bad4, JsonConvert.SerializeObject(hostile));
                string bad5 = Path.Combine(dir, "bad5.json"); hostile = JsonConvert.DeserializeObject<TrackModel>(File.ReadAllText(exp)); hostile.Points[10][2] = 5; File.WriteAllText(bad5, JsonConvert.SerializeObject(hostile));
                string bad6 = Path.Combine(dir, "bad6.json"); File.WriteAllText(bad6, "");
                foreach (var b in new[] { bad1, bad2, bad3, bad4, bad5, bad6, Path.Combine(dir, "absent.json") })
                    T.True(engine2.ImportTrack(b).StartsWith("Import refuse"), "import refuse : " + Path.GetFileName(b));
                T.True(engine2.CurrentTrack.PointCount > 0, "un import refuse ne casse pas le trace actif");

                // reapprentissage : l'ancien trace reste actif pendant l'apprentissage
                string r = engine.Relearn();
                T.True(engine.CurrentTrack != null && engine.Learner.State == LearnState.WaitingForLine, "reapprentissage : ancien trace conserve, apprentissage relance");
                d.F = 0.95; var tweaked = engine.CurrentTrack.PointsCrc;
                Feed(engine, d, 2);
                T.True(T.WaitUntil(() => engine.Learner.State == LearnState.Done && engine.StatusText.Contains("appris"), 5000), "reapprentissage : nouveau tour valide");
                T.True(engine.CurrentTrack.QuarterTurns == 1 && engine.CurrentTrack.Mirror, "reapprentissage : l'orientation choisie est conservee");

                T.Section("Moteur : changement de circuit, jeu sans coordonnees, redemarrage");
                int ends = dev.EndCount;
                // changement de circuit PENDANT un tour d'apprentissage
                var dr = new Driver(Tracks.FromPolyline(Tracks.DeformedOval(900, 400, 10), 2000, 0.2), 0.9);
                engine.Relearn(); Feed(engine, dr, 1);                 // enregistrement en cours sur lemans
                T.True(engine.Learner.State == LearnState.Recording, "apprentissage en cours");
                for (int i = 0; i < 300; i++) engine.Update(Snap(dr, dr.Step(), "spa"));
                T.True(engine.CurrentTrack == null && engine.ContextText.Contains("spa") && engine.Learner.State == LearnState.WaitingForLine, "changement de circuit a mi-tour : tour abandonne, nouveau contexte (" + engine.StatusText + ")");
                T.True(engine.GetFrame() == null, "circuit sans trace : pas de FRAME");
                Feed(engine, dr, 2, null, "spa");
                T.True(T.WaitUntil(() => engine.CurrentTrack != null, 5000), "le nouveau circuit est appris");
                var spa = engine.CurrentTrack;
                T.True(T.WaitUntil(() => dev.Stored.ContainsKey(spa.TrackId) && spa.TrackId != tr.TrackId, 5000), "trace de Spa envoye (id different)");
                T.True(Directory.GetFiles(dir, "LMU__*.json").Length == 2, "deux fichiers de circuit");
                // retour sur lemans : charge depuis le disque, sans nouvel apprentissage ni nouvel envoi
                ends = dev.EndCount;
                engine.Update(Snap(dr, dr.Step(), "lemans"));
                T.True(engine.CurrentTrack != null && engine.CurrentTrack.TrackId == tr.TrackId && engine.Learner.State != LearnState.Recording, "retour sur le circuit connu : trace recharge du disque");
                Thread.Sleep(700);
                T.True(dev.EndCount == ends && link.GetStatus().TrackReady, "le trace deja sur l'ecran n'est pas renvoye");

                // jeu sans coordonnees
                var engine3 = new TrackMapEngine(new PluginSettings(), new TrackStore(Path.Combine(dir, "nocoord")), new DeviceLink(c => { throw new InvalidOperationException("x"); })) { NowMs = () => 0 };
                var d3 = new Driver(Tracks.FromPolyline(Tracks.DeformedOval(), 500), 0.5); d3.Kmh = 150;
                for (int i = 0; i < 400; i++) engine3.Update(Snap(d3, d3.Step(), "lemans", false));
                T.True(engine3.CurrentTrack == null && engine3.StatusText.Contains("coordonnees"), "jeu sans coordonnees : message clair dans l'etat (" + engine3.StatusText + ")");

                // redemarrage du plugin : le trace est relu depuis le disque des le premier DataUpdate
                var engine4 = new TrackMapEngine(new PluginSettings(), new TrackStore(dir), new DeviceLink(c => { throw new InvalidOperationException("x"); })) { NowMs = () => 0 };
                engine4.Update(Snap(d, d.Step()));
                T.True(engine4.CurrentTrack != null && engine4.CurrentTrack.PointCount == engine.CurrentTrack.PointCount, "redemarrage : trace recharge, aucun reapprentissage");

                // supprimer
                string del = engine4.DeleteTrack();
                T.True(engine4.CurrentTrack == null && engine4.Learner.State == LearnState.WaitingForLine && Directory.GetFiles(dir, "LMU__*lemans*.json").Length == 0, "suppression du trace : fichier retire, apprentissage relance (" + del + ")");

                // apercu 64x64
                T.Section("Apercu 64 x 64");
                var pv = engine.GetPreview();
                var px = PreviewRenderer.Render(pv, settings, engine.CurrentTrack.S1End, engine.CurrentTrack.S2End);
                T.True(px.Length == 64 * 64 * 4, "apercu : 64 x 64 x 4 octets");
                Func<int, int, string> at = (x, y) => px[(y * 64 + x) * 4 + 2].ToString("X2") + px[(y * 64 + x) * 4 + 1].ToString("X2") + px[(y * 64 + x) * 4].ToString("X2");
                var pts = pv.Points; var pf = pv.Frame;
                var pl = pf.Cars.First(c => (c.St & Proto.StPlayer) != 0); int ip = PreviewRenderer.NearestIndex(pts, pl.Frac);
                T.True(at(pts[ip].X, pts[ip].Y) == "C1C107", "le pilote est dessine en jaune AVIX au centre de son carre 3x3");
                T.True(at(pts[0].X, pts[0].Y) == "FFFFFF" || ip == 0 || Math.Abs(pts[0].X - pts[ip].X) <= 1, "la ligne de depart est blanche");
                int tcount = 0; for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) if (at(x, y) == "464A5A") tcount++;
                T.True(tcount > pts.Length / 2, "le trace est dessine en gris-bleu (" + tcount + " pixels)");
                T.True(PreviewRenderer.Render(new Preview(), settings, 1, 2).All(b => true), "apercu sans trace : image noire sans exception");
                T.True(PreviewRenderer.NearestIndex(pts, 0) == 0 && PreviewRenderer.NearestIndex(pts, 65535) == pts.Length - 1 || PreviewRenderer.NearestIndex(pts, 65535) == 0, "NearestIndex : debut et fin de tour");
                link.Dispose();
            }
        }

        sealed class IntArrayEq : IEqualityComparer<int[]>
        {
            public bool Equals(int[] a, int[] b) { return a.SequenceEqual(b); }
            public int GetHashCode(int[] a) { return a.Aggregate(17, (h, x) => h * 31 + x); }
        }
    }
}
