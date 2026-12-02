using System;
using System.Collections.Generic;
using System.Linq;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    /// <summary>Voiture simulee qui suit un trace (echantillons x,z,frac) a vitesse constante.</summary>
    class Driver
    {
        public List<Sample> Path; public double LengthM = 5000, Kmh = 180, Dt = 1.0 / 60, F, TimeMs;
        public Driver(List<Sample> path, double startFrac = 0) { Path = path; F = startFrac; }

        public Sample At(double f)
        {
            f -= Math.Floor(f);
            int n = Path.Count;
            int i = 0, lo = 0, hi = n - 1;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (Path[mid].F <= f) lo = mid; else hi = mid - 1; }
            i = lo; var a = Path[i]; var b = Path[(i + 1) % n];
            double fb = (i + 1 == n) ? 1.0 : b.F; double t = (f - a.F) / Math.Max(1e-12, fb - a.F);
            return new Sample(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t, f);
        }

        public LearnInput Step()
        {
            F += Kmh / 3.6 * Dt / LengthM; F -= Math.Floor(F); TimeMs += Dt * 1000;
            var s = At(F);
            return new LearnInput { TimeMs = TimeMs, Frac = F, X = s.X, Z = s.Z, SpeedKmh = Kmh, HasCoords = true, LapValid = true, Sector = F < 0.31 ? 1 : (F < 0.67 ? 2 : 3), SectorsCount = 3 };
        }
    }

    static class LearnerTests
    {
        static List<Sample> OvalPath() { return Tracks.FromPolyline(Tracks.DeformedOval(), 2000, 0.2); }

        /// <summary>Fait rouler jusqu'a ce que laps tours aient passe la ligne ; mod peut modifier chaque entree. Renvoie le nombre de passages de ligne ou Feed a renvoye true.</summary>
        static int Drive(TrackLearner l, Driver d, int crossings, Action<Driver, LearnInput> mod, out bool done, int maxSteps = 200000)
        {
            done = false; int cr = 0; double prev = d.F;
            for (int i = 0; i < maxSteps && cr < crossings && !done; i++)
            {
                var inp = d.Step(); if (mod != null) mod(d, inp);
                if (d.F < prev - 0.5) cr++;
                prev = d.F;
                if (l.Feed(inp)) done = true;
            }
            return cr;
        }

        public static void Run()
        {
            T.Section("Apprentissage : tour propre");
            {
                var l = new TrackLearner(); l.Start();
                var d = new Driver(OvalPath(), 0.5);
                bool done; int cr = Drive(l, d, 1, null, out done);
                T.True(!done && l.State == LearnState.Recording, "depart en milieu de tour : l'enregistrement demarre au premier passage de ligne (etat " + l.State + ")");
                cr = Drive(l, d, 1, null, out done);
                T.True(done && l.State == LearnState.Done && l.Result != null, "un tour complet plus tard : tour valide");
                var res = l.Result;
                T.True(res.Samples.Count > 800 && res.Samples.Count < 2600, "echantillons gardes : " + res.Samples.Count);
                T.True(res.Samples[0].F == 0 && res.Samples[res.Samples.Count - 1].F == 1.0, "premier echantillon a frac 0 exactement (interpole sur la ligne), dernier a 1.0");
                var s0 = res.Samples[0]; var sn = res.Samples[res.Samples.Count - 1];
                T.True(Math.Abs(s0.X - sn.X) < 2 && Math.Abs(s0.Z - sn.Z) < 2, "boucle fermee : debut et fin coincident (< 2 m)");
                T.True(res.SectorsFromGame && Math.Abs(res.S1End / 65535.0 - 0.31) < 0.002 && Math.Abs(res.S2End / 65535.0 - 0.67) < 0.002, "secteurs du jeu : limites a 31 % et 67 % (" + res.S1End + ", " + res.S2End + ")");
                string err; var m = TrackModel.Create("G", "C", "L", "Test", res.Samples, res.S1End, res.S2End, res.SectorsFromGame, 0, false, out err);
                T.True(m != null && TrackBuilder.ValidatePoints(m.GetPoints(), out err) && m.Breaks == 0, "le tour appris donne un trace valide et connexe (" + (m == null ? err : m.PointCount + " points") + ")");
                T.True(l.Feed(d.Step()) == false, "apres Done : plus rien n'est traite");
            }

            T.Section("Apprentissage : tour invalide, stands, saut, sens inverse, pause, menu");
            {
                // tour invalide en cours de route -> abandon ; le tour suivant propre est appris
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9);
                bool done; Drive(l, d, 1, null, out done);            // passe la ligne : enregistrement
                T.True(l.State == LearnState.Recording, "invalide : enregistrement demarre");
                // tour invalide declare a 40 % : on roule jusqu'a 50 %
                for (int k = 0; k < 100000 && !(d.F > 0.5 && d.F < 0.6); k++) { var inp = d.Step(); if (d.F > 0.4 && d.F < 0.45) inp.LapValid = false; if (l.Feed(inp)) break; }
                T.True(l.State == LearnState.WaitingForLine, "tour invalide a 40 % : abandon, attente de la ligne (" + l.Message + ")");
                // la fin du tour invalide : on passe la ligne avec un tour redevenu valide -> nouveau depart, PAS de tour valide
                Drive(l, d, 1, null, out done);
                T.True(!done && l.State == LearnState.Recording, "passage de ligne apres un tour invalide : pas de tour valide, nouveau depart");
                // le passage de ligne ci-dessus a rouvert un enregistrement (tour suivant propre) : on le termine
                Drive(l, d, 1, null, out done);
                T.True(done, "le tour propre suivant est appris");
            }
            {
                // invalide AU passage de ligne : on ne demarre pas
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, (dd, i) => { i.LapValid = false; }, out done);
                T.True(l.State == LearnState.WaitingForLine, "ligne franchie avec un tour invalide : pas de depart");
                Drive(l, d, 1, null, out done);
                T.True(l.State == LearnState.Recording, "ligne suivante avec un tour valide : depart");
            }
            {
                // entree aux stands pendant le tour
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, null, out done);
                Drive(l, d, 1, (dd, i) => { if (dd.F > 0.85 && dd.F < 0.99) i.InPit = true; }, out done);
                T.True(!done, "stands avant la fin du tour : tour non valide");
                // sortie des stands apres la ligne : le passage de ligne a eu lieu "aux stands" -> pas de depart
                var l2 = new TrackLearner(); l2.Start(); var d2 = new Driver(OvalPath(), 0.97);
                Drive(l2, d2, 1, (dd, i) => { i.InPit = true; }, out done);
                T.True(l2.State == LearnState.WaitingForLine, "passage de ligne dans la voie des stands : ignore");
            }
            {
                // teleportation (retour au stand / reset) a 30 % -> saut de frac
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, null, out done);
                int steps = 0;
                Drive(l, d, 1, (dd, i) =>
                {
                    steps++;
                    if (dd.F > 0.3 && dd.F < 0.3005 && steps < 100000) { dd.F = 0.62; var s = dd.At(0.62); i.Frac = 0.62; i.X = s.X; i.Z = s.Z; }
                }, out done);
                T.True(!done, "teleportation 0.30 -> 0.62 : tour abandonne (" + l.State + ")");
            }
            {
                // coordonnees qui sautent alors que frac reste plausible (autre repere)
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, null, out done);
                Drive(l, d, 1, (dd, i) => { if (dd.F > 0.5) { i.X += 5000; i.Z += 5000; } }, out done);
                T.True(!done, "saut de coordonnees de 7 km : tour abandonne");
            }
            {
                // roulage a contre-sens : frac decroissant
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.1); d.Kmh = -180; bool done;
                for (int i = 0; i < 20000 && !done_(l); i++) { var inp = d.Step(); l.Feed(inp); }
                T.True(l.State == LearnState.WaitingForLine, "marche arriere / contre-sens : jamais d'enregistrement valide");
            }
            {
                // pause 3 s au milieu du tour : le tour reste valide
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, null, out done);
                int pauseSteps = 0;
                Drive(l, d, 1, (dd, i) => { if (dd.F > 0.5 && pauseSteps < 180) { pauseSteps++; i.Paused = true; dd.F -= dd.Kmh / 3.6 * dd.Dt / dd.LengthM; } }, out done);
                T.True(pauseSteps == 180 && done, "pause de 3 s a mi-tour : le tour est tout de meme valide");
            }
            {
                // menu / replay a mi-tour -> abandon
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 1, null, out done);
                Drive(l, d, 1, (dd, i) => { if (dd.F > 0.5 && dd.F < 0.52) i.Suspended = true; }, out done);
                T.True(!done, "replay / menu a mi-tour : tour abandonne");
                l.Feed(new LearnInput { Valid = false });
                T.True(l.State != LearnState.Recording, "jeu arrete : plus d'enregistrement");
            }

            T.Section("Apprentissage : donnees pauvres ou absentes");
            {
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.5); bool done;
                Drive(l, d, 3, (dd, i) => { i.HasCoords = false; }, out done, 4000);
                T.True(l.State == LearnState.Failed && l.NoCoordinates && l.Message.Contains("coordonnees"), "jeu sans coordonnees : message clair (" + l.Message + ")");
                T.True(!l.Feed(d.Step()), "apres l'echec : plus de calcul inutile");
                l.Start();
                T.True(l.State == LearnState.WaitingForLine && !l.NoCoordinates, "Start() remet l'apprentissage a zero");
            }
            {
                // coordonnees constantes (0,0 recopie)
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 3, (dd, i) => { i.X = 12; i.Z = 34; }, out done);
                T.True(!done && l.State != LearnState.Done, "coordonnees constantes : tour rejete (" + l.Message + ")");
            }
            {
                // mise a jour trop lente : 0,5 Hz a 300 km/h sur 5 km -> trous de plus de 2 % du tour
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); d.Dt = 2.0; d.Kmh = 300; bool done;
                Drive(l, d, 3, null, out done);
                T.True(!done, "echantillonnage trop lent (trous > 2 %) : tour rejete");
            }
            {
                // circuit point a point : la frac revient a 0 mais la voiture est loin du depart
                var line = Enumerable.Range(0, 1500).Select(i => new Sample(i * 3.0, Math.Sin(i / 100.0) * 50, i / 1500.0)).ToList();
                var l = new TrackLearner(); l.Start(); var d = new Driver(line, 0.9); bool done;
                // le "retour" brutal de la voiture vers le depart se fait hors tour (teleportation) : pas de saut dans le tour
                Drive(l, d, 3, null, out done);
                T.True(!done, "trace non ferme (point a point) : rejete (" + l.Message + ")");
            }
            {
                // frac invalide / NaN ignores sans exception
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.5); bool done;
                Drive(l, d, 2, (dd, i) => { if (i.Frac > 0.2 && i.Frac < 0.2001) i.Frac = double.NaN; if (i.Frac > 0.6 && i.Frac < 0.6001) { i.X = double.NaN; } }, out done);
                T.True(true, "frac NaN et coordonnees NaN : aucune exception (" + l.State + ")");
            }
            {
                // secteurs : jeu a index 0..2 ou 2 secteurs -> repli en tiers
                var l = new TrackLearner(); l.Start(); var d = new Driver(OvalPath(), 0.9); bool done;
                Drive(l, d, 2, (dd, i) => { i.Sector = i.Sector - 1; }, out done);
                T.True(done && !l.Result.SectorsFromGame && l.Result.S1End == 21845 && l.Result.S2End == 43690, "secteurs a index 0..2 : repli en 3 tiers egaux");
                var l2 = new TrackLearner(); l2.Start(); var d2 = new Driver(OvalPath(), 0.9);
                Drive(l2, d2, 2, (dd, i) => { i.SectorsCount = 2; }, out done);
                T.True(done && !l2.Result.SectorsFromGame, "2 secteurs seulement : repli en 3 tiers egaux");
                var l3 = new TrackLearner(); l3.Start(); var d3 = new Driver(OvalPath(), 0.9);
                Drive(l3, d3, 2, (dd, i) => { i.Sector = 0; i.SectorsCount = 0; }, out done);
                T.True(done && !l3.Result.SectorsFromGame, "jeu sans secteurs : repli en 3 tiers egaux");
            }
        }

        static bool done_(TrackLearner l) { return l.State == LearnState.Done; }
    }
}
