// Onglet LightBox : apercu en direct de la matrice 16 x 8, mode (Appareil SimHub / Firmware AviX), cablage, scenes, seuils, couleurs,
// studio de personnalisation (LightBoxStudioView.cs).
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avix.Modules2;
using Avix.Suite;
using Avix.Wind;
using Avix.LightBox.Core;

namespace Avix.LightBox
{
    public partial class LightBoxSettingsView : UserControl
    {
        const double Px = 18;
        readonly AvixLightBox _m;
        readonly TextBlock _status = Kit.Text(""), _scene = Kit.Text("");
        readonly Canvas _preview = new Canvas();
        Border[] _dots = new Border[0];
        int _dotsW;
        StackPanel _avixBox;
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };

        public LightBoxSettingsView(AvixLightBox m)
        {
            _m = m;
            var s = m.Settings;
            Action save = () => { s.Sanitize(); m.Save(); };

            var page = Kit.Page();
            page.Children.Add(Kit.Title("AVIX LightBox"));
            page.Children.Add(Kit.Hint("Afficheur LED de course : rapport et moment idéal pour passer, drapeaux, voiture à gauche / à droite (spotter), pit limiter et zone rouge."));

            // ---------------------------------------------------------------- apercu
            var pv = Kit.Section(page, "Aperçu en direct");
            pv.Children.Add(new Border { Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(6), Child = _preview });
            pv.Children.Add(_scene);
            pv.Children.Add(Kit.Btn("Mire de test (5 s)", () => m.StartTest()));
            pv.Children.Add(Kit.Hint("La mire allume la ligne du haut, la colonne de gauche en rouge et le coin bas droit en vert : si ce n'est pas le cas sur ta LightBox, corrige le câblage plus bas."));

            // ---------------------------------------------------------------- mode
            var st = Kit.Section(page, "Pilotage");
            st.Children.Add(Kit.Check("LightBox activée", s.Enabled, v => { s.Enabled = v; save(); }));
            var mode = new ComboBox { Width = 340 };
            mode.Items.Add("Appareil SimHub (firmware d'origine, LightBox déjà vendues)");
            mode.Items.Add("Firmware AviX (piloté par ce plugin)");
            mode.SelectedIndex = (int)s.Mode;
            st.Children.Add(Kit.Row("Mode", mode));
            st.Children.Add(_status);
            var simBox = new StackPanel();
            simBox.Children.Add(Kit.Hint("Rien ne change pour ta LightBox : elle reste pilotée par son appareil et son profil LED dans SimHub (Arduino > RGB Matrix). " +
                "AviX publie en plus les propriétés AviX.LightBox.* (Scene, Rapport, ShiftLeds, Drapeau, CouleurDrapeau, SpotterGauche / SpotterDroite, PitLimiter, ZoneRouge) utilisables dans ce profil."));
            st.Children.Add(simBox);
            _avixBox = new StackPanel();
            _avixBox.Children.Add(Kit.Hint("1. Flashe firmware\\AVIX_LightBox\\AVIX_LightBox.ino sur le Nano de la LightBox (Arduino IDE, bibliothèque Adafruit NeoPixel).  " +
                "2. Dans SimHub, désactive l'appareil Arduino de la LightBox (sinon le port COM est déjà pris).  3. Choisis ce mode : AviX trouve la carte tout seul."));
            _avixBox.Children.Add(Kit.Row("Port COM (vide = automatique)", Kit.Str(() => s.Port, v => s.Port = v, () => { save(); m.Reconnect(); }, 90)));
            _avixBox.Children.Add(Kit.Row("Luminosité", new Gauge(() => s.Brightness, v => s.Brightness = v, save, 1, 100, 1, "%")));
            _avixBox.Children.Add(Kit.Row("Courant maximum", new Gauge(() => s.MaxMilliamps, v => s.MaxMilliamps = v, save, 100, 3000, 50, "mA")));
            _avixBox.Children.Add(Kit.Hint("Plein écran blanc à 100 % = environ 3,8 A pour 64 LED : ça chauffe et l'USB coupe. L'image est assombrie automatiquement au-delà du courant maximum (500 mA = port USB). 30-40 % de luminosité suffit largement."));
            _avixBox.Children.Add(Kit.Btn("Reconnecter", () => m.Reconnect()));
            st.Children.Add(_avixBox);
            Action showMode = () =>
            {
                bool avix = s.Mode == LightBoxMode.AviXFirmware;
                _avixBox.Visibility = avix ? Visibility.Visible : Visibility.Collapsed;
                simBox.Visibility = avix ? Visibility.Collapsed : Visibility.Visible;
            };
            mode.SelectionChanged += (o, e) => { if (mode.SelectedIndex < 0) return; s.Mode = (LightBoxMode)mode.SelectedIndex; save(); m.ApplyMode(); showMode(); };
            showMode();

            // ---------------------------------------------------------------- scenes
            var sc = Kit.Section(page, "Ce qu'elle affiche");
            sc.Children.Add(Kit.Hint("L'ordre de priorité se règle plus bas (Personnalisation). Le rapport + shift lights passent toujours en dernier (remplacé par A / T quand l'ABS ou l'antipatinage agit)."));
            sc.Children.Add(Kit.Check("ABS en action : lettre A orange à la place du rapport", s.ShowAbs, v => { s.ShowAbs = v; save(); }));
            sc.Children.Add(Kit.Check("Antipatinage (TC) en action : lettre T bleue", s.ShowTc, v => { s.ShowTc = v; save(); }));
            sc.Children.Add(Kit.Check("Drapeau jaune seulement quand je suis dans le secteur concerné (LMU / rFactor 2)", s.YellowMySectorOnly, v => { s.YellowMySectorOnly = v; save(); }));
            sc.Children.Add(Kit.Check("Voiture à gauche / à droite (flèches, spotter)", s.ShowSpotter, v => { s.ShowSpotter = v; save(); }));
            sc.Children.Add(Kit.Check("Pit limiter (chevrons animés)", s.ShowPitLimiter, v => { s.ShowPitLimiter = v; save(); }));
            sc.Children.Add(Kit.Check("Drapeaux (jaune, bleu, blanc, noir, vert, damier, orange)", s.ShowFlags, v => { s.ShowFlags = v; save(); }));
            sc.Children.Add(Kit.Check("Zone rouge (clignote en rouge)", s.ShowRedline, v => { s.ShowRedline = v; save(); }));
            sc.Children.Add(Kit.Check("Rapport engagé", s.ShowGear, v => { s.ShowGear = v; save(); }));
            sc.Children.Add(Kit.Check("Shift lights (barres sur les côtés)", s.ShowShift, v => { s.ShowShift = v; save(); }));

            var sh = Kit.Section(page, "Shift lights");
            sh.Children.Add(Kit.Hint("En % du régime maximum de la voiture. Vert puis jaune puis rouge, tout en bleu (clignotant) au moment de passer le rapport."));
            sh.Children.Add(Kit.Row("Début des shift lights", new Gauge(() => s.ShiftStartPct, v => s.ShiftStartPct = v, save, 30, 99, 0.5, "%")));
            sh.Children.Add(Kit.Row("Moment de passer", new Gauge(() => s.ShiftPct, v => s.ShiftPct = v, save, 50, 100, 0.5, "%")));
            sh.Children.Add(Kit.Row("Zone rouge", new Gauge(() => s.RedlinePct, v => s.RedlinePct = v, save, 50, 101, 0.5, "%")));

            // ---------------------------------------------------------------- couleurs
            var co = Kit.Section(page, "Couleurs");
            co.Children.Add(Kit.Hint("Code couleur hexadécimal (ex. #C1C107 = jaune AVIX)."));
            co.Children.Add(ColorRow("Rapport", () => s.GearColor, v => s.GearColor = v, save));
            co.Children.Add(ColorRow("Shift : bas", () => s.ShiftLowColor, v => s.ShiftLowColor = v, save));
            co.Children.Add(ColorRow("Shift : milieu", () => s.ShiftMidColor, v => s.ShiftMidColor = v, save));
            co.Children.Add(ColorRow("Shift : haut / zone rouge", () => s.ShiftHighColor, v => s.ShiftHighColor = v, save));
            co.Children.Add(ColorRow("Moment de passer", () => s.ShiftNowColor, v => s.ShiftNowColor = v, save));
            co.Children.Add(ColorRow("Spotter", () => s.SpotterColor, v => s.SpotterColor = v, save));
            co.Children.Add(ColorRow("Pit limiter", () => s.PitColor, v => s.PitColor = v, save));
            co.Children.Add(ColorRow("Drapeau jaune", () => s.YellowColor, v => s.YellowColor = v, save));
            co.Children.Add(ColorRow("Drapeau bleu", () => s.BlueColor, v => s.BlueColor = v, save));
            co.Children.Add(ColorRow("Drapeau blanc", () => s.WhiteColor, v => s.WhiteColor = v, save));
            co.Children.Add(ColorRow("Drapeau vert", () => s.GreenColor, v => s.GreenColor = v, save));
            co.Children.Add(ColorRow("Drapeau noir (affiché en)", () => s.BlackColor, v => s.BlackColor = v, save));
            co.Children.Add(ColorRow("Drapeau orange", () => s.OrangeColor, v => s.OrangeColor = v, save));
            co.Children.Add(ColorRow("ABS (lettre A)", () => s.AbsColor, v => s.AbsColor = v, save));
            co.Children.Add(ColorRow("Antipatinage (lettre T)", () => s.TcColor, v => s.TcColor = v, save));

            BuildStudio(page, s, save);
            BuildRules(page, s, save);
            BuildLooks(page, s, save);
            BuildCustom(page, s, save);

            // ---------------------------------------------------------------- cablage (firmware AviX)
            var cb = Kit.Section(page, "Câblage des matrices (mode Firmware AviX)");
            cb.Children.Add(Kit.Hint("À régler une fois avec la mire de test, si l'image est à l'envers ou mélangée."));
            var panels = new ComboBox { Width = 220 }; panels.Items.Add("1 matrice 8×8"); panels.Items.Add("2 matrices 8×8 (16×8)");
            panels.SelectedIndex = s.Panels >= 2 ? 1 : 0;
            panels.SelectionChanged += (o, e) => { if (panels.SelectedIndex >= 0) { s.Panels = panels.SelectedIndex + 1; save(); } };
            cb.Children.Add(Kit.Row("Matrices", panels));
            var rot = new ComboBox { Width = 220 }; foreach (var r in new[] { "0°", "90°", "180°", "270°" }) rot.Items.Add(r);
            rot.SelectedIndex = s.Rotation / 90;
            rot.SelectionChanged += (o, e) => { if (rot.SelectedIndex >= 0) { s.Rotation = rot.SelectedIndex * 90; save(); } };
            cb.Children.Add(Kit.Row("Rotation de chaque matrice", rot));
            cb.Children.Add(Kit.Check("Lignes en zigzag (serpentin)", s.Serpentine, v => { s.Serpentine = v; save(); }));
            cb.Children.Add(Kit.Check("La matrice de droite est câblée en premier", s.SwapPanels, v => { s.SwapPanels = v; save(); }));
            cb.Children.Add(Kit.Check("Miroir gauche / droite", s.MirrorX, v => { s.MirrorX = v; save(); }));

            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _timer.Tick += (o, e) => Refresh();
            Loaded += (o, e) => _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            Refresh();
        }

        // ---------------------------------------------------------------- personnalisation : ecran hors course + ordre des scenes
        string _pen = "#C1C107";
        readonly Border[] _cells = new Border[LightBoxSettings.ImagePixels];
        Border _penSwatch;

        void BuildCustom(StackPanel page, LightBoxSettings s, Action save)
        {
            var cu = Kit.Section(page, "Hors course et priorités");
            cu.Children.Add(Kit.Hint("Visible sur la LightBox en mode Firmware AviX (en mode Appareil SimHub, c'est le profil LED de SimHub qui dessine)."));

            cu.Children.Add(Kit.Text("Hors course (jeu fermé, menus)"));
            var idle = new ComboBox { Width = 260 };
            idle.Items.Add("Texte qui défile"); idle.Items.Add("Mon dessin"); idle.Items.Add("Rien (éteinte)"); idle.Items.Add("Une de mes créations (studio)");
            idle.SelectedIndex = !s.ShowIdle ? 2 : (s.IdleMode == LightBoxIdleMode.Creation ? 3 : (int)s.IdleMode);
            cu.Children.Add(Kit.Row("Afficher", idle));
            var crBox = new StackPanel();
            crBox.Children.Add(Kit.Row("Création", CreationCombo(s, () => s.IdleCreationId, v => { s.IdleCreationId = v; save(); }, "(choisir)")));
            cu.Children.Add(crBox);

            var textBox = new StackPanel();
            textBox.Children.Add(Kit.Row("Texte", Kit.Str(() => s.IdleText, v => s.IdleText = v, save, 220)));
            textBox.Children.Add(Kit.Hint("Lettres sans accent, chiffres et ! ? . : / + - ' (les accents sont retirés). Ex. : ton pseudo, ton numéro, ton équipe."));
            textBox.Children.Add(Kit.Row("Vitesse de défilement (0 = fixe)", new Gauge(() => s.IdleSpeed, v => s.IdleSpeed = v, save, 0, 30, 1, "col/s")));
            textBox.Children.Add(ColorRow("Couleur du texte", () => s.IdleColor, v => s.IdleColor = v, save));
            cu.Children.Add(textBox);

            var imgBox = new StackPanel();
            imgBox.Children.Add(Kit.Hint("Clic gauche (ou glisser) : peindre avec la couleur choisie. Clic droit : effacer. Le dessin fait 16 × 8 (seulement les 8 colonnes de gauche avec une seule matrice)."));
            var grid = new Canvas { Width = 16 * 22, Height = 8 * 22, Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), Cursor = System.Windows.Input.Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 16; x++)
                {
                    var cell = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(3), IsHitTestVisible = false };
                    Canvas.SetLeft(cell, x * 22 + 1 + (x >= 8 ? 0 : 0)); Canvas.SetTop(cell, y * 22 + 1);
                    grid.Children.Add(cell);
                    _cells[y * 16 + x] = cell;
                }
            bool painting = false, erasing = false;
            Action<System.Windows.Input.MouseEventArgs> paint = e =>
            {
                var p = e.GetPosition(grid);
                int px = (int)(p.X / 22), py = (int)(p.Y / 22);
                if (px < 0 || px >= 16 || py < 0 || py >= 8) return;
                s.SetImagePixel(px, py, erasing ? Rgb.Off : Rgb.Parse(_pen, Rgb.Off));
                PaintCells(s);
            };
            grid.MouseLeftButtonDown += (o, e) => { painting = true; erasing = false; grid.CaptureMouse(); paint(e); e.Handled = true; };
            grid.MouseRightButtonDown += (o, e) => { painting = true; erasing = true; grid.CaptureMouse(); paint(e); e.Handled = true; };
            grid.MouseMove += (o, e) => { if (painting) paint(e); };
            System.Windows.Input.MouseButtonEventHandler up = (o, e) => { if (!painting) return; painting = false; grid.ReleaseMouseCapture(); save(); };
            grid.MouseLeftButtonUp += up; grid.MouseRightButtonUp += up;
            imgBox.Children.Add(new Border { Padding = new Thickness(6), Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Child = grid, Margin = new Thickness(0, 4, 0, 6) });

            var pal = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var hex in new[] { "#C1C107", "#FFFFFF", "#FF2020", "#FF8C00", "#FFD000", "#00DC3C", "#00C8FF", "#2060FF", "#A040FF", "#FF40A0" })
            {
                string h = hex; var c = Rgb.Parse(h, Rgb.Off);
                var sw = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = h };
                sw.MouseLeftButtonDown += (o, e) => { _pen = h; ShowPen(); };
                pal.Children.Add(sw);
            }
            imgBox.Children.Add(pal);
            _penSwatch = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(3), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var penRow = new StackPanel { Orientation = Orientation.Horizontal };
            penRow.Children.Add(Kit.Str(() => _pen, v => { var c = Rgb.Parse(v, new Rgb(1, 1, 1)); if (!(c.R == 1 && c.G == 1 && c.B == 1)) _pen = c.Hex; }, ShowPen, 90));
            penRow.Children.Add(_penSwatch);
            imgBox.Children.Add(Kit.Row("Couleur du pinceau", penRow));
            var ib = new WrapPanel();
            ib.Children.Add(Kit.Btn("Tout effacer", () => { s.IdleImage = ""; s.Sanitize(); PaintCells(s); save(); }));
            ib.Children.Add(Kit.Btn("Tout remplir", () => { var c = Rgb.Parse(_pen, Rgb.Off); for (int y = 0; y < 8; y++) for (int x = 0; x < 16; x++) s.SetImagePixel(x, y, c); PaintCells(s); save(); }));
            ib.Children.Add(Kit.Btn("Partir du texte", () =>
            {
                var t = new LightBoxSettings { Panels = 2, IdleMode = LightBoxIdleMode.Text, IdleText = s.IdleText, IdleSpeed = 0, IdleColor = s.IdleColor };
                t.Sanitize();
                var fr = LightBoxRenderer.Render(new LightBoxInput { GameRunning = false }, t);
                for (int y = 0; y < 8; y++) for (int x = 0; x < 16; x++) s.SetImagePixel(x, y, fr[x, y]);
                PaintCells(s); save();
            }));
            imgBox.Children.Add(ib);
            imgBox.Children.Add(Kit.Check("Le dessin respire (pulsation lente)", s.IdleImageBlink, v => { s.IdleImageBlink = v; save(); }));
            cu.Children.Add(imgBox);

            Action showIdle = () =>
            {
                textBox.Visibility = s.ShowIdle && s.IdleMode == LightBoxIdleMode.Text ? Visibility.Visible : Visibility.Collapsed;
                crBox.Visibility = s.ShowIdle && s.IdleMode == LightBoxIdleMode.Creation ? Visibility.Visible : Visibility.Collapsed;
                imgBox.Visibility = s.ShowIdle && s.IdleMode == LightBoxIdleMode.Image ? Visibility.Visible : Visibility.Collapsed;
            };
            idle.SelectionChanged += (o, e) =>
            {
                if (idle.SelectedIndex < 0) return;
                s.ShowIdle = idle.SelectedIndex != 2;
                if (idle.SelectedIndex < 2) s.IdleMode = (LightBoxIdleMode)idle.SelectedIndex;
                if (idle.SelectedIndex == 3) s.IdleMode = LightBoxIdleMode.Creation;
                save(); showIdle();
            };
            showIdle(); PaintCells(s); ShowPen();

            // ordre des scenes
            cu.Children.Add(new Border { Height = 14 });
            cu.Children.Add(Kit.Text("Ordre de priorité en course (la 1re l'emporte quand plusieurs arrivent en même temps)"));
            var prio = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            cu.Children.Add(prio);
            Action fill = null;
            fill = () =>
            {
                prio.Children.Clear();
                for (int i = 0; i < s.Priority.Count; i++)
                {
                    int k = i;
                    var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                    var l = Kit.Text((i + 1) + ". " + SceneName(s.Priority[i], s)); l.Width = 260;
                    r.Children.Add(l);
                    var upB = Kit.Btn("▲", () => { if (k > 0) { var t = s.Priority[k]; s.Priority[k] = s.Priority[k - 1]; s.Priority[k - 1] = t; save(); fill(); } });
                    var dnB = Kit.Btn("▼", () => { if (k < s.Priority.Count - 1) { var t = s.Priority[k]; s.Priority[k] = s.Priority[k + 1]; s.Priority[k + 1] = t; save(); fill(); } });
                    upB.Margin = dnB.Margin = new Thickness(0, 0, 6, 0);
                    upB.IsEnabled = k > 0; dnB.IsEnabled = k < s.Priority.Count - 1;
                    r.Children.Add(upB); r.Children.Add(dnB);
                    prio.Children.Add(r);
                }
                var last = Kit.Hint((s.Priority.Count + 1) + ". Rapport + shift lights (toujours en dernier)");
                prio.Children.Add(last);
            };
            _fillPriority = () => { s.Sanitize(); fill(); };
            fill();
            cu.Children.Add(Kit.Btn("Ordre par défaut", () => { s.Priority = new System.Collections.Generic.List<string>(LightBoxSettings.DefaultPriority); save(); fill(); }));
        }

        static string SceneName(string id, LightBoxSettings s)
        {
            if (id != null && id.StartsWith("Rule:")) { var r = s.FindRule(id.Substring(5)); return "Perso : " + (r == null ? "?" : r.Name) + (r != null && r.Overlay ? " (par-dessus)" : ""); }
            switch (id)
            {
                case "Spotter": return "Voiture à gauche / à droite";
                case "PitLimiter": return "Pit limiter";
                case "Flag": return "Drapeaux";
                case "Redline": return "Zone rouge";
                default: return id;
            }
        }

        void ShowPen()
        {
            var c = Rgb.Parse(_pen, Rgb.Off);
            if (_penSwatch != null) _penSwatch.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            foreach (var sw in _penSwatches) sw.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            foreach (var tb in _penBoxes) tb.Text = _pen;
        }

        void PaintCells(LightBoxSettings s)
        {
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 16; x++)
                {
                    var c = s.ImagePixel(x, y);
                    _cells[y * 16 + x].Background = c.IsOff ? Kit.B(Color.FromRgb(0x1A, 0x1A, 0x1A)) : new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                }
        }

        static StackPanel ColorRow(string label, Func<string> get, Action<string> set, Action save)
        {
            var sw = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(3), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Action paint = () => { var c = Rgb.Parse(get(), Rgb.Off); sw.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)); };
            var tb = Kit.Str(get, v =>
            {
                string h = (v ?? "").Trim().TrimStart('#'); int n;
                if (h.Length == 6 && int.TryParse(h, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out n)) set("#" + h.ToUpperInvariant());
            }, () => { save(); paint(); }, 90);
            paint();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(tb); row.Children.Add(sw);
            return Kit.Row(label, row);
        }

        void BuildDots(int w, int h)
        {
            _preview.Children.Clear();
            _preview.Width = w * Px; _preview.Height = h * Px;
            _dots = new Border[w * h]; _dotsW = w;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var d = new Border { Width = Px - 4, Height = Px - 4, CornerRadius = new CornerRadius((Px - 4) / 2), Background = Kit.B(Color.FromRgb(0x1A, 0x1A, 0x1A)) };
                    Canvas.SetLeft(d, x * Px + 2 + (w > 8 && x >= 8 ? 4 : 0)); Canvas.SetTop(d, y * Px + 2);
                    _preview.Children.Add(d);
                    _dots[y * w + x] = d;
                }
            if (w > 8) _preview.Width += 4;
        }

        void Refresh()
        {
            try
            {
                var f = _m.CurrentFrame;
                if (_dots.Length != f.Pixels.Length || _dotsW != f.Width) BuildDots(f.Width, f.Height);
                for (int i = 0; i < f.Pixels.Length; i++)
                {
                    var c = f.Pixels[i];
                    _dots[i].Background = c.IsOff ? Kit.B(Color.FromRgb(0x1A, 0x1A, 0x1A)) : new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                }
                string scene;
                switch (f.Scene)
                {
                    case LightBoxScene.Off: scene = "Éteinte (LightBox désactivée)"; break;
                    case LightBoxScene.Idle: scene = !_m.Settings.ShowIdle ? "En attente du jeu (éteinte)" : _m.Settings.IdleMode == LightBoxIdleMode.Image ? "Hors course (ton dessin)" : "Hors course (« " + _m.Settings.IdleText + " »)"; break;
                    case LightBoxScene.Flag: scene = "Drapeau " + f.Flag.ToLowerInvariant(); break;
                    case LightBoxScene.PitLimiter: scene = "Pit limiter"; break;
                    case LightBoxScene.Spotter: scene = "Spotter"; break;
                    case LightBoxScene.Redline: scene = "Zone rouge"; break;
                    case LightBoxScene.Abs: scene = "ABS en action"; break;
                    case LightBoxScene.Tc: scene = "Antipatinage en action"; break;
                    case LightBoxScene.Test: scene = "Mire de test"; break;
                    case LightBoxScene.Custom: scene = _m.PreviewRunning ? "Aperçu : " + f.Custom : "Scène perso : " + f.Custom; break;
                    default: scene = "Rapport" + (f.ShiftLevel > 0 ? " - shift " + f.ShiftLevel + "/8" : ""); break;
                }
                _scene.Text = "Affiché : " + scene + (_m.IsConnected && _m.Link.Fps > 0 ? "   (" + _m.Link.Fps + " images/s vers la LightBox)" : "");
                if (f.Scene != LightBoxScene.Custom && f.Custom != "") _scene.Text += "   + " + f.Custom;
                RefreshStudio(_m.Settings);
                _status.Text = _m.LinkStatus;
                _status.Foreground = Kit.B(_m.Settings.Mode == LightBoxMode.AviXFirmware ? (_m.IsConnected ? Kit.Good : Kit.Bad) : Kit.MutedC);
            }
            catch (Exception) { }
        }
    }
}
