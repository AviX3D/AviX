using System;
using System.Globalization;

namespace Avix.BrakeCoach.Core
{
    public struct Rgb
    {
        public byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public string ToHex() { return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); }

        /// <summary>Accepte "#RRGGBB" ou "RRGGBB". Sinon renvoie le defaut.</summary>
        public static Rgb Parse(string s, Rgb dflt)
        {
            Rgb r;
            return TryParse(s, out r) ? r : dflt;
        }
        public static bool TryParse(string s, out Rgb c)
        {
            c = new Rgb();
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            c = new Rgb((byte)((v >> 16) & 255), (byte)((v >> 8) & 255), (byte)(v & 255));
            return true;
        }
        public static Rgb Lerp(Rgb a, Rgb b, double t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return new Rgb((byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
        }
    }

    public static class LedMapper
    {
        public const int LedCount = 10;

        /// <summary>
        /// Couleur "#RRGGBB" des 10 LED.
        /// Approach : la barre se remplit de LED1 vers LED10 selon progress, degrade vert -> orange le long de la barre.
        /// BrakeNow : toute la barre rouge. Flash* : toute la barre de la couleur du resultat. Off : eteint.
        /// </summary>
        public static string[] Compute(Phase phase, double progress, CoachSettings s)
        {
            var off = Rgb.Parse(s.ColorOff, new Rgb(0, 0, 0));
            var res = new string[LedCount];
            Rgb all; bool useAll = true;
            switch (phase)
            {
                case Phase.BrakeNow: all = Rgb.Parse(s.ColorBrake, new Rgb(255, 0, 0)); break;
                case Phase.FlashEarly: all = Rgb.Parse(s.ColorEarly, new Rgb(0, 0, 255)); break;
                case Phase.FlashGood: all = Rgb.Parse(s.ColorGood, new Rgb(0, 255, 0)); break;
                case Phase.FlashLate: all = Rgb.Parse(s.ColorLate, new Rgb(255, 0, 0)); break;
                case Phase.Approach: all = off; useAll = false; break;
                default: all = off; break;
            }
            if (useAll)
            {
                string h = all.ToHex();
                for (int i = 0; i < LedCount; i++) res[i] = h;
                return res;
            }
            if (double.IsNaN(progress)) progress = 0;
            progress = Math.Max(0, Math.Min(1, progress));
            int lit = (int)Math.Ceiling(progress * LedCount - 1e-9);
            var c0 = Rgb.Parse(s.ColorApproachStart, new Rgb(0, 255, 0));
            var c1 = Rgb.Parse(s.ColorApproachEnd, new Rgb(255, 128, 0));
            for (int i = 0; i < LedCount; i++)
                res[i] = i < lit ? Rgb.Lerp(c0, c1, i / (double)(LedCount - 1)).ToHex() : off.ToHex();
            return res;
        }
    }
}
