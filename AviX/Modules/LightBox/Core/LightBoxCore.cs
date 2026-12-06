// =====================================================================================================
//  AVIX LightBox : coeur pur (sans SimHub, sans WPF), teste sous Linux.
//  Matrice logique 16 x 8 (deux matrices WS2812B 8x8 cote a cote) -> image RGB -> ordre des LED du cablage.
//  Scenes par priorite : spotter > pit limiter > drapeau > zone rouge > rapport + shift lights.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Avix.LightBox.Core
{
    public enum LightBoxMode { SimHubDevice = 0, AviXFirmware = 1 }
    public enum LightBoxIdleMode { Text = 0, Image = 1, Creation = 2 }

    public struct Rgb
    {
        public byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public static readonly Rgb Off = new Rgb(0, 0, 0);
        public bool IsOff { get { return R == 0 && G == 0 && B == 0; } }
        public static Rgb Parse(string hex, Rgb fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string h = hex.Trim().TrimStart('#');
            int v;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return fallback;
            return new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }
        public string Hex { get { return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); } }
        public Rgb Scale(double f)
        {
            if (f <= 0) return Off; if (f >= 1) return this;
            return new Rgb((byte)Math.Round(R * f), (byte)Math.Round(G * f), (byte)Math.Round(B * f));
        }
    }

    /// <summary>Reglages de la LightBox (fichier PluginsData\Common\AviX.LightBox_Settings.json).</summary>
    public partial class LightBoxSettings
    {
        public int Version = 1;
        public bool Enabled = true;
        public LightBoxMode Mode = LightBoxMode.SimHubDevice;   // les LightBox deja vendues tournent avec le firmware SimHub
        public string Port = "";
        public double Brightness = 40;          // %

        // cablage des matrices (mode firmware AviX)
        public int Panels = 2;                  // 1 ou 2 matrices 8x8 cote a cote (16 x 8)
        public bool Serpentine = false;          // lignes en zigzag dans chaque matrice
        public int Rotation = 0;                // 0, 90, 180, 270 (degres) appliquee a chaque matrice
        public bool SwapPanels = false;          // la matrice de droite est cablee en premier
        public bool MirrorX = false;

        // scenes
        public double MaxMilliamps = 500;       // limite de courant estimee (USB = 500 mA) : l'image est assombrie au-dela (chauffe, coupures)
        public bool ShowAbs = true, ShowTc = true;   // lettre A (ABS) / T (antipatinage) a la place du rapport quand ils agissent
        public string AbsColor = "#FF8C00", TcColor = "#00C8FF";
        public bool YellowMySectorOnly = true;  // drapeau jaune seulement quand je suis dans le secteur concerne (si le jeu le donne)
        public bool ShowIdle = true;            // hors course : "AVIX 3D" qui defile (montre que la LightBox est vivante)
        public string IdleColor = "#C1C107";
        // ---- personnalisation (v1.2)
        public LightBoxIdleMode IdleMode = LightBoxIdleMode.Text;
        public string IdleText = "AVIX 3D";     // texte qui defile hors course (lettres, chiffres, ! . : / + - ? ')
        public double IdleSpeed = 8;            // colonnes par seconde (0 = fixe, centre)
        public string IdleImage = "";           // dessin perso 16 x 8 : 128 couleurs "RRGGBB" a la suite ("000000" = eteinte)
        public bool IdleImageBlink = false;     // le dessin clignote doucement
        public List<string> Priority;           // ordre des scenes prioritaires (le rapport passe toujours en dernier) ; null = defaut (rempli par Sanitize : pas de liste doublee par Newtonsoft)
        public static readonly string[] DefaultPriority = { "Spotter", "PitLimiter", "Flag", "Redline" };
        // ---- studio (v1.3) : creations (dessins animes, images importees, textes avec valeurs du jeu), regles, apparence des scenes
        public List<LbCreation> Creations;      // null = aucune (rempli par Sanitize : pas de liste doublee par Newtonsoft)
        public List<LbRule> Rules;              // scenes perso : "quand <condition> afficher <creation>"
        public string IdleCreationId = "";      // hors course : une creation (IdleMode = Creation)
        public string BackgroundCreationId = ""; // en course : creation en fond, derriere le rapport et les shift lights
        public double BackgroundDim = 35;       // % de luminosite du fond
        public Dictionary<string, string> Skins; // scene d'origine -> creation qui la remplace (cles : LbSkins.Keys)
        public bool ShowGear = true, ShowShift = true, ShowFlags = true, ShowSpotter = true, ShowPitLimiter = true, ShowRedline = true;
        public double ShiftStartPct = 80;       // les shift lights commencent a s'allumer
        public double ShiftPct = 95;            // moment ideal pour passer (tout en bleu)
        public double RedlinePct = 98.5;        // zone rouge : clignotement rouge plein ecran
        public string GearColor = "#FFFFFF";
        public string ShiftLowColor = "#00DC3C", ShiftMidColor = "#C1C107", ShiftHighColor = "#FF2020", ShiftNowColor = "#2060FF";
        public string SpotterColor = "#FF8C00";
        public string PitColor = "#2060FF";
        public string YellowColor = "#FFD000", BlueColor = "#1040FF", WhiteColor = "#FFFFFF", GreenColor = "#00DC3C", BlackColor = "#FFFFFF", OrangeColor = "#FF6000";

        public int Width { get { return Panels <= 1 ? 8 : 16; } }
        public const int Height = 8;
        public int LedCount { get { return Width * Height; } }

        public void Sanitize()
        {
            if (Version < 1) Version = 1;
            Brightness = Clamp(Brightness, 1, 100);
            MaxMilliamps = Clamp(MaxMilliamps, 100, 10000);
            Panels = Panels <= 1 ? 1 : 2;
            Rotation = ((Rotation % 360) + 360) % 360 / 90 * 90;
            ShiftStartPct = Clamp(ShiftStartPct, 30, 99);
            ShiftPct = Clamp(ShiftPct, ShiftStartPct + 0.5, 100);
            RedlinePct = Clamp(RedlinePct, ShiftPct, 101);
            if (Port == null) Port = "";
            if (!Enum.IsDefined(typeof(LightBoxMode), Mode)) Mode = LightBoxMode.SimHubDevice;
            if (!Enum.IsDefined(typeof(LightBoxIdleMode), IdleMode)) IdleMode = LightBoxIdleMode.Text;
            BackgroundDim = Clamp(BackgroundDim, 5, 100);
            if (IdleText == null) IdleText = "AVIX 3D";
            if (IdleText.Length > 60) IdleText = IdleText.Substring(0, 60);
            IdleSpeed = Clamp(IdleSpeed, 0, 30);
            IdleImage = CleanImage(IdleImage);
            SanitizeStudio();
            // ordre des scenes : chaque scene connue une seule fois (JSON abime, ancienne version, doublon apres fusion de listes) ;
            // scenes perso = "Rule:<id>" (une nouvelle regle arrive en tete)
            var known = new List<string>(DefaultPriority);
            foreach (var r in Rules) known.Add(LbRule.Key(r.Id));
            var ok = new List<string>();
            if (Priority != null) foreach (var p in Priority) if (p != null && known.Contains(p) && !ok.Contains(p)) ok.Add(p);
            int front = 0;
            foreach (var r in Rules) { string k = LbRule.Key(r.Id); if (!ok.Contains(k)) ok.Insert(front++, k); }
            foreach (var p in DefaultPriority) if (!ok.Contains(p)) ok.Add(p);
            Priority = ok;
        }

        public const int ImagePixels = 16 * 8;

        public static string CleanImage(string img)
        {
            var sb = new System.Text.StringBuilder(ImagePixels * 6);
            string h = img ?? "";
            for (int i = 0; i < ImagePixels; i++)
            {
                string px = h.Length >= (i + 1) * 6 ? h.Substring(i * 6, 6) : "000000";
                int n;
                if (!int.TryParse(px, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out n)) px = "000000";
                sb.Append(px.ToUpperInvariant());
            }
            return sb.ToString();
        }

        public Rgb ImagePixel(int x, int y)
        {
            if (x < 0 || x >= 16 || y < 0 || y >= 8 || IdleImage == null || IdleImage.Length < ImagePixels * 6) return Rgb.Off;
            return Rgb.Parse(IdleImage.Substring((y * 16 + x) * 6, 6), Rgb.Off);
        }

        public void SetImagePixel(int x, int y, Rgb c)
        {
            if (x < 0 || x >= 16 || y < 0 || y >= 8) return;
            IdleImage = CleanImage(IdleImage);
            int i = (y * 16 + x) * 6;
            IdleImage = IdleImage.Substring(0, i) + c.Hex.Substring(1) + IdleImage.Substring(i + 6);
        }

        static double Clamp(double v, double lo, double hi) { return double.IsNaN(v) ? lo : (v < lo ? lo : (v > hi ? hi : v)); }
    }

    /// <summary>Donnees de jeu utiles a la LightBox (rempli par LightBoxAdapter).</summary>
    public class LightBoxInput
    {
        public bool GameRunning;
        public bool Paused;
        public string Gear = "";                // "N", "R", "1".."9"
        public double RpmPct;                    // 0..100 (regime / regime max)
        public bool PitLimiter;
        public bool InPitLane;
        public bool Yellow, Blue, White, Black, Green, Checkered, Orange;
        public bool SpotterLeft, SpotterRight;
        public bool AbsActive, TcActive;
        /// <summary>null = le jeu ne dit pas ou est le jaune ; true/false = jaune dans MON secteur (LMU / rFactor 2).</summary>
        public bool? YellowInMySector;
        public double Time;                      // secondes (animations)
        // studio (v1.3)
        public Dictionary<string, object> Props; // valeurs des proprietes SimHub utilisees par les regles et les textes (nom -> valeur)
        public bool[] Slots;                     // boutons perso 1..8 (actions AviX.LightBox.Perso1..8) actifs
        public double[] SlotSince;               // instant d'activation de chaque bouton (les animations repartent du debut)
        public DateTime Clock;                   // heure locale (texte {Heure})
    }

    public enum LightBoxScene { Off, Idle, Gear, Redline, Flag, PitLimiter, Spotter, Test, Abs, Tc, Custom }

    public sealed class LightBoxFrame
    {
        public readonly int Width, Height;
        public readonly Rgb[] Pixels;            // [y * Width + x], y = 0 en haut
        public LightBoxScene Scene;
        public string Flag = "";                 // nom du drapeau affiche
        public string Custom = "";               // nom de la creation affichee (scene perso, apparence perso, fond)
        public int ShiftLevel;                   // 0..8 (shift lights allumees)
        public LightBoxFrame(int w, int h) { Width = w; Height = h; Pixels = new Rgb[w * h]; }
        public Rgb this[int x, int y] { get { return Pixels[y * Width + x]; } set { if (x >= 0 && x < Width && y >= 0 && y < Height) Pixels[y * Width + x] = value; } }
        public void Fill(Rgb c) { for (int i = 0; i < Pixels.Length; i++) Pixels[i] = c; }
        public int LitCount { get { int n = 0; foreach (var p in Pixels) if (!p.IsOff) n++; return n; } }
    }

    /// <summary>Dessine l'image de la LightBox a partir des donnees de jeu.</summary>
    public static partial class LightBoxRenderer
    {
        // police 5x7 : 7 lignes de 5 bits (bit 4 = colonne de gauche)
        static readonly Dictionary<char, byte[]> Font = new Dictionary<char, byte[]>
        {
            { '0', new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E } },
            { '1', new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E } },
            { '2', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F } },
            { '3', new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E } },
            { '4', new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 } },
            { '5', new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E } },
            { '6', new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E } },
            { '7', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 } },
            { '8', new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E } },
            { '9', new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C } },
            { 'N', new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 } },
            { 'R', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 } },
            { 'P', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 } },
            { '-', new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 } },
            { 'A', new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 } },
            { 'V', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 } },
            { 'I', new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E } },
            { 'X', new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 } },
            { 'D', new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C } },
            { 'T', new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 } },
            { ' ', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 } },
            { 'B', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E } },
            { 'C', new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E } },
            { 'E', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F } },
            { 'F', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 } },
            { 'G', new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F } },
            { 'H', new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 } },
            { 'J', new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C } },
            { 'K', new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 } },
            { 'L', new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F } },
            { 'M', new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 } },
            { 'O', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } },
            { 'Q', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D } },
            { 'S', new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E } },
            { 'U', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } },
            { 'W', new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A } },
            { 'Y', new byte[] { 0x11, 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04 } },
            { 'Z', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F } },
            { '!', new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 } },
            { '?', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04 } },
            { '.', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C } },
            { ':', new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 } },
            { '/', new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 } },
            { '+', new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 } },
            { '\'', new byte[] { 0x04, 0x04, 0x08, 0x00, 0x00, 0x00, 0x00 } },
            { '%', new byte[] { 0x18, 0x19, 0x02, 0x04, 0x08, 0x13, 0x03 } },
            { '#', new byte[] { 0x0A, 0x0A, 0x1F, 0x0A, 0x1F, 0x0A, 0x0A } },
            { '=', new byte[] { 0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00 } },
            { '<', new byte[] { 0x02, 0x04, 0x08, 0x10, 0x08, 0x04, 0x02 } },
            { '>', new byte[] { 0x08, 0x04, 0x02, 0x01, 0x02, 0x04, 0x08 } },
            { '(', new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 } },
            { ')', new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 } },
            { '*', new byte[] { 0x00, 0x04, 0x15, 0x0E, 0x15, 0x04, 0x00 } },
            { ',', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x0C, 0x04, 0x08 } },
            { '_', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F } },
        };

        /// <summary>Texte pret a afficher : majuscules, accents retires, caracteres inconnus remplaces par une espace.</summary>
        public static string CleanText(string t)
        {
            var norm = (t ?? "").Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (char ch in norm)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                char u = char.ToUpperInvariant(ch);
                sb.Append(Font.ContainsKey(u) ? u : ' ');
            }
            return sb.ToString();
        }

        public static LightBoxFrame Render(LightBoxInput d, LightBoxSettings s)
        {
            var f = new LightBoxFrame(s.Width, LightBoxSettings.Height);
            if (d == null || !s.Enabled) { f.Scene = LightBoxScene.Off; return f; }
            RenderBase(f, d, s);
            DrawOverlays(f, d, s);
            return f;
        }

        static void RenderBase(LightBoxFrame f, LightBoxInput d, LightBoxSettings s)
        {
            if (!d.GameRunning)
            {
                if (DrawActiveRule(f, d, s, true)) return;
                f.Scene = LightBoxScene.Idle;
                if (s.ShowIdle) DrawIdle(f, d, s);
                return;
            }
            bool blink = ((int)Math.Floor(d.Time * 6)) % 2 == 0;      // 3 Hz

            var order = s.Priority != null && s.Priority.Count > 0 ? s.Priority : new List<string>(LightBoxSettings.DefaultPriority);
            foreach (var scene in order)
            {
                switch (scene)
                {
                    default:
                        if (DrawRuleByKey(f, d, s, scene, false)) return;
                        break;
                    case "Spotter":
                        if (s.ShowSpotter && (d.SpotterLeft || d.SpotterRight)) { DrawSpotter(f, d, s, blink); return; }
                        break;
                    case "PitLimiter":
                        if (s.ShowPitLimiter && d.PitLimiter) { DrawPit(f, d, s); return; }
                        break;
                    case "Flag":
                        string flag = s.ShowFlags ? CurrentFlag(d, s) : "";
                        if (flag != "") { DrawFlag(f, flag, d, s, blink); return; }
                        break;
                    case "Redline":
                        if (s.ShowRedline && d.RpmPct >= s.RedlinePct && !d.Paused)
                        {
                            f.Scene = LightBoxScene.Redline;
                            if (DrawSkin(f, "Redline", d, s)) return;
                            if (blink) f.Fill(Rgb.Parse(s.ShiftHighColor, new Rgb(255, 32, 32)));
                            return;
                        }
                        break;
                }
            }
            DrawGear(f, d, s, blink);
            return;
        }

        /// <summary>Hors course : texte perso qui defile (par defaut "AVIX 3D"), ou dessin perso.</summary>
        static void DrawIdle(LightBoxFrame f, LightBoxInput d, LightBoxSettings s)
        {
            double time = d.Time;
            if (s.IdleMode == LightBoxIdleMode.Creation)
            {
                var cr = s.FindCreation(s.IdleCreationId);
                if (cr != null) { f.Custom = cr.Name; DrawCreation(f, cr, d, s, 0, 1); }
                return;
            }
            if (s.IdleMode == LightBoxIdleMode.Image)
            {
                double k = s.IdleImageBlink ? 0.55 + 0.45 * Math.Cos(time * Math.PI) : 1;   // respiration lente (2 s)
                for (int y = 0; y < f.Height; y++)
                    for (int x = 0; x < f.Width; x++) f[x, y] = s.ImagePixel(x, y).Scale(k);
                return;
            }
            string clean = CleanText(s.IdleText).TrimEnd();
            if (clean.Trim() == "") return;
            var c = Rgb.Parse(s.IdleColor, new Rgb(193, 193, 7)).Scale(0.6);
            int textW = clean.Length * 6 - 1;
            if (s.IdleSpeed <= 0)
            {   // fixe, centre (coupe si trop long)
                int x0 = Math.Max(0, (f.Width - textW) / 2);
                for (int x = 0; x < f.Width; x++) Column(f, clean, x - x0, x, c);
                return;
            }
            string text = clean + "   ";
            int total = text.Length * 6;
            int off = (int)Math.Floor(time * s.IdleSpeed) % total;
            for (int x = 0; x < f.Width; x++) Column(f, text, (x + off) % total, x, c);
        }

        static void Column(LightBoxFrame f, string text, int col, int x, Rgb c)
        {
            if (col < 0) return;
            int ch = col / 6, cx = col % 6;
            byte[] g;
            if (ch >= text.Length || cx >= 5 || !Font.TryGetValue(text[ch], out g)) return;
            for (int y = 0; y < 7; y++) if ((g[y] & (0x10 >> cx)) != 0) f[x, y] = c;
        }

        /// <summary>Drapeau prioritaire (noir &gt; bleu &gt; jaune &gt; blanc &gt; vert &gt; damier &gt; orange) ou "".</summary>
        public static string CurrentFlag(LightBoxInput d) { return CurrentFlag(d, null); }

        public static string CurrentFlag(LightBoxInput d, LightBoxSettings s)
        {
            if (d.Black) return "Noir";
            if (d.Blue) return "Bleu";
            bool yellow = d.Yellow;
            if (s != null && s.YellowMySectorOnly && d.YellowInMySector.HasValue) yellow = d.YellowInMySector.Value;
            if (yellow) return "Jaune";
            if (d.White) return "Blanc";
            if (d.Green) return "Vert";
            if (d.Checkered) return "Damier";
            if (d.Orange) return "Orange";
            return "";
        }

        public static Rgb FlagColor(string flag, LightBoxSettings s)
        {
            switch (flag)
            {
                case "Jaune": return Rgb.Parse(s.YellowColor, new Rgb(255, 208, 0));
                case "Bleu": return Rgb.Parse(s.BlueColor, new Rgb(16, 64, 255));
                case "Blanc": return Rgb.Parse(s.WhiteColor, new Rgb(255, 255, 255));
                case "Vert": return Rgb.Parse(s.GreenColor, new Rgb(0, 220, 60));
                case "Noir": return Rgb.Parse(s.BlackColor, new Rgb(255, 255, 255));
                case "Orange": return Rgb.Parse(s.OrangeColor, new Rgb(255, 96, 0));
                case "Damier": return new Rgb(255, 255, 255);
            }
            return Rgb.Off;
        }

        static void DrawFlag(LightBoxFrame f, string flag, LightBoxInput d, LightBoxSettings s, bool blink)
        {
            f.Scene = LightBoxScene.Flag; f.Flag = flag;
            if (DrawSkin(f, "Flag:" + flag, d, s)) return;
            var c = FlagColor(flag, s);
            if (flag == "Damier")
            {   // damier 2x2 qui defile
                int shift = (int)Math.Floor(d.Time * 4) % 4;
                for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++)
                        if ((((x + shift) / 2) + (y / 2)) % 2 == 0) f[x, y] = c;
                return;
            }
            if (flag == "Noir")
            {   // contour blanc clignotant (un drapeau noir plein ecran ne se verrait pas)
                if (!blink) return;
                for (int x = 0; x < f.Width; x++) { f[x, 0] = c; f[x, f.Height - 1] = c; }
                for (int y = 0; y < f.Height; y++) { f[0, y] = c; f[f.Width - 1, y] = c; }
                return;
            }
            if (flag == "Bleu" || flag == "Jaune") { if (blink) f.Fill(c); return; }   // clignote : plein / eteint
            f.Fill(c);
        }

        static void DrawPit(LightBoxFrame f, LightBoxInput d, LightBoxSettings s)
        {
            f.Scene = LightBoxScene.PitLimiter;
            if (DrawSkin(f, "PitLimiter", d, s)) return;
            var c = Rgb.Parse(s.PitColor, new Rgb(32, 96, 255));
            var w = new Rgb(255, 255, 255);
            // chevrons qui defilent vers la droite
            int phase = (int)Math.Floor(d.Time * 8);
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    int dy = y < 4 ? 3 - y : y - 4;          // forme de chevron ">"
                    int k = x - dy - phase;
                    int m = ((k % 4) + 4) % 4;
                    f[x, y] = m < 2 ? c : (m == 2 ? w.Scale(0.6) : Rgb.Off);
                }
        }

        static void DrawSpotter(LightBoxFrame f, LightBoxInput d, LightBoxSettings s, bool blink)
        {
            f.Scene = LightBoxScene.Spotter;
            if (DrawSkin(f, d.SpotterLeft && d.SpotterRight ? "SpotterBoth" : (d.SpotterLeft ? "SpotterLeft" : "SpotterRight"), d, s)) return;
            var c = Rgb.Parse(s.SpotterColor, new Rgb(255, 140, 0));
            if (!blink) return;                       // clignote plein / eteint
            int half = f.Width / 2;                   // fleche(s) vers le cote ou se trouve la voiture
            for (int a = 0; a < half / 4; a++)
            {
                if (d.SpotterLeft) DrawArrow(f, a * 4, true, c);
                if (d.SpotterRight) DrawArrow(f, f.Width - 4 - a * 4, false, c);
            }
        }

        // triangle plein 4 x 8 : pointe vers la gauche (left) ou la droite
        static readonly string[] Arrow = { "...#", "..##", ".###", "####", "####", ".###", "..##", "...#" };

        static void DrawArrow(LightBoxFrame f, int x0, bool left, Rgb c)
        {
            for (int y = 0; y < 8 && y < f.Height; y++)
                for (int x = 0; x < 4; x++)
                    if (Arrow[y][left ? x : 3 - x] == '#') f[x0 + x, y] = c;
        }

        /// <summary>Nombre de shift lights (0..8) pour un regime donne.</summary>
        public static int ShiftLevel(double rpmPct, LightBoxSettings s)
        {
            if (rpmPct < s.ShiftStartPct) return 0;
            if (rpmPct >= s.ShiftPct) return 8;
            double t = (rpmPct - s.ShiftStartPct) / (s.ShiftPct - s.ShiftStartPct);
            return Math.Max(1, Math.Min(7, (int)Math.Floor(t * 8) + 1));
        }

        static void DrawGear(LightBoxFrame f, LightBoxInput d, LightBoxSettings s, bool blink)
        {
            f.Scene = LightBoxScene.Gear;
            DrawBackground(f, d, s);
            int level = s.ShowShift ? ShiftLevel(d.RpmPct, s) : 0;
            f.ShiftLevel = level;
            bool now = level >= 8;
            if (s.ShowShift && level > 0)
            {
                Rgb low = Rgb.Parse(s.ShiftLowColor, new Rgb(0, 220, 60)), mid = Rgb.Parse(s.ShiftMidColor, new Rgb(193, 193, 7)),
                    high = Rgb.Parse(s.ShiftHighColor, new Rgb(255, 32, 32)), go = Rgb.Parse(s.ShiftNowColor, new Rgb(32, 96, 255));
                if (f.Width >= 16)
                {   // barres verticales de 4 colonnes de chaque cote, qui montent de bas en haut
                    for (int i = 0; i < level; i++)
                    {
                        int y = f.Height - 1 - i;
                        Rgb c = now ? (blink ? go : Rgb.Off) : (i < 3 ? low : (i < 6 ? mid : high));
                        for (int x = 0; x < 4; x++) { f[x, y] = c; f[f.Width - 1 - x, y] = c; }
                    }
                }
                else
                {   // une seule matrice : ligne du haut
                    for (int i = 0; i < level; i++) f[i, 0] = now ? (blink ? go : Rgb.Off) : (i < 3 ? low : (i < 6 ? mid : high));
                }
            }
            char g; Rgb gc;
            bool abs = s.ShowAbs && d.AbsActive, tc = s.ShowTc && d.TcActive;
            if (abs && tc) { abs = blink; tc = !blink; }       // les deux : alternent
            if (abs) { f.Scene = LightBoxScene.Abs; if (SkinFull(f, "Abs", d, s)) return; g = 'A'; gc = Rgb.Parse(s.AbsColor, new Rgb(255, 140, 0)); }
            else if (tc) { f.Scene = LightBoxScene.Tc; if (SkinFull(f, "Tc", d, s)) return; g = 'T'; gc = Rgb.Parse(s.TcColor, new Rgb(0, 200, 255)); }
            else
            {
                if (!s.ShowGear) return;
                g = GearChar(d.Gear);
                gc = now && blink ? Rgb.Parse(s.ShiftNowColor, new Rgb(32, 96, 255)) : Rgb.Parse(s.GearColor, new Rgb(255, 255, 255));
            }
            byte[] glyph;
            if (!Font.TryGetValue(g, out glyph)) return;
            int x0 = (f.Width - 5) / 2, y0 = f.Width >= 16 ? 1 : 1;
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                    if ((glyph[y] & (0x10 >> x)) != 0) f[x0 + x, y0 + y] = gc;
        }

        public static char GearChar(string gear)
        {
            if (string.IsNullOrWhiteSpace(gear)) return '-';
            string g = gear.Trim().ToUpperInvariant();
            if (g == "0" || g == "N") return 'N';
            if (g == "R" || g == "-1") return 'R';
            if (g == "P") return 'P';
            char c = g[0];
            return char.IsDigit(c) ? c : '-';
        }

        /// <summary>Mire de test : bandes de couleur + numero de matrice (verifie le cablage).</summary>
        public static LightBoxFrame TestPattern(LightBoxSettings s, double time)
        {
            var f = new LightBoxFrame(s.Width, LightBoxSettings.Height) { Scene = LightBoxScene.Test };
            var cols = new[] { new Rgb(255, 0, 0), new Rgb(0, 255, 0), new Rgb(0, 0, 255), new Rgb(255, 255, 255) };
            int step = (int)Math.Floor(time * 2) % 4;
            for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++) f[x, y] = Rgb.Off;
            // pixel (0,0) toujours rouge : coin haut gauche ; ligne du haut = couleur qui tourne
            for (int x = 0; x < f.Width; x++) f[x, 0] = cols[step];
            for (int y = 0; y < f.Height; y++) f[0, y] = new Rgb(255, 0, 0);
            f[f.Width - 1, f.Height - 1] = new Rgb(0, 255, 0);   // coin bas droit en vert
            return f;
        }
    }

    /// <summary>Ordre des LED : (x, y) logique -> index dans la chaine WS2812B.</summary>
    public static class LightBoxLayout
    {
        public static int Index(int x, int y, LightBoxSettings s)
        {
            int w = s.Width;
            if (s.MirrorX) x = w - 1 - x;
            int panel = x / 8, px = x % 8, py = y;
            if (s.Panels >= 2 && s.SwapPanels) panel = 1 - panel;
            // rotation de chaque matrice (sens horaire)
            int rx = px, ry = py;
            switch (s.Rotation)
            {
                case 90: rx = py; ry = 7 - px; break;
                case 180: rx = 7 - px; ry = 7 - py; break;
                case 270: rx = 7 - py; ry = px; break;
            }
            int col = (s.Serpentine && (ry % 2 == 1)) ? 7 - rx : rx;
            return panel * 64 + ry * 8 + col;
        }

        /// <summary>Image logique -> tableau GRB/RGB dans l'ordre de la chaine, luminosite appliquee.</summary>
        public static byte[] ToWire(LightBoxFrame f, LightBoxSettings s)
        {
            var buf = new byte[s.LedCount * 3];
            double k = s.Brightness / 100.0;
            // limite de courant : WS2812B ~20 mA par couleur a fond -> on assombrit toute l'image si l'estimation depasse MaxMilliamps
            double ma = 0;
            foreach (var p in f.Pixels) ma += (p.R + p.G + p.B) / 255.0 * 20.0 * k;
            if (ma > s.MaxMilliamps && ma > 0) k *= s.MaxMilliamps / ma;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    int i = Index(x, y, s);
                    if (i < 0 || i >= s.LedCount) continue;
                    var c = f[x, y].Scale(k);
                    buf[i * 3] = c.R; buf[i * 3 + 1] = c.G; buf[i * 3 + 2] = c.B;
                }
            return buf;
        }
    }

    /// <summary>
    /// Protocole serie LightBox (firmware AviX, 115 200 bauds) :
    ///   PC -> carte : "?\n"                                    -> "AVIXLIGHTBOX,1,&lt;nbLED&gt;\n"
    ///                 0xA5 0x5A &lt;n_hi&gt; &lt;n_lo&gt; R G B ... (n x 3 octets) &lt;somme 8 bits des RGB&gt;
    ///   carte -> PC : 'K' apres affichage d'une image (le PC attend 'K' avant d'envoyer la suivante :
    ///                 pendant l'envoi aux LED les interruptions sont coupees, un octet recu serait perdu),
    ///                 'E' si la somme est fausse.
    ///   La carte eteint la matrice si aucune image depuis 2 s.
    /// </summary>
    public static class LightBoxProtocol
    {
        public const string HelloPrefix = "AVIXLIGHTBOX";
        public const int ProtocolVersion = 1;
        public const int Baud = 115200;
        public const byte Sync1 = 0xA5, Sync2 = 0x5A;

        public static byte[] EncodeFrame(byte[] rgb)
        {
            int n = rgb.Length / 3;
            var b = new byte[4 + rgb.Length + 1];
            b[0] = Sync1; b[1] = Sync2; b[2] = (byte)(n >> 8); b[3] = (byte)n;
            int sum = 0;
            for (int i = 0; i < rgb.Length; i++) { b[4 + i] = rgb[i]; sum += rgb[i]; }
            b[b.Length - 1] = (byte)sum;
            return b;
        }

        /// <summary>"AVIXLIGHTBOX,1,128" -&gt; version 1, 128 LED.</summary>
        public static bool TryParseHello(string line, out int version, out int leds)
        {
            version = 0; leds = 0;
            if (string.IsNullOrWhiteSpace(line)) return false;
            var p = line.Trim().Split(',');
            if (p.Length < 2 || p[0] != HelloPrefix) return false;
            if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out version)) return false;
            if (p.Length >= 3) int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out leds);
            return true;
        }
    }
}
