// Logique pure : AUCUNE dependance SimHub / WPF.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Avix.DashLeds.Core
{
    public struct Rgb
    {
        public byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public static readonly Rgb Black = new Rgb(0, 0, 0);
        public string ToHex() { return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); }
        public static bool TryParse(string s, out Rgb c)
        {
            c = Black;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim(); if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            c = new Rgb((byte)((v >> 16) & 255), (byte)((v >> 8) & 255), (byte)(v & 255));
            return true;
        }
        public static Rgb Parse(string s, Rgb dflt) { Rgb c; return TryParse(s, out c) ? c : dflt; }
        public Rgb Scale(double k)
        {
            if (double.IsNaN(k) || k < 0) k = 0; if (k > 1) k = 1;
            return new Rgb((byte)Math.Round(R * k), (byte)Math.Round(G * k), (byte)Math.Round(B * k));
        }
        public bool IsBlack { get { return R == 0 && G == 0 && B == 0; } }
    }

    public enum Side { Left = 0, Top = 1, Right = 2 }

    /// <summary>Un tronçon de LED. Ordre de CABLAGE = ordre de la liste. Reversed : le cablage va a l'envers du sens d'affichage
    /// (gauche : bas vers haut ; haut : gauche vers droite ; droite : haut vers bas).</summary>
    public sealed class LedSegment
    {
        public Side Side;
        public int Count;
        public bool Reversed;
        public LedSegment() { }
        public LedSegment(Side side, int count, bool reversed = false) { Side = side; Count = count; Reversed = reversed; }
    }

    public sealed class LedPreset
    {
        public string Name = "Personnalise";
        /// <summary>true = nombre de LED a confirmer par AVIX 3D / le client.</summary>
        public bool NeedsCheck;
        public List<LedSegment> Segments = new List<LedSegment>();

        public LedPreset() { }
        public LedPreset(string name, bool needsCheck, params LedSegment[] seg) { Name = name; NeedsCheck = needsCheck; Segments.AddRange(seg); }

        public LedPreset Clone()
        {
            var p = new LedPreset { Name = Name, NeedsCheck = NeedsCheck };
            if (Segments != null) foreach (var s in Segments) if (s != null) p.Segments.Add(new LedSegment(s.Side, s.Count, s.Reversed));
            return p;
        }
        public int Total { get { int n = 0; if (Segments != null) foreach (var s in Segments) if (s != null && s.Count > 0) n += s.Count; return Math.Min(n, LedLayout.MaxLeds); } }
        public string Label { get { return Name + " - " + Total + " LED" + (NeedsCheck ? " (a verifier)" : ""); } }
    }

    /// <summary>Correspondance entre l'ordre d'affichage (gauche, haut, droite) et l'index physique de chaque LED (0..N-1).</summary>
    public sealed class LedLayout
    {
        public const int MaxLeds = 64;
        public int Total;
        public int[] Left = new int[0], Top = new int[0], Right = new int[0];
        /// <summary>Parcours complet : gauche (bas -> haut), haut (gauche -> droite), droite (haut -> bas).</summary>
        public int[] Path = new int[0];

        public static LedLayout Build(LedPreset preset)
        {
            var l = new List<int>(); var t = new List<int>(); var r = new List<int>();
            int cursor = 0;
            if (preset != null && preset.Segments != null)
                foreach (var seg in preset.Segments)
                {
                    if (seg == null || seg.Count <= 0) continue;
                    int n = Math.Min(seg.Count, MaxLeds - cursor);
                    if (n <= 0) break;
                    var idx = new int[n];
                    for (int i = 0; i < n; i++) idx[i] = seg.Reversed ? cursor + n - 1 - i : cursor + i;
                    var target = seg.Side == Side.Left ? l : (seg.Side == Side.Top ? t : r);
                    target.AddRange(idx);
                    cursor += n;
                }
            var lay = new LedLayout { Total = cursor, Left = l.ToArray(), Top = t.ToArray(), Right = r.ToArray() };
            var path = new List<int>(); path.AddRange(l); path.AddRange(t); path.AddRange(r);
            lay.Path = path.ToArray();
            return lay;
        }
        public int[] Sides { get { var a = new int[Left.Length + Right.Length]; Left.CopyTo(a, 0); Right.CopyTo(a, Left.Length); return a; } }
    }

    public static class LedPresets
    {
        public static List<LedPreset> BuiltIn()
        {
            return new List<LedPreset>
            {
                new LedPreset("Bandeau 32 LED (8 + 16 + 8)", false, new LedSegment(Side.Left, 8), new LedSegment(Side.Top, 16), new LedSegment(Side.Right, 8)),
                new LedPreset("Sticks 5\" (4 + 6 + 4)", false, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 6), new LedSegment(Side.Right, 4)),
                new LedPreset("Sticks 2x6 haut (4 + 12 + 4)", false, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 12), new LedSegment(Side.Right, 4)),
                // Tailles a confirmer : valeurs de depart modifiables
                new LedPreset("Dash 4\" (4 + 6 + 4)", true, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 6), new LedSegment(Side.Right, 4)),
                new LedPreset("Dash 4.3\" (4 + 6 + 4)", true, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 6), new LedSegment(Side.Right, 4)),
                new LedPreset("Dash 6.8\" (4 + 12 + 4)", true, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 12), new LedSegment(Side.Right, 4)),
                new LedPreset("Dash 7.8\" (6 + 16 + 6)", true, new LedSegment(Side.Left, 6), new LedSegment(Side.Top, 16), new LedSegment(Side.Right, 6)),
                new LedPreset("Dash 10\" (8 + 24 + 8)", true, new LedSegment(Side.Left, 8), new LedSegment(Side.Top, 24), new LedSegment(Side.Right, 8)),
            };
        }
        public const string CustomName = "Personnalise";

        public static LedPreset DefaultCustom()
        {
            return new LedPreset(CustomName, false, new LedSegment(Side.Left, 4), new LedSegment(Side.Top, 8), new LedSegment(Side.Right, 4));
        }

        /// <summary>Le preset choisi : integre par son nom, sinon le personnalise (jamais null).</summary>
        public static LedPreset Resolve(string name, LedPreset custom)
        {
            foreach (var p in BuiltIn()) if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            return custom != null && custom.Total > 0 ? custom : DefaultCustom();
        }
    }
}
