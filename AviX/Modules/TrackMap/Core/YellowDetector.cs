using System;
using System.Collections.Generic;

namespace Avix.TrackMap.Core
{
    /// <summary>
    /// Drapeau jaune local, sans dépendre du jeu : repère les voitures arrêtées ou très lentes en piste
    /// (accident, tête-à-queue) à partir de l'évolution de leur position sur le tour.
    /// Ne déclenche rien quand tout le monde roule lentement (tour de formation, départ, voiture de sécurité).
    /// </summary>
    public sealed class YellowDetector
    {
        public double SlowKmh = 35;          // en dessous : voiture « lente »
        public double FastKmh = 60;          // au dessus : la voiture repart, plus de jaune
        public double SlowForMs = 1500;      // lente depuis au moins 1,5 s
        public double MinSampleMs = 250;     // pas de mesure plus fine (positions bruitées)
        public double WarmupMs = 3000;       // une voiture qui vient d'apparaître n'est pas jugée

        sealed class St { public double Frac, T, FirstSeen, Kmh = -1, SlowSince = -1; public bool Yellow; public double Seen; }
        readonly Dictionary<string, St> _cars = new Dictionary<string, St>();

        public static string KeyOf(CarInfo c)
        {
            if (c == null) return "";
            if (c.IsPlayer) return "\u0001player";
            if (!string.IsNullOrEmpty(c.Id)) return c.Id;
            return (c.Number ?? "") + "|" + (c.Class ?? "");
        }

        /// <summary>Met à jour l'état avec un instantané ; renvoie les clés des voitures à l'origine d'un jaune.</summary>
        public HashSet<string> Update(RaceSnapshot s)
        {
            lock (_cars) return UpdateLocked(s);
        }

        HashSet<string> UpdateLocked(RaceSnapshot s)
        {
            var res = new HashSet<string>();
            if (s == null || !s.Valid || s.Paused || s.Suspended || s.Cars == null) return res;
            double len = s.TrackLengthM, now = s.TimeMs;
            if (!(len > 100) || double.IsNaN(len)) return res;

            int known = 0, fast = 0;
            bool sawPlayer = false;
            foreach (var c in s.Cars)
            {
                if (c == null || !c.Connected) continue;
                double f;
                bool isPlayer = c.IsPlayer;
                if (isPlayer) { sawPlayer = true; }
                if (!FrameBuilder.NormalizeFrac(isPlayer ? s.Frac : c.Frac, out f)) continue;
                bool pit = c.InPit || (isPlayer && s.InPit);
                Step(KeyOf(c), f, now, len, pit, isPlayer && s.SpeedKmh >= 0 ? s.SpeedKmh : -1, ref known, ref fast);
            }
            if (!sawPlayer)
            {
                double f;
                if (FrameBuilder.NormalizeFrac(s.Frac, out f)) Step("\u0001player", f, now, len, s.InPit, s.SpeedKmh, ref known, ref fast);
            }

            // oubli des voitures disparues
            var gone = new List<string>();
            foreach (var kv in _cars) if (now - kv.Value.Seen > 5000) gone.Add(kv.Key);
            foreach (var k in gone) _cars.Remove(k);

            // tout le monde lent (formation, départ, voiture de sécurité) : pas de jaune local
            bool normalRace = known >= 2 && fast * 10 >= known * 6;
            foreach (var kv in _cars)
            {
                var st = kv.Value;
                if (st.Seen != now) continue;
                if (normalRace && st.Yellow) res.Add(kv.Key);
            }
            return res;
        }

        void Step(string key, double frac, double now, double len, bool pit, double knownKmh, ref int known, ref int fast)
        {
            St st;
            if (!_cars.TryGetValue(key, out st)) { st = new St { Frac = frac, T = now, FirstSeen = now }; _cars[key] = st; }
            st.Seen = now;
            double dt = now - st.T;
            if (knownKmh >= 0) { st.Kmh = knownKmh; st.Frac = frac; st.T = now; }
            else if (dt >= MinSampleMs)
            {
                double d = frac - st.Frac;
                if (d < -0.5) d += 1; else if (d > 0.5) d -= 1;
                double kmh = Math.Abs(d) * len / (dt / 1000.0) * 3.6;
                if (dt > 3000 || kmh > 450) kmh = -1;                       // trou de données / téléportation
                if (kmh >= 0) st.Kmh = st.Kmh < 0 ? kmh : st.Kmh * 0.4 + kmh * 0.6;
                st.Frac = frac; st.T = now;
            }
            if (pit || st.Kmh < 0 || now - st.FirstSeen < WarmupMs) { st.SlowSince = -1; st.Yellow = false; return; }
            known++;
            if (st.Kmh > FastKmh) fast++;
            if (st.Kmh < SlowKmh) { if (st.SlowSince < 0) st.SlowSince = now; if (now - st.SlowSince >= SlowForMs) st.Yellow = true; }
            else if (st.Kmh > FastKmh) { st.SlowSince = -1; st.Yellow = false; }
        }
    }
}
