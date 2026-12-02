using System;
using System.Collections.Generic;

namespace Avix.BrakeCoach.Core
{
    public static class TrackMath
    {
        /// <summary>Difference a-b ramenee dans [-0.5, 0.5) (gestion du bouclage de la ligne).</summary>
        public static double WrapDelta(double a, double b)
        {
            double d = (a - b) % 1.0;
            if (d >= 0.5) d -= 1.0;
            if (d < -0.5) d += 1.0;
            return d;
        }

        /// <summary>Distance devant la voiture (fraction de tour, 0..1) jusqu'a target.</summary>
        public static double Ahead(double pos, double target)
        {
            double d = (target - pos) % 1.0;
            if (d < 0) d += 1.0;
            return d;
        }

        public static double Clamp01(double v)
        {
            if (v < 0) return 0;
            if (v > 0.999999) return 0.999999;
            return v;
        }

        /// <summary>
        /// Prochain point de freinage devant la voiture. Les points deja "consommes" (NaN = libre) sont ignores.
        /// Un point juste derriere la voiture (moins de marginPct) reste candidat avec une distance negative
        /// (zone de freinage "maintenant"). Gere le passage de la ligne d'arrivee.
        /// Renvoie l'index (-1 si aucun) et l'avance en fraction de tour (peut etre negative).
        /// </summary>
        public static int FindNext(IList<BrakePoint> pts, double pos, double marginPct, double[] consumedAt, out double aheadPct)
        {
            aheadPct = 0;
            int best = -1; double bestAhead = double.MaxValue;
            if (pts == null) return -1;
            for (int i = 0; i < pts.Count; i++)
            {
                if (consumedAt != null && i < consumedAt.Length && !double.IsNaN(consumedAt[i])) continue;
                double a = Ahead(pos, pts[i].Position);
                if (a > 1.0 - marginPct) a -= 1.0; // juste depasse
                if (a < bestAhead) { bestAhead = a; best = i; }
            }
            aheadPct = best >= 0 ? bestAhead : 0;
            return best;
        }

        /// <summary>Temps avant le point (s), null si vitesse trop faible (protection division par ~0).</summary>
        public static double? TimeToPoint(double distanceM, double speedKmh, double minSpeedKmh)
        {
            if (double.IsNaN(speedKmh) || speedKmh < Math.Max(minSpeedKmh, 0.5)) return null;
            double v = speedKmh / 3.6;
            return distanceM / v;
        }

        /// <summary>-1 trop tot / 0 bon / +1 trop tard, a partir de l'ecart en metres (reel - reference).</summary>
        public static int Classify(double errorMeters, double toleranceMeters)
        {
            if (errorMeters < -toleranceMeters) return -1;
            if (errorMeters > toleranceMeters) return 1;
            return 0;
        }
    }

    /// <summary>Detection du debut de freinage avec hysteresis (relache a 50 % du seuil).</summary>
    public sealed class BrakeDetector
    {
        public double ThresholdPct = 10;
        public double ReleaseFraction = 0.5;
        bool _active;
        public bool Active { get { return _active; } }

        /// <summary>Initialise l'etat sans declencher d'evenement (apres pause, reprise...).</summary>
        public void Prime(double brakePct) { _active = brakePct >= ThresholdPct; }

        /// <summary>true uniquement sur le front montant.</summary>
        public bool Update(double brakePct)
        {
            if (!_active)
            {
                if (brakePct >= ThresholdPct) { _active = true; return true; }
            }
            else if (brakePct < ThresholdPct * ReleaseFraction) _active = false;
            return false;
        }
    }
}
