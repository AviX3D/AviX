// Ecran de reglages construit ENTIEREMENT en code (pas de XAML), au theme commun AviX (Host/Theme*.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avix.BrakeCoach.Core;
using Avix.Suite;

namespace Avix.BrakeCoach
{
    public class SettingsView : UserControl
    {
        readonly AvixBrakeCoach _plugin;
        readonly TextBlock _status = new TextBlock();
        readonly TextBlock _info = new TextBlock();
        readonly TextBlock _message = new TextBlock();
        readonly Border[] _leds = new Border[LedMapper.LedCount];
        readonly List<Action> _refreshers = new List<Action>();
        readonly DispatcherTimer _timer = new DispatcherTimer();
        AvixStatusPill _pill;

        public SettingsView(AvixBrakeCoach plugin)
        {
            _plugin = plugin;
            var s = plugin.Settings;
            // AviX : theme commun (Host/Theme*.cs). Memes reglages et memes actions qu'avant, presentation refaite.
            AvixTheme.Apply(this, false);
            var root = AvixUi.PageStack();

            _pill = new AvixStatusPill("–", StatusLevel.Neutral);
            root.Children.Add(AvixUi.PageHeader("BRAKE ", "COACH", "", null,
                "Compare ton point de freinage à celui de ta meilleure référence, sur 10 LED.", _pill));

            var enabled = AvixUi.Toggle(s.Enabled, v => { s.Enabled = v; plugin.SaveSettings(); });
            _refreshers.Add(() => { bool v = plugin.Settings.Enabled; if (enabled.IsOn != v) enabled.IsOn = v; });
            var leds = AvixUi.Body("Couleurs des 10 LED : AvixBrakeCoach.Led01Color … Led10Color (et AviX.BrakeCoach.Led01Color … selon le réglage de l'onglet Général).", true);
            leds.FontSize = 12; leds.Margin = new Thickness(58, 6, 0, 0);
            var en = new StackPanel();
            en.Children.Add(AvixUi.ToggleRow(enabled, "Activer le coach", "Allume la barre avant chaque point de freinage de ta référence.", null));
            en.Children.Add(leds);
            root.Children.Add(AvixUi.Card(en));

            // ---------------- apercu en direct
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            for (int i = 0; i < _leds.Length; i++)
            {
                _leds[i] = new Border
                {
                    Width = 34, Height = 34, Margin = new Thickness(0, 0, 8, 0), CornerRadius = new CornerRadius(17), Background = Brushes.Black,
                    BorderBrush = AvixTheme.Brush(AvixTheme.Border), BorderThickness = new Thickness(1.5)
                };
                bar.Children.Add(_leds[i]);
            }
            root.Children.Add(AvixUi.Card("Aperçu de la barre", "En direct, comme sur tes LED.", bar));

            // ---------------- reglages | couleurs
            var reg = new StackPanel();
            reg.Children.Add(NumberRow("Seuil de freinage (%)", () => s.BrakeThresholdPct, v => s.BrakeThresholdPct = v));
            reg.Children.Add(NumberRow("Fenêtre d'anticipation (s)", () => s.WindowSeconds, v => s.WindowSeconds = v));
            reg.Children.Add(NumberRow("Tolérance (± m)", () => s.ToleranceMeters, v => s.ToleranceMeters = v));
            reg.Children.Add(NumberRow("Durée du rouge au point (s)", () => s.BrakeNowSeconds, v => s.BrakeNowSeconds = v));
            reg.Children.Add(NumberRow("Durée du flash de retour (s)", () => s.FlashSeconds, v => s.FlashSeconds = v));
            var valid = new CheckBox { Content = "N'enregistrer que les tours valides", Margin = new Thickness(0, 10, 0, 0) };
            valid.IsChecked = s.RequireValidLap;
            valid.Click += (o, e) => { s.RequireValidLap = valid.IsChecked == true; plugin.SaveSettings(); };
            reg.Children.Add(valid);
            var regCard = AvixUi.Card("Réglages", "Validés quand tu quittes la case.", reg);

            var col = new StackPanel();
            col.Children.Add(ColorRow("Barre : début du dégradé", () => s.ColorApproachStart, v => s.ColorApproachStart = v));
            col.Children.Add(ColorRow("Barre : fin du dégradé", () => s.ColorApproachEnd, v => s.ColorApproachEnd = v));
            col.Children.Add(ColorRow("Point de freinage", () => s.ColorBrake, v => s.ColorBrake = v));
            col.Children.Add(ColorRow("Flash : trop tôt", () => s.ColorEarly, v => s.ColorEarly = v));
            col.Children.Add(ColorRow("Flash : bon", () => s.ColorGood, v => s.ColorGood = v));
            col.Children.Add(ColorRow("Flash : trop tard", () => s.ColorLate, v => s.ColorLate = v));
            var colCard = AvixUi.Card("Couleurs", "Clique sur le témoin pour le nuancier, ou tape #RRGGBB.", col);
            root.Children.Add(AvixUi.Columns(regCard, colCard, 1, 1));

            // ---------------- reference
            var refp = new StackPanel();
            _status.TextWrapping = TextWrapping.Wrap; _status.FontFamily = AvixTheme.LabelFont; _status.FontWeight = FontWeights.Bold; _status.FontSize = 15;
            _status.Foreground = AvixTheme.Brush(AvixTheme.Text);
            refp.Children.Add(_status);
            _info.TextWrapping = TextWrapping.Wrap; _info.Foreground = AvixTheme.Brush(AvixTheme.Muted); _info.LineHeight = 19; _info.Margin = new Thickness(0, 6, 0, 0);
            refp.Children.Add(_info);
            refp.Children.Add(AvixUi.ButtonRow(
                MakeButton("Réinitialiser la référence", () =>
                {
                    _plugin.ResetReference(); _message.Text = "Référence réinitialisée : fais un tour propre pour en créer une nouvelle.";
                }),
                MakeButton("Importer…", () =>
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Reference Brake Coach (*.json)|*.json", Title = "Importer une reference" };
                    if (dlg.ShowDialog() == true) _message.Text = _plugin.ImportReference(dlg.FileName);
                }),
                MakeButton("Exporter…", () =>
                {
                    var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Reference Brake Coach (*.json)|*.json", FileName = "brakecoach-reference.json", Title = "Exporter la reference" };
                    if (dlg.ShowDialog() == true) _message.Text = _plugin.ExportReference(dlg.FileName);
                })));
            _message.TextWrapping = TextWrapping.Wrap; _message.Margin = new Thickness(0, 8, 0, 0);
            _message.Foreground = AvixTheme.Brush(AvixTheme.Accent);
            refp.Children.Add(_message);
            root.Children.Add(AvixUi.Card("Référence", "Ton meilleur tour propre sert de référence ; elle se crée toute seule.", refp));
            root.Children.Add(AvixUi.Footer());

            Content = AvixUi.Page(root);

            _timer.Interval = TimeSpan.FromMilliseconds(100);
            _timer.Tick += (o, e) => Refresh();
            _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            Loaded += (o, e) => _timer.Start();   // AviX : onglet re-affiche -> on reprend le rafraichissement
            Refresh();
        }

        void Refresh()
        {
            try
            {
                var o = _plugin.Engine.Output;
                _status.Text = "État : " + o.Status + (o.ReferenceLoaded ? "" : "");
                _pill.Set(o.Status, !_plugin.Settings.Enabled ? StatusLevel.Neutral : (o.ReferenceLoaded ? StatusLevel.Ok : StatusLevel.Warn));
                _info.Text = (o.ReferenceLoaded
                    ? "Référence chargée : oui · " + o.PointCount + " points de freinage · tour de référence " + Fmt.Inv(o.ReferenceLapTime, "0.000") + " s"
                    : "Référence chargée : non")
                    + "\nDernier résultat : " + (o.LastResult.HasValue ? (o.LastResult.Value < 0 ? "trop tôt" : (o.LastResult.Value > 0 ? "trop tard" : "bon")) + " (" + Fmt.Inv(o.LastErrorMeters ?? 0, "+0.0;-0.0;0.0") + " m)" : "-")
                    + (string.IsNullOrEmpty(_plugin.StatusMessage) ? "" : "\n" + _plugin.StatusMessage);
                for (int i = 0; i < _leds.Length; i++)
                {
                    Rgb c = Rgb.Parse(o.Leds[i], new Rgb(0, 0, 0));
                    _leds[i].Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                }
                foreach (var r in _refreshers) r();
            }
            catch (Exception) { /* l'ecran ne doit jamais faire planter SimHub */ }
        }

        // ------------------------------------------------------------ petits constructeurs d'UI (theme commun AviX)

        Button MakeButton(string text, Action a)
        {
            return AvixUi.SecondaryButton(text, () => { try { a(); } catch (Exception ex) { _message.Text = "Erreur : " + ex.Message; } });
        }

        UIElement NumberRow(string label, Func<double> get, Action<double> set)
        {
            var tb = AvixUi.TextField(Fmt.Inv(get()), 90);
            tb.LostFocus += (o, e) =>
            {
                double v;
                string t = (tb.Text ?? "").Trim().Replace(',', '.');
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { set(v); _plugin.Settings.Sanitize(); _plugin.SaveSettings(); }
                tb.Text = Fmt.Inv(get());
            };
            return AvixUi.FieldRow(label, tb, 220);
        }

        UIElement ColorRow(string label, Func<string> get, Action<string> set)
        {
            // meme validation qu'avant (Rgb.TryParse puis ToHex), en quittant le champ ou en cliquant une couleur du nuancier
            var field = new AvixColorField(get, text =>
            {
                Rgb c;
                if (!Rgb.TryParse(text, out c)) return false;
                set(c.ToHex()); _plugin.SaveSettings();
                return true;
            });
            return AvixUi.FieldRow(label, field, 200);
        }
    }
}
