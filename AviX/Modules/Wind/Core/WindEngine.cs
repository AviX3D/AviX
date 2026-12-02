using System;
using System.Collections.Generic;

namespace Avix.Wind.Core
{
    /// <summary>Courbe de correction : entree % -> sortie %, interpolation douce (PCHIP : monotone, sans depassement).</summary>
    public static class ResponseCurve
    {
        /// <summary>Points tries, X et Y bornes 0..100, X distincts (le dernier gagne), au moins 2 points (sinon courbe par defaut).</summary>
        public static List<CurvePoint> Normalize(List<CurvePoint> pts)
        {
            var d = new SortedDictionary<double, double>();
            if (pts != null)
                foreach (var p in pts)
                {
                    if (p == null || double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.X) || double.IsInfinity(p.Y)) continue;
                    double x = Math.Max(0, Math.Min(100, p.X)), y = Math.Max(0, Math.Min(100, p.Y));
                    d[x] = y;
                }
            if (d.Count < 2) return WindSettings.DefaultCorrection();
            var res = new List<CurvePoint>();
            foreach (var kv in d) { res.Add(new CurvePoint(kv.Key, kv.Value)); if (res.Count >= 16) break; }
            return res;
        }

        public static double Eval(List<CurvePoint> pts, double x)
        {
            if (double.IsNaN(x)) return 0;
            if (pts == null || pts.Count < 2) return Math.Max(0, Math.Min(100, x));
            int n = pts.Count;
            if (x <= pts[0].X) return pts[0].Y;
            if (x >= pts[n - 1].X) return pts[n - 1].Y;
            var h = new double[n - 1]; var del = new double[n - 1];
            for (int i = 0; i < n - 1; i++) { h[i] = pts[i + 1].X - pts[i].X; del[i] = (pts[i + 1].Y - pts[i].Y) / h[i]; }
            var m = new double[n];
            m[0] = EndSlope(h[0], n > 2 ? h[1] : h[0], del[0], n > 2 ? del[1] : del[0]);
            m[n - 1] = EndSlope(h[n - 2], n > 2 ? h[n - 3] : h[n - 2], del[n - 2], n > 2 ? del[n - 3] : del[n - 2]);
            for (int i = 1; i < n - 1; i++)
            {
                if (del[i - 1] * del[i] <= 0) m[i] = 0;
                else { double w1 = 2 * h[i] + h[i - 1], w2 = h[i] + 2 * h[i - 1]; m[i] = (w1 + w2) / (w1 / del[i - 1] + w2 / del[i]); }
            }
            int k = 0; while (k < n - 2 && x > pts[k + 1].X) k++;
            double t = (x - pts[k].X) / h[k], t2 = t * t, t3 = t2 * t;
            double y = (2 * t3 - 3 * t2 + 1) * pts[k].Y + (t3 - 2 * t2 + t) * h[k] * m[k] + (-2 * t3 + 3 * t2) * pts[k + 1].Y + (t3 - t2) * h[k] * m[k + 1];
            return Math.Max(0, Math.Min(100, y));
        }

        static double EndSlope(double h0, double h1, double d0, double d1)
        {
            double s = ((2 * h0 + h1) * d0 - h0 * d1) / (h0 + h1);
            if (Math.Sign(s) != Math.Sign(d0)) return 0;
            if (Math.Sign(d0) != Math.Sign(d1) && Math.Abs(s) > 3 * Math.Abs(d0)) return 3 * d0;
            return s;
        }
    }

    public static class WindCurve
    {
        /// <summary>Vent base sur la vitesse (%). En mouvement (&gt; 1 km/h) : min + (max - min) x vitesse / vitesse max.
        /// A l'arret : 0, sauf mode cockpit avec moteur allume (min). Donnees invalides : 0.</summary>
        public static double SpeedPower(double speedKmh, double vmax, bool engineOn, WindSettings s)
        {
            if (double.IsNaN(speedKmh) || double.IsInfinity(speedKmh)) speedKmh = 0;
            speedKmh = Math.Abs(speedKmh);
            if (speedKmh > 1)
            {
                double x = vmax > 0 ? speedKmh / vmax : 1;
                if (x > 1) x = 1;
                return s.MinPct + (s.MaxPct - s.MinPct) * x;
            }
            return (s.CockpitEffective && engineOn) ? s.MinPct : 0;
        }

        /// <summary>Signal lateral normalise -1..1 (+ = virage a droite) ; 0 si la donnee manque.</summary>
        public static double LateralNorm(double? lateralRaw, double? yawDegPerSec, WindSettings s)
        {
            double v = 0; bool have = false;
            bool useG = s.BalanceSource == LateralSource.LateralG || (s.BalanceSource == LateralSource.Auto && lateralRaw.HasValue && IsFinite(lateralRaw.Value) && Math.Abs(lateralRaw.Value) > 1e-6);
            if (useG && lateralRaw.HasValue && IsFinite(lateralRaw.Value))
            {
                double g = s.LateralUnit == LateralUnit.MetersPerSecond2 ? lateralRaw.Value / 9.80665 : lateralRaw.Value;
                v = g / s.LateralFullG; have = true;
            }
            else if (s.BalanceSource != LateralSource.LateralG && yawDegPerSec.HasValue && IsFinite(yawDegPerSec.Value))
            {
                v = yawDegPerSec.Value / s.YawFullDegPerSec; have = true;
            }
            if (!have) return 0;
            if (v > 1) v = 1; if (v < -1) v = -1;
            double a = Math.Abs(v), dz = s.LateralDeadzone;
            if (a <= dz) return 0;
            double r = (a - dz) / (1 - dz);
            if (s.InvertSides) v = -v;
            return v < 0 ? -r : r;
        }

        /// <summary>Courbure : en virage a droite (lateral &gt; 0) le cote gauche souffle plus (vent relatif venant de la gauche), le droit moins.
        /// Intensite 100 % : un cote double, l'autre tombe a 0. Resultat borne a cap.</summary>
        public static void Bend(double power, double lateral, double intensityPct, double cap, out double left, out double right)
        {
            if (lateral > 1) lateral = 1; if (lateral < -1) lateral = -1;
            double k = intensityPct / 100.0 * lateral;
            left = Clip(power * (1 + k), cap); right = Clip(power * (1 - k), cap);
        }
        static double Clip(double v, double cap) { return v < 0 ? 0 : (v > cap ? cap : v); }
        static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
    }

    /// <summary>Securite : toute consigne devient 0 si les donnees sont perimees ou la liaison perdue.</summary>
    public static class WindSafety
    {
        public const double StaleSeconds = 1.0;
        public static double Guard(double pct, double frameAgeSeconds, bool linkOk)
        {
            if (!linkOk || double.IsNaN(pct) || double.IsInfinity(pct) || double.IsNaN(frameAgeSeconds) || frameAgeSeconds > StaleSeconds || frameAgeSeconds < -1) return 0;
            return pct < 0 ? 0 : (pct > 100 ? 100 : pct);
        }
    }

    public sealed class WindEngine
    {
        readonly WindSettings _s;
        readonly double[] _cur = new double[3];
        double _lastTime = double.NaN;
        string _ctx = "\u0001";
        double _measured;
        public bool MeasuredDirty;
        public WindOutput Output { get; private set; }

        public WindEngine(WindSettings s) { _s = s; Output = new WindOutput(); }

        public static string ContextKey(string game, string car) { return (game ?? "") + "|" + (car ?? ""); }

        /// <summary>Oublie la vitesse max mesuree du contexte courant.</summary>
        public void ResetMeasured() { _measured = 0; _s.MeasuredMax.Remove(_ctx); MeasuredDirty = true; }

        double Corr(double p) { return p > 0 ? ResponseCurve.Eval(_s.CorrPoints, p) : 0; }

        public WindOutput Update(WindFrame f)
        {
            var s = _s;
            double dt = double.IsNaN(_lastTime) ? 0 : f.Time - _lastTime;
            if (double.IsNaN(dt) || dt < 0) dt = 0; if (dt > 0.5) dt = 0.5;
            _lastTime = f.Time;

            string key = ContextKey(f.Game, f.Car);
            if (key != _ctx) { _ctx = key; double m; _measured = s.MeasuredMax.TryGetValue(key, out m) ? m : 0; }
            double speed = (double.IsNaN(f.SpeedKmh) || double.IsInfinity(f.SpeedKmh)) ? 0 : Math.Abs(f.SpeedKmh);
            bool inRace = f.GameRunning && !f.Paused && !f.InMenu && !f.Replay;
            if (inRace && speed > _measured && speed < 500) { _measured = speed; s.MeasuredMax[key] = Math.Round(speed, 1); MeasuredDirty = true; }
            double used = s.MaxSpeedAuto ? Math.Max(_measured, s.MaxSpeedStart) : s.MaxSpeedManual;

            var t = new double[3];
            string reason = "";
            double target = 0, lat = 0;
            if (!s.Enabled) reason = "Desactive";
            else
            {
                if (inRace)
                {
                    if (f.InPit && s.CutInPits) reason = "Stands";
                    else if (s.SpeedEnabled)
                    {
                        target = WindCurve.SpeedPower(speed, used, f.EngineOn, s);
                        double l = target, r = target;
                        if (s.BendEnabled && s.SpeedL && s.SpeedR && target > 0)
                        {
                            lat = WindCurve.LateralNorm(f.LateralRaw, f.YawRateDegPerSec, s);
                            WindCurve.Bend(target, lat, s.BendPct, s.MaxPct, out l, out r);
                        }
                        if (s.SpeedL) t[0] = l; if (s.SpeedC) t[1] = target; if (s.SpeedR) t[2] = r;
                        if (s.CorrEnabled && s.CorrSpeed) for (int i = 0; i < 3; i++) t[i] = Corr(t[i]);
                    }
                }
                else
                {
                    reason = "Hors course (repos)";
                    if (s.IdleEnabled)
                    {
                        double p = s.CorrEnabled && s.CorrIdle ? Corr(s.IdlePct) : s.IdlePct;
                        if (s.IdleL) t[0] = p; if (s.IdleC) t[1] = p; if (s.IdleR) t[2] = p;
                    }
                }
                if (s.ForcedEnabled)
                {
                    if (s.ForcedL) t[0] = s.ForcedPct; if (s.ForcedC) t[1] = s.ForcedPct; if (s.ForcedR) t[2] = s.ForcedPct;
                }
                if (!s.ChanLeft) t[0] = 0; if (!s.ChanCenter || s.TwoFans) t[1] = 0; if (!s.ChanRight) t[2] = 0;
                if (s.CenterOnSides && !s.TwoFans) { t[0] = Math.Max(t[0], t[1]); t[2] = Math.Max(t[2], t[1]); }
            }
            double step = s.SmoothSeconds <= 0 ? 100 : 100.0 / s.SmoothSeconds * dt;
            for (int i = 0; i < 3; i++)
            {
                double tg = Math.Max(0, Math.Min(100, t[i]));
                _cur[i] = s.SmoothSeconds <= 0 ? tg : (tg > _cur[i] ? Math.Min(tg, _cur[i] + step) : Math.Max(tg, _cur[i] - step));
            }
            Output = new WindOutput { Left = _cur[0], Center = _cur[1], Right = _cur[2], Target = target, Lateral = lat, InRace = inRace, Reason = reason, MeasuredMax = _measured, UsedMax = used };
            return Output;
        }
    }
}
