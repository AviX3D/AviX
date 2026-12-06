// =====================================================================================================
//  AVIX LightBox - Studio (v1.3) : personnalisation complete, coeur pur (sans SimHub, sans WPF), teste sous Linux.
//   - Creations : dessin anime (1 a 120 images 16 x 8, vitesse, boucle) ou texte (valeurs du jeu {Propriete},
//     couleurs {#RRGGBB}, petite police 3x5 pour une seule matrice, defilement).
//   - Regles (scenes perso) : "quand <propriete SimHub> <operateur> <valeur>" / "bouton Perso 1..8" / "toujours"
//     -> afficher une creation, en plein ecran (place dans l'ordre de priorite) ou par-dessus la scene en cours.
//   - Apparence : chaque scene d'origine (pit limiter, zone rouge, spotter, chaque drapeau, ABS, TC) peut etre
//     remplacee par une creation ; creation en fond derriere le rapport ; creation hors course.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Avix.LightBox.Core
{
    public enum LbKind { Drawing = 0, Text = 1 }
    public enum LbTrigger { Property = 0, Button = 1, Always = 2 }
    public enum LbOp { Greater = 0, GreaterOrEqual = 1, Less = 2, LessOrEqual = 3, Equal = 4, NotEqual = 5, Contains = 6, IsTrue = 7, IsFalse = 8 }

    /// <summary>Une creation : dessin anime ou texte.</summary>
    public class LbCreation
    {
        public string Id = "";
        public string Name = "Ma création";
        public LbKind Kind = LbKind.Drawing;
        // dessin
        public List<string> Frames;             // images 16 x 8 : 128 couleurs "RRGGBB" ("000000" = eteinte = transparente) ; null rempli par Sanitize
        public double Fps = 6;                  // images par seconde
        public bool Loop = true;                // false = s'arrete sur la derniere image
        // texte
        public string Text = "P{Position}";
        public string TextColor = "#C1C107";
        public double TextSpeed = 0;            // colonnes par seconde (0 = fixe, centre)
        public bool SmallFont = false;          // police 3x5 (2 caracteres sur une matrice 8x8)
        public int TextY = -1;                  // ligne du haut du texte (-1 = auto)

        public const int MaxFrames = 120;

        public void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(Id)) Id = LbIds.New();
            Id = Id.Trim();
            if (string.IsNullOrWhiteSpace(Name)) Name = "Ma création";
            if (Name.Length > 40) Name = Name.Substring(0, 40);
            if (!Enum.IsDefined(typeof(LbKind), Kind)) Kind = LbKind.Drawing;
            var ok = new List<string>();
            if (Frames != null) foreach (var fr in Frames) { if (ok.Count >= MaxFrames) break; ok.Add(LightBoxSettings.CleanImage(fr)); }
            if (ok.Count == 0) ok.Add(LightBoxSettings.CleanImage(null));
            Frames = ok;
            Fps = double.IsNaN(Fps) ? 6 : Math.Max(0.5, Math.Min(30, Fps));
            if (Text == null) Text = "";
            if (Text.Length > 200) Text = Text.Substring(0, 200);
            if (Rgb.Parse(TextColor, new Rgb(1, 2, 3)).Equals(new Rgb(1, 2, 3))) TextColor = "#C1C107";
            TextSpeed = double.IsNaN(TextSpeed) ? 0 : Math.Max(0, Math.Min(30, TextSpeed));
            if (TextY < -1 || TextY > 7) TextY = -1;
        }

        public Rgb Pixel(int frame, int x, int y)
        {
            if (Frames == null || frame < 0 || frame >= Frames.Count || x < 0 || x >= 16 || y < 0 || y >= 8) return Rgb.Off;
            string f = Frames[frame];
            if (f == null || f.Length < LightBoxSettings.ImagePixels * 6) return Rgb.Off;
            return Rgb.Parse(f.Substring((y * 16 + x) * 6, 6), Rgb.Off);
        }

        public void SetPixel(int frame, int x, int y, Rgb c)
        {
            if (Frames == null || frame < 0 || frame >= Frames.Count || x < 0 || x >= 16 || y < 0 || y >= 8) return;
            string f = LightBoxSettings.CleanImage(Frames[frame]);
            int i = (y * 16 + x) * 6;
            Frames[frame] = f.Substring(0, i) + c.Hex.Substring(1) + f.Substring(i + 6);
        }

        public LbCreation Clone()
        {
            var c = (LbCreation)MemberwiseClone();
            c.Frames = Frames == null ? null : new List<string>(Frames);
            return c;
        }
    }

    /// <summary>Une scene perso : quand la condition est vraie, la creation s'affiche.</summary>
    public class LbRule
    {
        public string Id = "";
        public string Name = "Ma scène";
        public bool Enabled = true;
        public LbTrigger Trigger = LbTrigger.Property;
        public string Property = "DataCorePlugin.GameData.Fuel";
        public LbOp Op = LbOp.Less;
        public string Value = "5";
        public int Button = 1;                  // 1..8 : action AviX.LightBox.Perso<n>
        public double Duration = 3;             // secondes affichees apres l'appui (0 = interrupteur : un appui allume, un appui eteint)
        public string CreationId = "";
        public bool Overlay = false;            // par-dessus la scene en cours (les LED eteintes de la creation laissent voir dessous)
        public bool AlsoIdle = true;            // aussi hors course

        public static string Key(string id) { return "Rule:" + id; }

        public void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(Id)) Id = LbIds.New();
            Id = Id.Trim();
            if (string.IsNullOrWhiteSpace(Name)) Name = "Ma scène";
            if (Name.Length > 40) Name = Name.Substring(0, 40);
            if (!Enum.IsDefined(typeof(LbTrigger), Trigger)) Trigger = LbTrigger.Property;
            if (!Enum.IsDefined(typeof(LbOp), Op)) Op = LbOp.Greater;
            Property = (Property ?? "").Trim();
            if (Value == null) Value = "";
            Button = Math.Max(1, Math.Min(LbIds.Buttons, Button));
            Duration = double.IsNaN(Duration) ? 3 : Math.Max(0, Math.Min(600, Duration));
            if (CreationId == null) CreationId = "";
        }
    }

    public static class LbIds
    {
        public const int Buttons = 8;
        public static string New() { return Guid.NewGuid().ToString("N").Substring(0, 8); }
    }

    /// <summary>Scenes d'origine dont l'apparence peut etre remplacee par une creation.</summary>
    public static class LbSkins
    {
        public static readonly string[] Keys = { "PitLimiter", "Redline", "SpotterLeft", "SpotterRight", "SpotterBoth",
            "Flag:Jaune", "Flag:Bleu", "Flag:Blanc", "Flag:Noir", "Flag:Vert", "Flag:Damier", "Flag:Orange", "Abs", "Tc" };

        public static string Label(string key)
        {
            switch (key)
            {
                case "PitLimiter": return "Pit limiter";
                case "Redline": return "Zone rouge";
                case "SpotterLeft": return "Voiture à gauche";
                case "SpotterRight": return "Voiture à droite";
                case "SpotterBoth": return "Voitures des deux côtés";
                case "Abs": return "ABS en action";
                case "Tc": return "Antipatinage en action";
            }
            if (key != null && key.StartsWith("Flag:")) return "Drapeau " + key.Substring(5).ToLowerInvariant();
            return key;
        }
    }

    /// <summary>Raccourcis utilisables dans les textes et les regles : {Position} au lieu de {DataCorePlugin.GameData.Position}.</summary>
    public static class LbProps
    {
        public static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Position", "DataCorePlugin.GameData.Position" },
            { "Tour", "DataCorePlugin.GameData.CurrentLap" },
            { "Tours", "DataCorePlugin.GameData.TotalLaps" },
            { "ToursRestants", "DataCorePlugin.GameData.RemainingLaps" },
            { "Vitesse", "DataCorePlugin.GameData.SpeedKmh" },
            { "Rapport", "DataCorePlugin.GameData.Gear" },
            { "Regime", "DataCorePlugin.GameData.Rpms" },
            { "Essence", "DataCorePlugin.GameData.Fuel" },
            { "Voitures", "DataCorePlugin.GameData.OpponentsCount" },
        };

        /// <summary>Nom complet de la propriete SimHub (raccourci traduit).</summary>
        public static string Resolve(string name)
        {
            string n = (name ?? "").Trim();
            string full;
            return Aliases.TryGetValue(n, out full) ? full : n;
        }

        /// <summary>Proprietes SimHub dont les regles et textes ont besoin (lues a chaque mise a jour du jeu).</summary>
        public static List<string> Needed(LightBoxSettings s)
        {
            var set = new List<string>();
            Action<string> add = n => { n = Resolve(n); if (n != "" && n.IndexOf('.') > 0 && !set.Contains(n)) set.Add(n); };
            if (s.Rules != null) foreach (var r in s.Rules) if (r.Enabled && r.Trigger == LbTrigger.Property) add(r.Property);
            if (s.Creations != null)
                foreach (var c in s.Creations)
                    if (c.Kind == LbKind.Text)
                        foreach (var tok in Tokens(c.Text)) { string name = tok; int k = name.IndexOf(':'); if (k >= 0) name = name.Substring(0, k); add(name); }
            return set;
        }

        /// <summary>Contenu des {...} d'un texte.</summary>
        public static IEnumerable<string> Tokens(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            int i = 0;
            while (i < text.Length)
            {
                int a = text.IndexOf('{', i); if (a < 0) yield break;
                int b = text.IndexOf('}', a + 1); if (b < 0) yield break;
                yield return text.Substring(a + 1, b - a - 1);
                i = b + 1;
            }
        }

        public static object Get(LightBoxInput d, string name)
        {
            if (d == null || d.Props == null) return null;
            object v;
            return d.Props.TryGetValue(Resolve(name), out v) ? v : null;
        }

        /// <summary>Valeur affichable : entier si rond, 1 decimale sinon ; format perso "0.00" ; temps en m:ss.f.</summary>
        public static string Format(object v, string fmt)
        {
            if (v == null) return "--";
            if (v is bool) return (bool)v ? "1" : "0";
            if (v is TimeSpan)
            {
                var t = (TimeSpan)v;
                if (t.TotalMilliseconds <= 0) return "-:--.-";
                return ((int)t.TotalMinutes).ToString(CultureInfo.InvariantCulture) + ":" + t.Seconds.ToString("00", CultureInfo.InvariantCulture) + "." + (t.Milliseconds / 100).ToString(CultureInfo.InvariantCulture);
            }
            double x;
            if (TryNum(v, out x))
            {
                if (!string.IsNullOrEmpty(fmt)) { try { return x.ToString(fmt, CultureInfo.InvariantCulture); } catch (FormatException) { } }
                if (Math.Abs(x - Math.Round(x)) < 1e-9) return Math.Round(x).ToString("0", CultureInfo.InvariantCulture);
                return x.ToString("0.0", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        }

        public static bool TryNum(object v, out double x)
        {
            x = 0;
            if (v == null) return false;
            if (v is bool) { x = (bool)v ? 1 : 0; return true; }
            if (v is TimeSpan) { x = ((TimeSpan)v).TotalSeconds; return true; }
            if (v is string) return double.TryParse(((string)v).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x);
            try { x = Convert.ToDouble(v, CultureInfo.InvariantCulture); return !double.IsNaN(x); } catch (Exception) { return false; }
        }

        public static bool Test(object v, LbOp op, string value)
        {
            double a, b;
            bool na = TryNum(v, out a), nb = TryNum(value, out b);
            string sa = v == null ? "" : (v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""), sb = (value ?? "").Trim();
            switch (op)
            {
                case LbOp.IsTrue: return na ? a != 0 : (sa != "" && !sa.Equals("false", StringComparison.OrdinalIgnoreCase));
                case LbOp.IsFalse: return !(na ? a != 0 : (sa != "" && !sa.Equals("false", StringComparison.OrdinalIgnoreCase)));
                case LbOp.Contains: return sb != "" && sa.IndexOf(sb, StringComparison.OrdinalIgnoreCase) >= 0;
                case LbOp.Equal: return na && nb ? Math.Abs(a - b) < 1e-9 : string.Equals(sa.Trim(), sb, StringComparison.OrdinalIgnoreCase);
                case LbOp.NotEqual: return na && nb ? Math.Abs(a - b) >= 1e-9 : !string.Equals(sa.Trim(), sb, StringComparison.OrdinalIgnoreCase);
            }
            if (!na || !nb) return false;
            switch (op)
            {
                case LbOp.Greater: return a > b;
                case LbOp.GreaterOrEqual: return a >= b;
                case LbOp.Less: return a < b;
                case LbOp.LessOrEqual: return a <= b;
            }
            return false;
        }
    }

    public partial class LightBoxSettings
    {
        public LbCreation FindCreation(string id)
        {
            if (string.IsNullOrEmpty(id) || Creations == null) return null;
            foreach (var c in Creations) if (c.Id == id) return c;
            return null;
        }

        public LbRule FindRule(string id)
        {
            if (string.IsNullOrEmpty(id) || Rules == null) return null;
            foreach (var r in Rules) if (r.Id == id) return r;
            return null;
        }

        void SanitizeStudio()
        {
            var cs = new List<LbCreation>(); var ids = new HashSet<string>();
            if (Creations != null) foreach (var c in Creations) { if (c == null) continue; c.Sanitize(); while (!ids.Add(c.Id)) c.Id = LbIds.New(); cs.Add(c); if (cs.Count >= 100) break; }
            Creations = cs;
            var rs = new List<LbRule>(); var rids = new HashSet<string>();
            if (Rules != null) foreach (var r in Rules) { if (r == null) continue; r.Sanitize(); while (!rids.Add(r.Id)) r.Id = LbIds.New(); if (FindCreation(r.CreationId) == null) r.CreationId = ""; rs.Add(r); if (rs.Count >= 50) break; }
            Rules = rs;
            if (FindCreation(IdleCreationId) == null) IdleCreationId = "";
            if (FindCreation(BackgroundCreationId) == null) BackgroundCreationId = "";
            var sk = new Dictionary<string, string>();
            if (Skins != null) foreach (var kv in Skins) if (kv.Key != null && Array.IndexOf(LbSkins.Keys, kv.Key) >= 0 && FindCreation(kv.Value) != null) sk[kv.Key] = kv.Value;
            Skins = sk;
        }
    }

    public static partial class LightBoxRenderer
    {
        // police 3x5 (une matrice 8x8 : 2 caracteres cote a cote)
        static readonly Dictionary<char, string> Small = new Dictionary<char, string>
        {
            { '0', "####.##.##.####" }, { '1', ".#.##..#..#.###" }, { '2', "##...#.#.#..###" }, { '3', "##...#.#...###." },
            { '4', "#.##.####..#..#" }, { '5', "####..##...###." }, { '6', ".###..####.####" }, { '7', "###..#.#..#..#." },
            { '8', "####.#####.####" }, { '9', "####.####..###." },
            { 'A', ".#.#.####.##.#" + "#" }, { 'B', "##.#.###.#.###." }, { 'C', ".###..#..#...##" }, { 'D', "##.#.##.##.###." },
            { 'E', "####..##.#..###" }, { 'F', "####..##.#..#.." }, { 'G', ".###..#.##.#.##" }, { 'H', "#.##.####.##.##" },
            { 'I', "###.#..#..#.###" }, { 'J', "..#..#..##.#.#." }, { 'K', "#.##.###.#.##.#" }, { 'L', "#..#..#..#..###" },
            { 'M', "#.#######.##.##" }, { 'N', "##.#.##.##.##.#" }, { 'O', ".#.#.##.##.#.#." }, { 'P', "##.#.###.#..#.." },
            { 'Q', ".#.#.##.###..##" }, { 'R', "##.#.###.#.##.#" }, { 'S', ".###...#...###." }, { 'T', "###.#..#..#..#." },
            { 'U', "#.##.##.##.####" }, { 'V', "#.##.##.##.#.#." }, { 'W', "#.##.#######.##" }, { 'X', "#.##.#.#.#.##.#" },
            { 'Y', "#.##.#.#..#..#." }, { 'Z', "###..#.#.#..###" },
            { ' ', "..............." }, { '-', "......###......" }, { '.', ".............#." }, { ':', "....#.....#...." },
            { '/', "..#..#.#.#..#.." }, { '+', "....#.###.#...." }, { '!', ".#..#..#.....#." }, { '?', "##...#.#.....#." },
            { '%', "#.#..#.#.#..#.#" }, { '#', "#.####.####.#.#" }, { '\'', ".#..#.........." }, { '=', "...###...###..." },
            { '<', "..#.#.#...#...#" }, { '>', "#...#...#.#.#.." }, { '(', ".#.#..#..#...#." }, { ')', ".#...#..#..#.#." },
            { '*', "...#.#.#.#.#..." }, { ',', "..........#.#.." }, { '_', "............###" },
        };

        struct Glyph { public char C; public Rgb Color; }

        /// <summary>Texte d'une creation : {Propriete} / {Propriete:0.0} remplaces par la valeur, {#RRGGBB} change la couleur.</summary>
        public static string ExpandText(string text, LightBoxInput d)
        {
            var sb = new StringBuilder();
            foreach (var g in Layout(text, d, Rgb.Off, false)) sb.Append(g.C);
            return sb.ToString();
        }

        static List<Glyph> Layout(string text, LightBoxInput d, Rgb color, bool small)
        {
            var list = new List<Glyph>();
            string t = text ?? "";
            int i = 0;
            Action<string, Rgb> put = (str, c) =>
            {
                string clean = small ? CleanSmall(str) : CleanText(str);
                foreach (char ch in clean) list.Add(new Glyph { C = ch, Color = c });
            };
            while (i < t.Length)
            {
                int a = t.IndexOf('{', i);
                int b = a >= 0 ? t.IndexOf('}', a + 1) : -1;
                if (a < 0 || b < 0) { put(t.Substring(i), color); break; }
                if (a > i) put(t.Substring(i, a - i), color);
                string tok = t.Substring(a + 1, b - a - 1).Trim();
                if (tok.StartsWith("#") && tok.Length == 7) color = Rgb.Parse(tok, color);
                else if (tok.Equals("Heure", StringComparison.OrdinalIgnoreCase))
                    put(d == null || d.Clock == DateTime.MinValue ? "--:--" : d.Clock.ToString("HH:mm", CultureInfo.InvariantCulture), color);
                else
                {
                    string name = tok, fmt = null; int k = tok.IndexOf(':');
                    if (k >= 0) { name = tok.Substring(0, k); fmt = tok.Substring(k + 1); }
                    put(LbProps.Format(LbProps.Get(d, name), fmt), color);
                }
                i = b + 1;
            }
            return list;
        }

        public static string CleanSmall(string t)
        {
            var norm = (t ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char ch in norm)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                char u = char.ToUpperInvariant(ch);
                sb.Append(Small.ContainsKey(u) ? u : ' ');
            }
            return sb.ToString();
        }

        /// <summary>Dessine une creation dans l'image (LED eteintes de la creation = transparentes). start = instant de depart de l'animation.</summary>
        public static void DrawCreation(LightBoxFrame f, LbCreation c, LightBoxInput d, LightBoxSettings s, double start, double dim)
        {
            if (c == null) return;
            double t = Math.Max(0, (d == null ? 0 : d.Time) - start);
            if (c.Kind == LbKind.Text) { DrawText(f, c, d, t, dim); return; }
            int n = c.Frames == null ? 0 : c.Frames.Count;
            if (n == 0) return;
            int k = (int)Math.Floor(t * c.Fps);
            k = c.Loop ? ((k % n) + n) % n : Math.Min(n - 1, Math.Max(0, k));
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    var p = c.Pixel(k, x, y);
                    if (!p.IsOff) f[x, y] = p.Scale(dim);
                }
        }

        static void DrawText(LightBoxFrame f, LbCreation c, LightBoxInput d, double t, double dim)
        {
            var glyphs = Layout(c.Text, d, Rgb.Parse(c.TextColor, new Rgb(193, 193, 7)), c.SmallFont);
            while (glyphs.Count > 0 && glyphs[glyphs.Count - 1].C == ' ') glyphs.RemoveAt(glyphs.Count - 1);
            if (glyphs.Count == 0) return;
            int cw = c.SmallFont ? 4 : 6, gh = c.SmallFont ? 5 : 7;
            int y0 = c.TextY >= 0 ? c.TextY : (c.SmallFont ? (f.Height - gh) / 2 : 0);
            int textW = glyphs.Count * cw - 1;
            if (c.TextSpeed <= 0)
            {
                int x0 = Math.Max(0, (f.Width - textW) / 2);
                for (int x = 0; x < f.Width; x++) TextColumn(f, glyphs, x - x0, x, y0, c.SmallFont, dim);
                return;
            }
            int total = glyphs.Count * cw + (c.SmallFont ? 6 : 12);   // espace avant la reprise
            int off = (int)Math.Floor(t * c.TextSpeed) % total;
            for (int x = 0; x < f.Width; x++) TextColumn(f, glyphs, (x + off) % total, x, y0, c.SmallFont, dim);
        }

        static void TextColumn(LightBoxFrame f, List<Glyph> glyphs, int col, int x, int y0, bool small, double dim)
        {
            if (col < 0) return;
            int cw = small ? 4 : 6;
            int i = col / cw, cx = col % cw;
            if (i >= glyphs.Count || cx >= cw - 1) return;
            var g = glyphs[i];
            var c = g.Color.Scale(dim);
            if (small)
            {
                string bits;
                if (!Small.TryGetValue(g.C, out bits)) return;
                for (int y = 0; y < 5; y++) if (bits[y * 3 + cx] == '#') f[x, y0 + y] = c;
            }
            else
            {
                byte[] bits;
                if (!Font.TryGetValue(g.C, out bits)) return;
                for (int y = 0; y < 7; y++) if ((bits[y] & (0x10 >> cx)) != 0) f[x, y0 + y] = c;
            }
        }

        /// <summary>La regle est-elle active maintenant ? start = instant de depart de son animation.</summary>
        public static bool RuleActive(LbRule r, LightBoxInput d, out double start)
        {
            start = 0;
            if (r == null || !r.Enabled || d == null) return false;
            switch (r.Trigger)
            {
                case LbTrigger.Always: return true;
                case LbTrigger.Button:
                    if (d.Slots == null || r.Button >= d.Slots.Length || !d.Slots[r.Button]) return false;
                    if (d.SlotSince != null && r.Button < d.SlotSince.Length) start = d.SlotSince[r.Button];
                    return true;
                default:
                    if (string.IsNullOrEmpty(r.Property)) return false;
                    return LbProps.Test(LbProps.Get(d, r.Property), r.Op, r.Value);
            }
        }

        static bool DrawRuleByKey(LightBoxFrame f, LightBoxInput d, LightBoxSettings s, string key, bool idle)
        {
            if (key == null || !key.StartsWith("Rule:")) return false;
            var r = s.FindRule(key.Substring(5));
            if (r == null || r.Overlay || (idle && !r.AlsoIdle)) return false;
            var c = s.FindCreation(r.CreationId);
            double start;
            if (c == null || !RuleActive(r, d, out start)) return false;
            f.Scene = LightBoxScene.Custom; f.Custom = r.Name;
            DrawCreation(f, c, d, s, start, 1);
            return true;
        }

        /// <summary>Hors course : premiere scene perso active (dans l'ordre de priorite).</summary>
        static bool DrawActiveRule(LightBoxFrame f, LightBoxInput d, LightBoxSettings s, bool idle)
        {
            if (s.Priority == null) return false;
            foreach (var k in s.Priority) if (DrawRuleByKey(f, d, s, k, idle)) return true;
            return false;
        }

        /// <summary>Regles "par-dessus" : dessinees sur l'image finale (la plus prioritaire au-dessus).</summary>
        static void DrawOverlays(LightBoxFrame f, LightBoxInput d, LightBoxSettings s)
        {
            if (s.Priority == null || s.Rules == null || s.Rules.Count == 0) return;
            for (int i = s.Priority.Count - 1; i >= 0; i--)
            {
                string k = s.Priority[i];
                if (!k.StartsWith("Rule:")) continue;
                var r = s.FindRule(k.Substring(5));
                if (r == null || !r.Overlay || (!d.GameRunning && !r.AlsoIdle)) continue;
                var c = s.FindCreation(r.CreationId);
                double start;
                if (c == null || !RuleActive(r, d, out start)) continue;
                DrawCreation(f, c, d, s, start, 1);
                f.Custom = f.Custom == "" ? r.Name : f.Custom + " + " + r.Name;
            }
        }

        /// <summary>Apparence perso d'une scene d'origine : la creation remplace le dessin AviX.</summary>
        static bool DrawSkin(LightBoxFrame f, string key, LightBoxInput d, LightBoxSettings s)
        {
            string id;
            if (s.Skins == null || !s.Skins.TryGetValue(key, out id)) return false;
            var c = s.FindCreation(id);
            if (c == null) return false;
            f.Custom = c.Name;
            DrawCreation(f, c, d, s, 0, 1);
            return true;
        }

        /// <summary>Comme DrawSkin, mais efface d'abord le fond (ABS / TC remplacent tout l'ecran du rapport).</summary>
        static bool SkinFull(LightBoxFrame f, string key, LightBoxInput d, LightBoxSettings s)
        {
            string id;
            if (s.Skins == null || !s.Skins.TryGetValue(key, out id) || s.FindCreation(id) == null) return false;
            f.Fill(Rgb.Off);
            return DrawSkin(f, key, d, s);
        }

        static void DrawBackground(LightBoxFrame f, LightBoxInput d, LightBoxSettings s)
        {
            var c = s.FindCreation(s.BackgroundCreationId);
            if (c == null) return;
            f.Custom = c.Name;
            DrawCreation(f, c, d, s, 0, s.BackgroundDim / 100.0);
        }

        /// <summary>Apercu d'une creation seule (editeur du studio, bouton "Voir sur la LightBox").</summary>
        public static LightBoxFrame RenderCreation(LbCreation c, LightBoxInput d, LightBoxSettings s, double start)
        {
            var f = new LightBoxFrame(s.Width, LightBoxSettings.Height) { Scene = LightBoxScene.Custom, Custom = c == null ? "" : c.Name };
            DrawCreation(f, c, d ?? new LightBoxInput(), s, start, 1);
            return f;
        }
    }

    /// <summary>Outils d'image du studio : reduction d'une image (import PNG / JPG / GIF) en 16 x 8, decalage, miroir.</summary>
    public static class LbImage
    {
        /// <summary>Reduit une image ARGB (largeur w, hauteur h, octets B G R A par pixel) en w2 x h2 par moyenne de zones ;
        /// "cover" = remplit tout (coupe les bords), sinon l'image entiere tient dedans (bandes noires). Pixels sombres = eteints.</summary>
        public static Rgb[] Downscale(byte[] bgra, int w, int h, int w2, int h2, bool cover, int blackLevel)
        {
            var o = new Rgb[w2 * h2];
            if (bgra == null || w <= 0 || h <= 0 || bgra.Length < w * h * 4) return o;
            double sx = (double)w / w2, sy = (double)h / h2;
            double scale = cover ? Math.Min(sx, sy) : Math.Max(sx, sy);
            double ox = (w - w2 * scale) / 2.0, oy = (h - h2 * scale) / 2.0;
            for (int y = 0; y < h2; y++)
                for (int x = 0; x < w2; x++)
                {
                    double x0 = ox + x * scale, x1 = x0 + scale, y0 = oy + y * scale, y1 = y0 + scale;
                    double r = 0, g = 0, b = 0, n = 0;
                    for (int yy = (int)Math.Floor(y0); yy < (int)Math.Ceiling(y1); yy++)
                    {
                        if (yy < 0 || yy >= h) continue;
                        for (int xx = (int)Math.Floor(x0); xx < (int)Math.Ceiling(x1); xx++)
                        {
                            if (xx < 0 || xx >= w) continue;
                            int i = (yy * w + xx) * 4;
                            double a = bgra[i + 3] / 255.0;            // transparent = noir (eteint)
                            b += bgra[i] * a; g += bgra[i + 1] * a; r += bgra[i + 2] * a; n++;
                        }
                    }
                    if (n == 0) continue;
                    var c = new Rgb((byte)Math.Round(r / n), (byte)Math.Round(g / n), (byte)Math.Round(b / n));
                    if (Math.Max(c.R, Math.Max(c.G, c.B)) <= blackLevel) c = Rgb.Off;
                    o[y * w2 + x] = c;
                }
            return o;
        }

        public static string ToFrame(Rgb[] px, int w)
        {
            var sb = new StringBuilder(LightBoxSettings.ImagePixels * 6);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 16; x++)
                {
                    var c = x < w && y * w + x < px.Length ? px[y * w + x] : Rgb.Off;
                    sb.Append(c.Hex.Substring(1));
                }
            return sb.ToString();
        }

        /// <summary>Decale une image (dx, dy) dans la zone visible w x 8, en boucle.</summary>
        public static string Shift(string frame, int dx, int dy, int w)
        {
            var c = new LbCreation { Frames = new List<string> { LightBoxSettings.CleanImage(frame) } };
            var o = new LbCreation { Frames = new List<string> { LightBoxSettings.CleanImage(null) } };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < w; x++)
                    o.SetPixel(0, (((x + dx) % w) + w) % w, (((y + dy) % 8) + 8) % 8, c.Pixel(0, x, y));
            for (int y = 0; y < 8; y++) for (int x = w; x < 16; x++) o.SetPixel(0, x, y, c.Pixel(0, x, y));
            return o.Frames[0];
        }

        public static string Mirror(string frame, bool horizontal, int w)
        {
            var c = new LbCreation { Frames = new List<string> { LightBoxSettings.CleanImage(frame) } };
            var o = new LbCreation { Frames = new List<string> { LightBoxSettings.CleanImage(frame) } };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < w; x++)
                    o.SetPixel(0, x, y, horizontal ? c.Pixel(0, w - 1 - x, y) : c.Pixel(0, x, 7 - y));
            return o.Frames[0];
        }

        /// <summary>Remplissage (pot de peinture) a partir de (x, y) dans la zone w x 8.</summary>
        public static string Fill(string frame, int x0, int y0, Rgb color, int w)
        {
            var c = new LbCreation { Frames = new List<string> { LightBoxSettings.CleanImage(frame) } };
            if (x0 < 0 || x0 >= w || y0 < 0 || y0 >= 8) return c.Frames[0];
            var target = c.Pixel(0, x0, y0);
            if (target.Equals(color)) return c.Frames[0];
            var stack = new Stack<int>(); stack.Push(y0 * 16 + x0);
            while (stack.Count > 0)
            {
                int p = stack.Pop(), x = p % 16, y = p / 16;
                if (x < 0 || x >= w || y < 0 || y >= 8 || !c.Pixel(0, x, y).Equals(target)) continue;
                c.SetPixel(0, x, y, color);
                if (x > 0) stack.Push(p - 1); if (x < w - 1) stack.Push(p + 1);
                if (y > 0) stack.Push(p - 16); if (y < 7) stack.Push(p + 16);
            }
            return c.Frames[0];
        }
    }
}
