using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avix.BrakeCoach.Core;

namespace Avix.BrakeCoach.Tests
{
    /// <summary>Simulateur : voiture a vitesse constante sur une piste de 5000 m.</summary>
    class Sim
    {
        public CoachEngine E; public double T = 100, Pos, L = 5000, Kmh = 180, Dt = 1.0 / 60;
        public bool GiveLength = true, LapValid = true, InPit;
        public double[] BrakeStarts = new double[0]; public double BrakeLen = 0.01; public double BrakePct = 50;
        public int Wraps;
        public CoachOutput Last;
        public Sim(CoachEngine e) { E = e; }

        public CoachOutput Step()
        {
            double v = Kmh / 3.6;
            T += Dt; Pos += v * Dt / L;
            if (Pos >= 1) { Pos -= 1; Wraps++; }
            double brake = 0;
            foreach (var s in BrakeStarts) { double d = TrackMath.Ahead(s, Pos); if (d < BrakeLen) brake = BrakePct; }
            Last = E.Update(new Frame { Time = T, Position = Pos, TrackLengthM = GiveLength ? L : 0, SpeedKmh = Kmh, BrakePct = brake, LapValid = LapValid, InPit = InPit });
            return Last;
        }
        public List<CoachOutput> RunUntilWrap()
        {
            int w = Wraps; var l = new List<CoachOutput>();
            while (Wraps == w) l.Add(Step());
            return l;
        }
        public List<CoachOutput> RunLap() { var a = RunUntilWrap(); return a; }
        public void RunUntilPos(double p) { while (Math.Abs(TrackMath.WrapDelta(Pos, p)) > 0.0005 || Pos < p - 0.001) { Step(); if (Pos >= p) break; } }
    }

    static class T
    {
        static int _fail, _ok;
        public static void True(bool c, string name) { if (c) { _ok++; Console.WriteLine("  ok   " + name); } else { _fail++; Console.WriteLine("  FAIL " + name); } }
        public static void Near(double a, double b, double tol, string name) { True(Math.Abs(a - b) <= tol, name + " (" + a.ToString("0.###") + " ~ " + b.ToString("0.###") + ")"); }
        public static int Done() { Console.WriteLine("\n" + _ok + " OK, " + _fail + " echec(s)"); return _fail == 0 ? 0 : 1; }
    }

    class Program
    {
        static CoachEngine NewEngine(out CoachSettings s) { s = new CoachSettings(); var e = new CoachEngine(s); e.SetContext("G", "T", "C", null); return e; }

        // fait un tour de reference (tour 0 partiel + tour 1 complet) avec freinages en 0.20 et 0.60
        static Sim MakeReferenced(CoachEngine e, out int changes, bool giveLength = true)
        {
            int n = 0; e.ReferenceChanged += r => { if (r != null) n++; };
            var sim = new Sim(e) { GiveLength = giveLength, BrakeStarts = new[] { 0.20, 0.60 } };
            sim.RunUntilWrap();   // tour 0 (partiel, jamais enregistre)
            sim.RunUntilWrap();   // tour 1 -> devient la reference au passage de la ligne
            changes = n; return sim;
        }

        static int Main()
        {
            Console.WriteLine("-- TrackMath");
            var pts = new List<BrakePoint> { new BrakePoint { Position = 0.05 }, new BrakePoint { Position = 0.40 }, new BrakePoint { Position = 0.95 } };
            double a;
            T.True(TrackMath.FindNext(pts, 0.97, 0.01, null, out a) == 0, "prochain point apres la ligne (bouclage 0.97 -> 0.05)");
            T.Near(a, 0.08, 1e-9, "avance 0.08 tour");
            T.True(TrackMath.FindNext(pts, 0.30, 0.01, null, out a) == 1, "prochain 0.40 depuis 0.30");
            T.True(TrackMath.FindNext(pts, 0.949, 0.01, null, out a) == 2 && Math.Abs(a - 0.001) < 1e-9, "point juste devant");
            T.True(TrackMath.FindNext(pts, 0.96, 0.02, null, out a) == 2 && a < 0, "point juste depasse reste candidat (avance negative)");
            T.True(TrackMath.FindNext(pts, 0.96, 0.001, null, out a) == 0, "point depasse hors marge -> suivant");
            var cons = new[] { double.NaN, 0.0, double.NaN };
            T.True(TrackMath.FindNext(pts, 0.30, 0.01, cons, out a) == 2, "point consomme ignore");
            T.True(TrackMath.FindNext(new List<BrakePoint>(), 0.3, 0.01, null, out a) == -1, "liste vide");
            T.Near(TrackMath.WrapDelta(0.01, 0.99), 0.02, 1e-9, "WrapDelta a travers la ligne");
            T.Near(TrackMath.WrapDelta(0.99, 0.01), -0.02, 1e-9, "WrapDelta inverse");

            Console.WriteLine("-- Temps / classification");
            T.Near(TrackMath.TimeToPoint(100, 180, 10).Value, 2.0, 1e-9, "100 m a 180 km/h = 2 s");
            T.True(!TrackMath.TimeToPoint(100, 0, 10).HasValue, "vitesse nulle -> null");
            T.True(!TrackMath.TimeToPoint(100, 5, 10).HasValue, "vitesse sous le minimum -> null");
            T.True(TrackMath.Classify(-6, 5) == -1 && TrackMath.Classify(6, 5) == 1 && TrackMath.Classify(5, 5) == 0 && TrackMath.Classify(-5, 5) == 0 && TrackMath.Classify(0, 5) == 0, "tot / bon / tard (+/-5 m)");

            Console.WriteLine("-- Detecteur (hysteresis)");
            var d = new BrakeDetector { ThresholdPct = 10 };
            T.True(!d.Update(5), "sous le seuil");
            T.True(d.Update(12), "front montant a 12 %");
            T.True(!d.Update(9) && d.Active, "9 % : toujours actif (hysteresis, pas de double declenchement)");
            T.True(!d.Update(4) && !d.Active, "4 % : relache");
            T.True(d.Update(11), "nouveau freinage");
            d.Prime(50); T.True(d.Active && !d.Update(60), "Prime : etat sans evenement");

            Console.WriteLine("-- Couleurs LED");
            var s0 = new CoachSettings();
            var off = LedMapper.Compute(Phase.Off, 0, s0);
            T.True(off.Length == 10 && off.All(c => c == "#000000"), "Off : tout eteint");
            var p0 = LedMapper.Compute(Phase.Approach, 0, s0);
            T.True(p0.All(c => c == "#000000"), "Approach 0 : tout eteint");
            var p5 = LedMapper.Compute(Phase.Approach, 0.5, s0);
            T.True(p5.Take(5).All(c => c != "#000000") && p5.Skip(5).All(c => c == "#000000"), "Approach 0.5 : 5 LED allumees de LED1 vers LED10");
            T.True(p5[0] == "#00FF00", "LED1 verte");
            var p1 = LedMapper.Compute(Phase.Approach, 1, s0);
            T.True(p1.All(c => c != "#000000") && p1[9] == "#FF8000", "Approach 1 : 10 LED, LED10 orange");
            T.True(LedMapper.Compute(Phase.Approach, 0.01, s0).Count(c => c != "#000000") == 1, "progress minuscule : 1 LED");
            T.True(LedMapper.Compute(Phase.BrakeNow, 1, s0).All(c => c == "#FF0000"), "BrakeNow : tout rouge");
            T.True(LedMapper.Compute(Phase.FlashEarly, 1, s0).All(c => c == "#0000FF"), "Flash trop tot : bleu");
            T.True(LedMapper.Compute(Phase.FlashGood, 1, s0).All(c => c == "#00FF00"), "Flash bon : vert");
            T.True(LedMapper.Compute(Phase.FlashLate, 1, s0).All(c => c == "#FF0000"), "Flash tard : rouge");
            var custom = new CoachSettings { ColorEarly = "12ab34", ColorGood = "pas une couleur" };
            T.True(LedMapper.Compute(Phase.FlashEarly, 1, custom)[3] == "#12AB34", "couleur personnalisee (sans #)");
            T.True(LedMapper.Compute(Phase.FlashGood, 1, custom)[0] == "#00FF00", "couleur invalide -> defaut");

            Console.WriteLine("-- Fichiers de reference");
            string dir = Path.Combine(Path.GetTempPath(), "avixbc_" + Guid.NewGuid().ToString("N"));
            var store = new ReferenceStore(dir);
            var rl = new ReferenceLap { Game = "AssettoCorsa", Track = "ks_nurburgring/GP", Car = "bmw m3?", TrackLengthM = 5100, LapTimeSeconds = 99.5, Points = { new BrakePoint { Position = 0.5, SpeedKmh = 200 }, new BrakePoint { Position = 0.1, SpeedKmh = 150 } } };
            string err;
            T.True(rl.Validate(out err) && rl.Points[0].Position == 0.1, "Validate trie les points");
            store.Save(rl);
            ReferenceLap back;
            T.True(store.TryLoad("AssettoCorsa", "ks_nurburgring/GP", "bmw m3?", out back) && back.Points.Count == 2 && Math.Abs(back.LapTimeSeconds - 99.5) < 1e-9, "sauvegarde / rechargement JSON");
            T.True(!ReferenceStore.FileName("a/b", "c:d", "e*f").Any(c => Path.GetInvalidFileNameChars().Contains(c)), "nom de fichier assaini");
            string bad = Path.Combine(dir, "bad.json"); File.WriteAllText(bad, "{ pas du json");
            T.True(!ReferenceStore.TryReadFile(bad, out back, out err), "JSON casse refuse : " + err);
            File.WriteAllText(bad, "{\"Version\":1,\"Points\":[{\"Position\":7}]}");
            T.True(!ReferenceStore.TryReadFile(bad, out back, out err), "position hors 0..1 refusee : " + err);
            File.WriteAllText(bad, "{\"Version\":1,\"Points\":[]}");
            T.True(!ReferenceStore.TryReadFile(bad, out back, out err), "reference vide refusee");
            try { Directory.Delete(dir, true); } catch { }

            Console.WriteLine("-- Moteur : enregistrement du tour de reference");
            CoachSettings st; var e1 = NewEngine(out st);
            int changes; var sim = MakeReferenced(e1, out changes);
            var r1 = e1.Reference;
            T.True(changes == 1 && r1 != null && r1.Points.Count == 2, "reference creee au 1er tour propre (2 points)");
            T.Near(r1.Points[0].Position, 0.20, 0.002, "point 1 vers 0.20");
            T.Near(r1.Points[1].Position, 0.60, 0.002, "point 2 vers 0.60");
            T.Near(r1.LapTimeSeconds, 100, 0.2, "temps de tour ~100 s");
            T.Near(r1.Points[0].DistanceM, 1000, 12, "distance du point 1 ~1000 m");
            T.Near(r1.Points[0].SpeedKmh, 180, 0.5, "vitesse enregistree");

            Console.WriteLine("-- Moteur : tour de coaching (frein a l'heure)");
            var lap = new List<CoachOutput>();
            // approche du point 1 : on collecte les etats avant le freinage
            while (sim.Pos < 0.199) lap.Add(sim.Step());
            var appr = lap.Where(o => o.Phase == Phase.Approach).ToList();
            T.True(appr.Count > 30, "phase Approach detectee (" + appr.Count + " images)");
            T.Near(appr.First().Progress, 0, 0.1, "progress debute pres de 0");
            T.True(appr.Last().Progress > 0.9, "progress termine pres de 1");
            T.True(appr.Zip(appr.Skip(1), (x, y) => y.Progress >= x.Progress - 1e-9).All(b => b), "progress croissant");
            var mid = appr.OrderBy(o => Math.Abs(o.TimeToBrake - 0.75)).First();
            T.Near(mid.Progress, 0.5, 0.05, "a 0.75 s du point : progress ~0.5");
            T.True(mid.Leds.Count(c => c != "#000000") >= 5 && mid.Leds.Count(c => c != "#000000") <= 6, "a mi-fenetre : 5-6 LED allumees");
            T.True(mid.NextBrakeIndex == 1 && mid.Active, "NextBrakeIndex = 1, Active");
            T.Near(mid.DistanceToBrake / (180 / 3.6), mid.TimeToBrake, 0.01, "DistanceToBrake / vitesse = TimeToBrake");
            T.True(lap.TakeWhile(o => o.Phase == Phase.Off).Count() > 100, "loin du point : Off");
            sim.BrakeStarts = new[] { 0.20, 0.60 };
            var afterBrake = new List<CoachOutput>();
            while (sim.Pos < 0.215) afterBrake.Add(sim.Step());
            T.True(e1.Output.LastResult == 0, "freinage a l'heure : LastResult = 0");
            T.True(Math.Abs(e1.Output.LastErrorMeters.Value) <= 5, "LastErrorMeters dans la tolerance (" + e1.Output.LastErrorMeters + ")");
            var flash = afterBrake.Where(o => o.Phase == Phase.FlashGood).ToList();
            T.True(flash.Count > 0 && flash[0].Leds.All(c => c == "#00FF00"), "flash vert");
            T.Near(flash.Count / 60.0, 0.4, 0.05, "flash dure ~0.4 s");
            T.True(afterBrake.Last().Phase == Phase.Off, "retour a Off apres le flash");

            Console.WriteLine("-- Moteur : trop tot / trop tard / sans freiner");
            foreach (var c in new[] { new { off = -20.0, res = -1, ph = Phase.FlashEarly, col = "#0000FF", n = "trop tot (-20 m)" }, new { off = 20.0, res = 1, ph = Phase.FlashLate, col = "#FF0000", n = "trop tard (+20 m)" } })
            {
                CoachSettings s2; var e2 = NewEngine(out s2); int ch2; var sm = MakeReferenced(e2, out ch2);
                sm.BrakeStarts = new[] { 0.20 + c.off / 5000.0, 0.60 };
                var outs = new List<CoachOutput>();
                while (sm.Pos < 0.23) outs.Add(sm.Step());
                T.True(e2.Output.LastResult == c.res, c.n + " : LastResult = " + c.res);
                T.Near(e2.Output.LastErrorMeters.Value, c.off, 4, c.n + " : LastErrorMeters");
                T.True(outs.Any(o => o.Phase == c.ph && o.Leds.All(x => x == c.col)), c.n + " : flash de la bonne couleur");
                if (c.res == 1) T.True(outs.Any(o => o.Phase == Phase.BrakeNow), "trop tard : le rouge du point de freinage a bien ete affiche avant");
            }
            {
                CoachSettings s3; var e3 = NewEngine(out s3); int ch3; var sm = MakeReferenced(e3, out ch3);
                sm.BrakeStarts = new double[0];
                var outs = new List<CoachOutput>();
                while (sm.Pos < 0.23) outs.Add(sm.Step());
                var bn = outs.Where(o => o.Phase == Phase.BrakeNow).ToList();
                T.Near(bn.Count / 60.0, 0.3, 0.06, "sans freiner : rouge ~0.3 s");
                T.True(bn.All(o => o.Leds.All(x => x == "#FF0000")), "toute la barre rouge au point");
                T.True(e3.Output.LastResult == null, "aucun freinage : LastResult = null");
                T.True(outs.Last().Phase == Phase.Off, "puis eteint");
                sm.BrakeStarts = new[] { 0.55 };  // freinage a ~250 m du point 2 (hors rayon de 150 m) -> ignore
                while (sm.Pos < 0.57) sm.Step();
                T.True(e3.Output.LastResult == null, "freinage a >150 m de toute reference : ignore");
            }

            Console.WriteLine("-- Moteur : validite des tours");
            {
                CoachSettings s4; var e4 = NewEngine(out s4); int ch4 = 0; e4.ReferenceChanged += r => { if (r != null) ch4++; };
                var sm = new Sim(e4) { BrakeStarts = new[] { 0.2 }, LapValid = false };
                sm.RunUntilWrap(); sm.RunUntilWrap();
                T.True(ch4 == 0 && e4.Reference == null, "tour invalide : pas de reference");
                s4.RequireValidLap = false; sm.RunUntilWrap();
                T.True(ch4 == 1, "RequireValidLap=false : accepte");
            }
            {
                CoachSettings s5; var e5 = NewEngine(out s5); int ch5 = 0; e5.ReferenceChanged += r => { if (r != null) ch5++; };
                var sm = new Sim(e5) { BrakeStarts = new[] { 0.2 } };
                sm.RunUntilWrap();
                sm.InPit = true; while (sm.Pos < 0.05) sm.Step(); sm.InPit = false;   // sortie des stands
                sm.RunUntilWrap();
                T.True(ch5 == 0, "tour de sortie des stands : ignore");
                sm.RunUntilWrap();
                T.True(ch5 == 1, "tour propre suivant : accepte");
            }
            {
                CoachSettings s6; var e6 = NewEngine(out s6); int ch6 = 0; e6.ReferenceChanged += r => { if (r != null) ch6++; };
                var sm = new Sim(e6) { BrakeStarts = new[] { 0.2 } };
                sm.RunUntilWrap();
                while (sm.Pos < 0.5) sm.Step();
                sm.Pos = 0.3;   // teleportation (retour aux stands / reset)
                sm.RunUntilWrap();
                T.True(ch6 == 0, "saut de position : tour invalide");
            }
            {
                CoachSettings s7; var e7 = NewEngine(out s7); int ch7 = 0; e7.ReferenceChanged += r => { if (r != null) ch7++; };
                var sm = new Sim(e7) { BrakeStarts = new[] { 0.2 } };
                sm.RunUntilWrap();
                while (sm.Pos < 0.5) sm.Step();
                for (int i = 0; i < 100; i++) e7.Update(new Frame { Time = sm.T += sm.Dt, Position = sm.Pos, Suspended = true });
                T.True(e7.Output.Phase == Phase.Off, "replay / menu : Off");
                sm.RunUntilWrap();
                T.True(ch7 == 0, "replay / menu pendant le tour : tour invalide");
            }
            {
                CoachSettings s8; var e8 = NewEngine(out s8); int ch8 = 0; e8.ReferenceChanged += r => { if (r != null) ch8++; };
                var sm = new Sim(e8) { BrakeStarts = new[] { 0.2 } };
                sm.RunUntilWrap();
                while (sm.Pos < 0.5) sm.Step();
                for (int i = 0; i < 600; i++) e8.Update(new Frame { Time = sm.T += sm.Dt, Position = sm.Pos, Paused = true });   // pause 10 s
                sm.RunUntilWrap();
                T.True(ch8 == 1, "pause en plein tour : le tour reste valide");
                T.Near(e8.Reference.LapTimeSeconds, 100, 0.3, "temps de tour hors pause ~100 s (" + e8.Reference.LapTimeSeconds.ToString("0.00") + ")");
            }

            Console.WriteLine("-- Moteur : meilleur tour / comparaison avec la sauvegarde");
            {
                CoachSettings s9; var e9 = NewEngine(out s9); int ch9; var sm = MakeReferenced(e9, out ch9);
                var seen = new List<ReferenceLap>(); e9.ReferenceChanged += r => seen.Add(r);
                sm.Kmh = 170; sm.RunUntilWrap();
                T.True(seen.Count == 0 && Math.Abs(e9.Reference.LapTimeSeconds - 100) < 0.3, "tour plus lent : reference conservee");
                sm.Kmh = 190; sm.RunUntilWrap();
                T.True(seen.Count == 1 && e9.Reference.LapTimeSeconds < 96, "tour plus rapide : remplace la reference (" + e9.Reference.LapTimeSeconds.ToString("0.0") + " s)");
                e9.ResetReference();
                T.True(seen.Count == 2 && seen[1] == null && e9.Reference == null, "ResetReference notifie (null) et efface la reference");
                sm.RunUntilWrap(); T.True(e9.Reference == null, "apres reset : tour en cours ignore");
                sm.RunUntilWrap(); T.True(e9.Reference != null, "puis nouvelle reference au tour propre suivant");
            }
            {
                // reference chargee depuis le disque, plus rapide que la session : conservee
                CoachSettings sa; var ea = new CoachEngine(sa = new CoachSettings());
                var saved = new ReferenceLap { Game = "G", Track = "T", Car = "C", TrackLengthM = 5000, LapTimeSeconds = 80, Points = { new BrakePoint { Position = 0.2, SpeedKmh = 180 } } };
                ea.SetContext("G", "T", "C", saved);
                var sm = new Sim(ea) { BrakeStarts = new[] { 0.2 } }; int cha = 0; ea.ReferenceChanged += r => cha++;
                sm.RunUntilWrap(); sm.RunUntilWrap();
                T.True(cha == 0 && ea.Output.ReferenceLapTime == 80, "meilleur tour sauvegarde (80 s) non ecrase par un tour de 100 s");
            }

            Console.WriteLine("-- Moteur : cas limites");
            {
                CoachSettings sb; var eb = NewEngine(out sb); int chb; var sm = MakeReferenced(eb, out chb);
                while (sm.Pos < 0.19) sm.Step();
                sm.Kmh = 0; sm.BrakeStarts = new double[0];
                CoachOutput o = null; for (int i = 0; i < 200; i++) o = sm.Step();
                T.True(o.TimeToBrake == 99 && !double.IsNaN(o.Progress) && o.Phase == Phase.Off, "vitesse nulle : pas de division par zero");
                sm.Kmh = 180;
            }
            {
                // circuit sans TrackLength : longueur estimee par integration de la vitesse
                CoachSettings sc; var ec = NewEngine(out sc); int chc; var sm = MakeReferenced(ec, out chc, giveLength: false);
                T.True(ec.Reference != null && Math.Abs(ec.Reference.TrackLengthM - 5000) < 100, "sans TrackLength : longueur estimee ~5000 m (" + (ec.Reference == null ? 0 : ec.Reference.TrackLengthM).ToString("0") + ")");
                var outs = new List<CoachOutput>(); sm.BrakeStarts = new[] { 0.2 + 20.0 / 5000, 0.6 };
                while (sm.Pos < 0.23) outs.Add(sm.Step());
                T.True(outs.Any(x => x.Phase == Phase.Approach) && ec.Output.LastResult == 1, "sans TrackLength : coaching fonctionne des le tour suivant");
            }
            {
                CoachSettings sd; var ed = NewEngine(out sd); sd.Enabled = true;
                var sm = new Sim(ed) { GiveLength = false, BrakeStarts = new[] { 0.2 } };
                var o = sm.Step();
                T.True(!o.ReferenceLoaded && o.Status.Contains("reference"), "pas de reference : statut explicite (" + o.Status + ")");
                sd.Enabled = false; sm.RunUntilWrap(); sm.RunUntilWrap();
                T.True(ed.Output.Phase == Phase.Off, "desactive : Off");
                T.True(ed.Reference != null, "desactive : l'enregistrement de reference continue");
            }
            {
                CoachSettings se; var ee = NewEngine(out se); int che; var sm = MakeReferenced(ee, out che);
                ee.SetContext("G", "T2", "C", null);
                T.True(!ee.Output.ReferenceLoaded && ee.Output.LastResult == null, "changement de circuit / voiture : etat remis a zero");
                var o = ee.Update(new Frame { Time = 1, Valid = false });
                T.True(o.Phase == Phase.Off, "jeu arrete : Off");
                o = ee.Update(new Frame { Time = 2, Position = double.NaN });
                T.True(o.Phase == Phase.Off, "position NaN : Off, pas d'exception");
            }
            {
                var big = new ReferenceLap { LapTimeSeconds = 1 };
                for (int i = 0; i < 300; i++) big.Points.Add(new BrakePoint { Position = i / 300.0 });
                string er; T.True(!big.Validate(out er), "trop de points refuse");
            }

            return T.Done();
        }
    }
}
