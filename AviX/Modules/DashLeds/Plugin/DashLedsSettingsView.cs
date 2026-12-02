using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avix.DashLeds.Core;
using Avix.Modules2;

namespace Avix.DashLeds
{
    public class DashLedsSettingsView : UserControl
    {
        readonly AvixDashLeds _m;
        readonly TextBlock _info = Kit.Text("");
        readonly StackPanel _preview = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        readonly StackPanel _customBox = new StackPanel();
        readonly TextBox _formulas = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Height = 120 };
        readonly DispatcherTimer _timer = new DispatcherTimer();
        Border[] _dots = new Border[0];
        LedLayout _drawn;

        public DashLedsSettingsView(AvixDashLeds m)
        {
            _m = m;
            var s = m.Settings;
            Action save = () => { s.Sanitize(); m.Save(); };
            Action relayout = () => { s.Sanitize(); m.Save(); m.Engine.Rebuild(); BuildCustom(); BuildPreview(); _formulas.Text = LedHelp.Formulas(m.Engine.Layout.Total); };

            var page = Kit.Page();
            page.Children.Add(Kit.Title("AVIX LED Dash"));
            page.Children.Add(Kit.Hint("Calcule la couleur de chaque LED du dash. Branche ensuite ces couleurs dans l'éditeur de LED de SimHub (voir plus bas et INTEGRATION_WIND_DASHLEDS.md)."));

            var ap = Kit.Section(page, "Aperçu en direct");
            ap.Children.Add(Kit.Check("LED activées", s.Enabled, v => { s.Enabled = v; save(); }));
            ap.Children.Add(_preview); ap.Children.Add(_info);
            ap.Children.Add(Kit.Btn("Tester l'animation de démarrage", () => m.Engine.PlayStartup(m.Now)));

            var pr = Kit.Section(page, "Dashboard (nombre et ordre des LED)");
            var presets = LedPresets.BuiltIn();
            var combo = new ComboBox { Width = 300 };
            foreach (var p in presets) combo.Items.Add(p.Label);
            combo.Items.Add("Personnalisé (modifiable)");
            int sel = presets.FindIndex(p => string.Equals(p.Name, s.PresetName, StringComparison.OrdinalIgnoreCase));
            combo.SelectedIndex = sel >= 0 ? sel : presets.Count;
            combo.SelectionChanged += (o, e) =>
            {
                int i = combo.SelectedIndex; if (i < 0) return;
                s.PresetName = i < presets.Count ? presets[i].Name : LedPresets.CustomName;
                if (i < presets.Count) { s.Custom = presets[i].Clone(); s.Custom.Name = LedPresets.CustomName; s.Custom.NeedsCheck = false; }   // point de depart du personnalise
                relayout();
            };
            pr.Children.Add(Kit.Row("Preset", combo, 100));
            pr.Children.Add(Kit.Hint("Les presets marqués \"à vérifier\" sont des valeurs de départ : si ton dash a un autre nombre de LED, choisis \"Personnalisé\" (il reprend le dernier preset choisi) et corrige les tronçons. Ordre des tronçons = ordre de câblage ; \"inverse\" si le câblage va à l'envers (gauche : bas→haut, haut : gauche→droite, droite : haut→bas)."));
            pr.Children.Add(_customBox);

            var gl = Kit.Section(page, "Luminosité");
            gl.Children.Add(Kit.Row("Luminosité globale (%)", Kit.Num(() => s.Brightness, v => s.Brightness = v, save)));
            var idle = new ComboBox { Width = 200 }; idle.Items.Add("Éteint"); idle.Items.Add("Respiration douce");
            idle.SelectedIndex = (int)s.Idle;
            idle.SelectionChanged += (o, e) => { if (idle.SelectedIndex >= 0) { s.Idle = (IdleMode)idle.SelectedIndex; save(); } };
            gl.Children.Add(Kit.Row("Au repos (jeu arrêté / menu / pause)", idle));
            gl.Children.Add(Kit.Row("Luminosité au repos (%)", Kit.Num(() => s.IdleBrightness, v => s.IdleBrightness = v, save)));
            gl.Children.Add(ColorRow("Couleur au repos", () => s.ColorIdle, v => s.ColorIdle = v, save));

            var sh = Kit.Section(page, "Shift-lights (LED du haut)");
            sh.Children.Add(Kit.Check("Activé", s.ShiftEnabled, v => { s.ShiftEnabled = v; save(); }));
            sh.Children.Add(Kit.Row("Première LED à (% du régime)", Kit.Num(() => s.ShiftStartPct, v => s.ShiftStartPct = v, save)));
            sh.Children.Add(Kit.Row("Toutes allumées à (%)", Kit.Num(() => s.ShiftFullPct, v => s.ShiftFullPct = v, save)));
            sh.Children.Add(Kit.Row("Clignotement à partir de (%)", Kit.Num(() => s.ShiftBlinkPct, v => s.ShiftBlinkPct = v, save)));
            sh.Children.Add(Kit.Row("Fréquence de clignotement (max 3 Hz)", Kit.Num(() => s.BlinkHz, v => s.BlinkHz = v, save)));
            sh.Children.Add(Kit.Check("Du bord vers le centre (sinon gauche → droite)", s.ShiftFromEdges, v => { s.ShiftFromEdges = v; save(); }));
            sh.Children.Add(Kit.Check("Référence = ligne rouge du jeu si disponible (sinon régime max)", s.UseRedlineRpm, v => { s.UseRedlineRpm = v; save(); }));
            sh.Children.Add(Kit.Row("Tr/min = 100 % par rapport (ex 1=6500;2=7000)", Kit.Str(() => s.PerGearRpm, v => s.PerGearRpm = v, save, 200)));
            sh.Children.Add(ColorRow("Couleur du bas de la barre", () => s.ColorShiftLow, v => s.ColorShiftLow = v, save));
            sh.Children.Add(ColorRow("Couleur du milieu", () => s.ColorShiftMid, v => s.ColorShiftMid = v, save));
            sh.Children.Add(ColorRow("Couleur du haut", () => s.ColorShiftHigh, v => s.ColorShiftHigh = v, save));
            sh.Children.Add(ColorRow("Couleur du clignotement", () => s.ColorShiftBlink, v => s.ColorShiftBlink = v, save));

            var pt = Kit.Section(page, "Limiteur de stand (haut, prioritaire sur le shift)");
            pt.Children.Add(Kit.Check("Actif", s.PitEnabled, v => { s.PitEnabled = v; save(); }));
            pt.Children.Add(Kit.Row("Fréquence (max 3 Hz)", Kit.Num(() => s.PitBlinkHz, v => s.PitBlinkHz = v, save)));
            pt.Children.Add(ColorRow("Couleur", () => s.ColorPit, v => s.ColorPit = v, save));

            var fl = Kit.Section(page, "Drapeaux (LED des côtés) : rouge > jaune > bleu > damier > vert");
            fl.Children.Add(Kit.Check("Actifs", s.FlagsEnabled, v => { s.FlagsEnabled = v; save(); }));
            fl.Children.Add(Kit.Row("Durée du drapeau vert (s)", Kit.Num(() => s.GreenSeconds, v => s.GreenSeconds = v, save)));
            fl.Children.Add(ColorRow("Jaune", () => s.ColorYellow, v => s.ColorYellow = v, save));
            fl.Children.Add(ColorRow("Bleu", () => s.ColorBlue, v => s.ColorBlue = v, save));
            fl.Children.Add(ColorRow("Vert / départ", () => s.ColorGreen, v => s.ColorGreen = v, save));
            fl.Children.Add(ColorRow("Rouge", () => s.ColorRed, v => s.ColorRed = v, save));
            fl.Children.Add(ColorRow("Damier (blanc)", () => s.ColorWhite, v => s.ColorWhite = v, save));

            var fu = Kit.Section(page, "Alerte carburant / temps (côtés, si aucun drapeau)");
            fu.Children.Add(Kit.Check("Activée", s.FuelEnabled, v => { s.FuelEnabled = v; save(); }));
            fu.Children.Add(Kit.Row("Alerte sous (tours d'essence, 0 = non)", Kit.Num(() => s.FuelAlertLaps, v => s.FuelAlertLaps = v, save)));
            fu.Children.Add(Kit.Row("Alerte sous (% du réservoir, 0 = non)", Kit.Num(() => s.FuelAlertPct, v => s.FuelAlertPct = v, save)));
            fu.Children.Add(Kit.Row("Alerte temps de session restant (s, 0 = non)", Kit.Num(() => s.TimeAlertSeconds, v => s.TimeAlertSeconds = v, save)));
            fu.Children.Add(ColorRow("Couleur", () => s.ColorFuel, v => s.ColorFuel = v, save));

            var su = Kit.Section(page, "Animation de démarrage (arrivée en piste)");
            su.Children.Add(Kit.Check("Activée", s.StartupEnabled, v => { s.StartupEnabled = v; save(); }));
            su.Children.Add(Kit.Row("Durée (s)", Kit.Num(() => s.StartupSeconds, v => s.StartupSeconds = v, save)));
            su.Children.Add(ColorRow("Couleur de la comète", () => s.ColorStartup, v => s.ColorStartup = v, save));

            var br = Kit.Section(page, "Brancher dans SimHub (éditeur de LED)");
            br.Children.Add(Kit.Hint("Méthode : un effet \"couleur fixe\" de 1 LED par LED physique, dont la couleur est liée à la formule ci-dessous (LED 1 → Led01Color, LED 2 → Led02Color...). Détail, alternative par phases et points à vérifier : INTEGRATION_WIND_DASHLEDS.md."));
            br.Children.Add(_formulas);

            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            BuildCustom(); BuildPreview(); _formulas.Text = LedHelp.Formulas(m.Engine.Layout.Total);
            _timer.Interval = TimeSpan.FromMilliseconds(80);
            _timer.Tick += (o, e) => Refresh();
            _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            Loaded += (o, e) => _timer.Start();
        }

        StackPanel ColorRow(string label, Func<string> get, Action<string> set, Action save)
        {
            var sw = new Border { Width = 22, Height = 22, Margin = new Thickness(8, 0, 0, 0) };
            Action paint = () => { Rgb c = Rgb.Parse(get(), Rgb.Black); sw.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)); };
            var tb = new TextBox { Width = 80, Text = get() };
            tb.LostFocus += (o, e) => { Rgb c; if (Rgb.TryParse(tb.Text, out c)) { set(c.ToHex()); save(); } tb.Text = get(); paint(); };
            paint();
            var row = Kit.Row(label, tb, 250); row.Children.Add(sw);
            return row;
        }

        void BuildCustom()
        {
            _customBox.Children.Clear();
            var s = _m.Settings;
            if (!string.Equals(s.PresetName, LedPresets.CustomName, StringComparison.OrdinalIgnoreCase)) return;
            Action rl = () => { s.Sanitize(); _m.Save(); _m.Engine.Rebuild(); BuildPreview(); _formulas.Text = LedHelp.Formulas(_m.Engine.Layout.Total); };
            _customBox.Children.Add(Kit.Text("Tronçons dans l'ordre du câblage (total " + _m.Engine.Layout.Total + " LED, maximum " + LedLayout.MaxLeds + ")"));
            foreach (var seg0 in s.Custom.Segments.ToArray())
            {
                var seg = seg0;
                var side = new ComboBox { Width = 90 }; side.Items.Add("Gauche"); side.Items.Add("Haut"); side.Items.Add("Droite");
                side.SelectedIndex = (int)seg.Side;
                side.SelectionChanged += (o, e) => { if (side.SelectedIndex >= 0) { seg.Side = (Side)side.SelectedIndex; rl(); } };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                row.Children.Add(side);
                row.Children.Add(Kit.Num(() => seg.Count, v => seg.Count = (int)v, rl, 45));
                row.Children.Add(Kit.Check("inversé", seg.Reversed, v => { seg.Reversed = v; rl(); }));
                row.Children.Add(Kit.Btn("Supprimer", () => { s.Custom.Segments.Remove(seg); rl(); BuildCustom(); }));
                _customBox.Children.Add(row);
            }
            _customBox.Children.Add(Kit.Btn("Ajouter un tronçon", () => { s.Custom.Segments.Add(new LedSegment(Side.Top, 4)); rl(); BuildCustom(); }));
        }

        void BuildPreview()
        {
            _preview.Children.Clear();
            var lay = _m.Engine.Layout; _drawn = lay;
            var dots = new Border[lay.Total];
            var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(26, 0, 0, 0) };
            foreach (int idx in lay.Top) { dots[idx] = Kit.Dot(16); top.Children.Add(dots[idx]); }
            var left = new StackPanel(); var right = new StackPanel();
            for (int i = lay.Left.Length - 1; i >= 0; i--) { dots[lay.Left[i]] = Kit.Dot(16); left.Children.Add(dots[lay.Left[i]]); }   // haut de l'ecran en premier
            foreach (int idx in lay.Right) { dots[idx] = Kit.Dot(16); right.Children.Add(dots[idx]); }
            var mid = new StackPanel { Orientation = Orientation.Horizontal };
            mid.Children.Add(left);
            mid.Children.Add(new Border { Width = Math.Max(40, lay.Top.Length * 20 - 4), Height = 8 });
            mid.Children.Add(right);
            _preview.Children.Add(top); _preview.Children.Add(mid);
            _dots = dots;
        }

        void Refresh()
        {
            try
            {
                var e = _m.Engine;
                if (!ReferenceEquals(e.Layout, _drawn)) BuildPreview();
                var o = e.Output;
                for (int i = 0; i < _dots.Length && i < o.Colors.Length; i++)
                {
                    Rgb c = Rgb.Parse(o.Colors[i], Rgb.Black);
                    if (_dots[i] != null) Kit.Paint(_dots[i], c.R, c.G, c.B);
                }
                _info.Text = "Phase : " + o.Phase + "   Shift : " + o.ShiftPercent + " %   " + (o.Active != "" ? "(" + o.Active + ")" : "") + "   LED : " + e.Layout.Total;
            }
            catch (Exception) { }
        }
    }
}
