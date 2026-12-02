using System;
using System.Collections.Generic;
using System.Globalization;

namespace Avix.DashLeds.Core
{
    public enum IdleMode { Off = 0, Breath = 1 }
    public enum DashPhase { Off = 0, Idle = 1, Startup = 2, Running = 3, PitLimiter = 4 }

    public sealed class DashSettings
    {
        public bool Enabled = true;
        public string PresetName = "Bandeau 32 LED (8 + 16 + 8)";
        // vide au depart (Newtonsoft AJOUTE aux listes deja remplies : un defaut non vide serait double a chaque lecture) ; rempli par Sanitize
        public LedPreset Custom = new LedPreset();
        public double Brightness = 100;             // % global

        public bool ShiftEnabled = true;
        public double ShiftStartPct = 75, ShiftFullPct = 92, ShiftBlinkPct = 97;
        public double BlinkHz = 2.5;                // <= 3 Hz (securite photosensibilite), impose par Sanitize
        public bool ShiftFromEdges = true;          // true : des bords vers le centre ; false : de gauche a droite
        public bool UseRedlineRpm = false;          // true : reference = tr/min de la ligne rouge si le jeu la donne, sinon regime max
        public string PerGearRpm = "";              // ex. "1=6500;2=7000" : tr/min = 100 % pour ce rapport (vide = non utilise)
        public string ColorShiftLow = "#00FF00", ColorShiftMid = "#FFB000", ColorShiftHigh = "#FF0000", ColorShiftBlink = "#2040FF";

        public bool PitEnabled = true;
        public double PitBlinkHz = 2;
        public string ColorPit = "#FF6000";

        public bool FlagsEnabled = true;
        public double GreenSeconds = 4;
        public string ColorYellow = "#FFD000", ColorBlue = "#0040FF", ColorGreen = "#00FF00", ColorRed = "#FF0000", ColorWhite = "#FFFFFF";

        public bool FuelEnabled = true;
        public double FuelAlertLaps = 2;            // tours d'essence restants (0 = ignore)
        public double FuelAlertPct = 8;             // % du reservoir (0 = ignore)
        public double TimeAlertSeconds = 0;         // temps de session restant (0 = ignore)
        public string ColorFuel = "#FF8000";

        public bool StartupEnabled = true;
        public double StartupSeconds = 3;
        public string ColorStartup = "#C1C107";     // jaune AVIX

        public IdleMode Idle = IdleMode.Breath;
        public double IdleBrightness = 20;          // % de la luminosite
        public double IdleBreathSeconds = 4;
        public string ColorIdle = "#C1C107";

        static double C(double v, double lo, double hi, double d) { if (double.IsNaN(v) || double.IsInfinity(v)) return d; return v < lo ? lo : (v > hi ? hi : v); }
        static string Col(string s, string d) { Rgb c; return Rgb.TryParse(s, out c) ? c.ToHex() : d; }

        public void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(PresetName)) PresetName = "Bandeau 32 LED (8 + 16 + 8)";
            if (Custom == null || Custom.Segments == null) Custom = new LedPreset();
            Custom.Name = LedPresets.CustomName;
            foreach (var s in Custom.Segments.ToArray()) if (s == null || s.Count <= 0) Custom.Segments.Remove(s);
            if (Custom.Segments.Count == 0) Custom = LedPresets.DefaultCustom();
            foreach (var s in Custom.Segments) { if (s.Count > LedLayout.MaxLeds) s.Count = LedLayout.MaxLeds; if (!Enum.IsDefined(typeof(Side), s.Side)) s.Side = Side.Top; }
            if (!Enum.IsDefined(typeof(IdleMode), Idle)) Idle = IdleMode.Breath;
            Brightness = C(Brightness, 0, 100, 100);
            ShiftStartPct = C(ShiftStartPct, 0, 99, 75);
            ShiftFullPct = C(ShiftFullPct, ShiftStartPct + 1, 100, 92);
            ShiftBlinkPct = C(ShiftBlinkPct, ShiftFullPct, 120, 97);
            BlinkHz = C(BlinkHz, 0.5, 3, 2.5);
            PitBlinkHz = C(PitBlinkHz, 0.5, 3, 2);
            GreenSeconds = C(GreenSeconds, 0, 30, 4);
            FuelAlertLaps = C(FuelAlertLaps, 0, 99, 2);
            FuelAlertPct = C(FuelAlertPct, 0, 100, 8);
            TimeAlertSeconds = C(TimeAlertSeconds, 0, 86400, 0);
            StartupSeconds = C(StartupSeconds, 3, 10, 3);   // >= 3 s : les 2 flashs de la phase 3 restent sous 3 Hz
            IdleBrightness = C(IdleBrightness, 0, 100, 20);
            IdleBreathSeconds = C(IdleBreathSeconds, 1, 30, 4);
            PerGearRpm = PerGearRpm ?? "";
            ColorShiftLow = Col(ColorShiftLow, "#00FF00"); ColorShiftMid = Col(ColorShiftMid, "#FFB000"); ColorShiftHigh = Col(ColorShiftHigh, "#FF0000"); ColorShiftBlink = Col(ColorShiftBlink, "#2040FF");
            ColorPit = Col(ColorPit, "#FF6000"); ColorYellow = Col(ColorYellow, "#FFD000"); ColorBlue = Col(ColorBlue, "#0040FF");
            ColorGreen = Col(ColorGreen, "#00FF00"); ColorRed = Col(ColorRed, "#FF0000"); ColorWhite = Col(ColorWhite, "#FFFFFF");
            ColorFuel = Col(ColorFuel, "#FF8000"); ColorStartup = Col(ColorStartup, "#C1C107"); ColorIdle = Col(ColorIdle, "#C1C107");
        }

        public LedPreset ResolvePreset() { return LedPresets.Resolve(PresetName, Custom); }

        /// <summary>"1=6500;2=7000" -> dictionnaire (entrees invalides ignorees).</summary>
        public Dictionary<int, double> ParsePerGear()
        {
            var d = new Dictionary<int, double>();
            foreach (var part in (PerGearRpm ?? "").Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=');
                int g; double v;
                if (kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out g)
                    && double.TryParse(kv[1].Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && !double.IsInfinity(v)) d[g] = v;
            }
            return d;
        }
    }

    /// <summary>Entrees d'un calcul d'affichage (normalisees par le SimHubAdapter).</summary>
    public struct DashFrame
    {
        public double Time;                       // secondes
        public bool InGame;                       // jeu en cours ET pas en menu / pause
        public double Rpm, MaxRpm, RedlineRpm;
        public int Gear;                          // -1 marche arriere, 0 neutre, 1.. ; int.MinValue = inconnu
        public bool PitLimiter;
        public bool FlagYellow, FlagBlue, FlagGreen, FlagRed, FlagCheckered, FlagWhite;
        public double? FuelPercent, FuelLaps, SessionTimeLeft;
        public double StartupElapsed;             // < 0 : pas d'animation
        public double GreenElapsed;               // secondes depuis le passage du drapeau vert (grand = ancien)
    }

    public sealed class DashOutput
    {
        public string[] Colors = new string[0];   // "#RRGGBB", index PHYSIQUE
        public DashPhase Phase;
        public double ShiftPercent;               // 0..100
        public string Active = "";                // effets visibles (texte pour l'ecran)
    }

    public static class DashEffects
    {
        public static bool BlinkOn(double t, double hz)
        {
            if (hz > 3) hz = 3; if (hz <= 0 || double.IsNaN(hz) || double.IsNaN(t)) return true;
            double ph = t * hz; ph -= Math.Floor(ph);
            return ph < 0.5;
        }

        /// <summary>Reference de tr/min (= 100 %).</summary>
        public static double ReferenceRpm(DashFrame f, DashSettings s)
        {
            var pg = s.ParsePerGear();
            double v;
            if (f.Gear != int.MinValue && pg.TryGetValue(f.Gear, out v)) return v;
            if (s.UseRedlineRpm && f.RedlineRpm > 0) return f.RedlineRpm;
            return f.MaxRpm;
        }

        public static double ShiftPercent(DashFrame f, DashSettings s)
        {
            double r = ReferenceRpm(f, s);
            if (!(r > 0) || double.IsNaN(f.Rpm) || double.IsInfinity(f.Rpm) || f.Rpm <= 0) return 0;
            double p = f.Rpm / r * 100;
            return p < 0 ? 0 : (p > 100 ? 100 : p);
        }

        public static DashOutput Render(LedLayout lay, DashSettings s, DashFrame f)
        {
            var px = new Rgb[lay.Total];
            var o = new DashOutput { ShiftPercent = Math.Round(ShiftPercent(f, s), 1) };
            var active = new List<string>();

            if (!s.Enabled) { o.Phase = DashPhase.Off; }
            else if (!f.InGame)
            {
                if (s.Idle == IdleMode.Breath)
                {
                    double ph = f.Time / s.IdleBreathSeconds * 2 * Math.PI;
                    double k = 0.5 - 0.5 * Math.Cos(ph);                    // 0..1
                    var c = Rgb.Parse(s.ColorIdle, Rgb.Black).Scale(s.IdleBrightness / 100.0 * (0.15 + 0.85 * k));
                    for (int i = 0; i < px.Length; i++) px[i] = c;
                    o.Phase = DashPhase.Idle; active.Add("repos");
                }
                else o.Phase = DashPhase.Off;
            }
            else if (s.StartupEnabled && f.StartupElapsed >= 0 && f.StartupElapsed < s.StartupSeconds)
            {
                Startup(px, lay.Path, Rgb.Parse(s.ColorStartup, Rgb.Black), f.StartupElapsed, s.StartupSeconds);
                o.Phase = DashPhase.Startup; active.Add("demarrage");
            }
            else
            {
                o.Phase = DashPhase.Running;
                // 1) cotes : drapeaux > alerte carburant/temps
                if (!RenderFlags(px, lay, s, f, active)) RenderFuel(px, lay, s, f, active);
                // 2) haut : limiteur de stand > shift-lights
                if (s.PitEnabled && f.PitLimiter)
                {
                    o.Phase = DashPhase.PitLimiter; active.Add("limiteur");
                    if (BlinkOn(f.Time, s.PitBlinkHz)) { var c = Rgb.Parse(s.ColorPit, Rgb.Black); foreach (int i in lay.Top) px[i] = c; }
                }
                else if (s.ShiftEnabled) RenderShift(px, lay, s, f, o.ShiftPercent, active);
            }

            double b = s.Brightness / 100.0;
            o.Colors = new string[px.Length];
            for (int i = 0; i < px.Length; i++) o.Colors[i] = px[i].Scale(b).ToHex();
            o.Active = string.Join(", ", active.ToArray());
            return o;
        }

        static void RenderShift(Rgb[] px, LedLayout lay, DashSettings s, DashFrame f, double pct, List<string> active)
        {
            int n = lay.Top.Length;
            if (n == 0 || pct <= s.ShiftStartPct) return;
            if (pct >= s.ShiftBlinkPct)
            {
                active.Add("shift (clignotant)");
                if (BlinkOn(f.Time, s.BlinkHz)) { var c = Rgb.Parse(s.ColorShiftBlink, Rgb.Black); foreach (int i in lay.Top) px[i] = c; }
                return;
            }
            double q = (pct - s.ShiftStartPct) / (s.ShiftFullPct - s.ShiftStartPct);
            if (q > 1) q = 1;
            int ranks = s.ShiftFromEdges ? (n + 1) / 2 : n;
            int lit = (int)Math.Ceiling(q * ranks - 1e-9);
            if (q > 0 && lit < 1) lit = 1;
            Rgb lo = Rgb.Parse(s.ColorShiftLow, Rgb.Black), mid = Rgb.Parse(s.ColorShiftMid, Rgb.Black), hi = Rgb.Parse(s.ColorShiftHigh, Rgb.Black);
            for (int i = 0; i < n; i++)
            {
                int rank = s.ShiftFromEdges ? Math.Min(i, n - 1 - i) : i;
                if (rank >= lit) continue;
                double frac = (rank + 0.5) / ranks;
                px[lay.Top[i]] = frac < 0.4 ? lo : (frac < 0.75 ? mid : hi);
            }
            active.Add("shift");
        }

        /// <summary>Renvoie true si un drapeau occupe les cotes.</summary>
        static bool RenderFlags(Rgb[] px, LedLayout lay, DashSettings s, DashFrame f, List<string> active)
        {
            if (!s.FlagsEnabled) return false;
            int[] sides = lay.Sides;
            if (sides.Length == 0) return false;
            Rgb c; string name;
            if (f.FlagRed) { name = "drapeau rouge"; c = Rgb.Parse(s.ColorRed, Rgb.Black); if (!BlinkOn(f.Time, 2)) c = Rgb.Black; }
            else if (f.FlagYellow) { name = "drapeau jaune"; c = Rgb.Parse(s.ColorYellow, Rgb.Black); }
            else if (f.FlagBlue) { name = "drapeau bleu"; c = Rgb.Parse(s.ColorBlue, Rgb.Black); if (!BlinkOn(f.Time, 2)) c = Rgb.Black; }
            else if (f.FlagCheckered)
            {
                name = "damier";
                Rgb w = Rgb.Parse(s.ColorWhite, Rgb.Black);
                int phase = BlinkOn(f.Time, 2) ? 0 : 1;
                for (int k = 0; k < sides.Length; k++) px[sides[k]] = ((k + phase) % 2 == 0) ? w : Rgb.Black;
                active.Add(name); return true;
            }
            else if (f.FlagGreen && f.GreenElapsed >= 0 && f.GreenElapsed < s.GreenSeconds) { name = "drapeau vert"; c = Rgb.Parse(s.ColorGreen, Rgb.Black); }
            else return false;
            foreach (int i in sides) px[i] = c;
            active.Add(name);
            return true;
        }

        static void RenderFuel(Rgb[] px, LedLayout lay, DashSettings s, DashFrame f, List<string> active)
        {
            if (!s.FuelEnabled) return;
            bool alert = false;
            if (s.FuelAlertLaps > 0 && f.FuelLaps.HasValue && f.FuelLaps.Value > 0 && f.FuelLaps.Value <= s.FuelAlertLaps) alert = true;
            if (s.FuelAlertPct > 0 && f.FuelPercent.HasValue && f.FuelPercent.Value >= 0 && f.FuelPercent.Value <= s.FuelAlertPct && f.FuelPercent.Value > 0) alert = true;
            if (s.TimeAlertSeconds > 0 && f.SessionTimeLeft.HasValue && f.SessionTimeLeft.Value > 0 && f.SessionTimeLeft.Value <= s.TimeAlertSeconds) alert = true;
            if (!alert) return;
            active.Add("alerte carburant/temps");
            if (!BlinkOn(f.Time, 1)) return;
            var c = Rgb.Parse(s.ColorFuel, Rgb.Black);
            foreach (int i in lay.Sides) px[i] = c;
        }

        /// <summary>Animation de demarrage, SANS ETAT : fonction pure du temps ecoule t (comme les scripts Date.now()).
        /// 0-40 % : comete jaune qui parcourt tout le contour ; 40-65 % : comete retour, plus rapide ; 65-90 % : 2 flashs ; 90-100 % : fondu.</summary>
        public static void Startup(Rgb[] px, int[] path, Rgb color, double t, double duration)
        {
            int n = path.Length;
            if (n == 0 || duration <= 0 || t < 0 || t >= duration) return;
            double u = t / duration;
            int tail = Math.Max(3, n / 6);
            if (u < 0.40) Comet(px, path, color, u / 0.40, tail, false);
            else if (u < 0.65) Comet(px, path, color, (u - 0.40) / 0.25, tail, true);
            else if (u < 0.90)
            {
                double sub = (u - 0.65) / 0.25;
                double fr = sub * 2; fr -= Math.Floor(fr);
                if (fr < 0.5) for (int i = 0; i < n; i++) px[path[i]] = color;
            }
            else { double k = 1 - (u - 0.90) / 0.10; for (int i = 0; i < n; i++) px[path[i]] = color.Scale(k); }
        }

        static void Comet(Rgb[] px, int[] path, Rgb color, double p, int tail, bool backward)
        {
            int n = path.Length;
            double head = p * (n - 1 + tail);
            for (int i = 0; i < n; i++)
            {
                double d = head - i;
                if (d < 0 || d > tail) continue;
                double b = Math.Pow(1 - d / tail, 1.5);
                int phys = backward ? path[n - 1 - i] : path[i];
                px[phys] = color.Scale(b);
            }
        }
    }

    /// <summary>Etat entre deux trames : declenche l'animation de demarrage a l'arrivee en piste, suit le drapeau vert.</summary>
    public sealed class DashEngine
    {
        readonly DashSettings _s;
        bool _prevInGame, _prevGreen, _first = true;
        double _startAt = double.NaN, _greenAt = double.NaN;
        public DashOutput Output { get; private set; }
        public LedLayout Layout { get; private set; }
        public string LayoutKey = "";

        public DashEngine(DashSettings s) { _s = s; Rebuild(); Output = new DashOutput { Colors = new string[Layout.Total] }; for (int i = 0; i < Layout.Total; i++) Output.Colors[i] = "#000000"; }

        /// <summary>A appeler quand le preset ou le preset personnalise change.</summary>
        public void Rebuild() { Layout = LedLayout.Build(_s.ResolvePreset()); }
        public void PlayStartup(double now) { _startAt = now; }

        public DashOutput Update(DashFrame f)
        {
            if (f.InGame && !_prevInGame && !_first) _startAt = f.Time;
            if (f.InGame && _first) _startAt = f.Time;
            _first = false; _prevInGame = f.InGame;
            if (f.FlagGreen && !_prevGreen) _greenAt = f.Time;
            _prevGreen = f.FlagGreen;
            f.StartupElapsed = double.IsNaN(_startAt) ? -1 : f.Time - _startAt;
            f.GreenElapsed = double.IsNaN(_greenAt) ? -1 : f.Time - _greenAt;
            Output = DashEffects.Render(Layout, _s, f);
            return Output;
        }
    }
}
