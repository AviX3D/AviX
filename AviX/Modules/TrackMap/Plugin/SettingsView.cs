// Ecran de reglages construit ENTIEREMENT en code (pas de XAML), au theme commun AviX (Host/Theme*.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Avix.TrackMap.Core;
using Avix.Suite;

namespace Avix.TrackMap
{
    public class SettingsView : UserControl
    {
        readonly AvixTrackMap _plugin;
        readonly PluginSettings _s;
        readonly TextBlock _linkStatus = new TextBlock(), _testResult = new TextBlock(), _trackStatus = new TextBlock(),
            _trackSummary = new TextBlock(), _trackSend = new TextBlock(), _message = new TextBlock();
        readonly Image _preview = new Image();
        readonly DispatcherTimer _timer = new DispatcherTimer();
        readonly StackPanel _classRows = new StackPanel();
        readonly ComboBox _comPorts = new ComboBox();
        bool _building = true;
        AvixStatusPill _pill;
        int _tick;

        public SettingsView(AvixTrackMap plugin)
        {
            _plugin = plugin; _s = plugin.Settings;
            // AviX : theme commun (Host/Theme*.cs). Memes reglages et memes actions qu'avant, presentation refaite.
            AvixTheme.Apply(this, false);
            var root = AvixUi.PageStack();

            _pill = new AvixStatusPill("–", StatusLevel.Neutral);
            root.Children.Add(AvixUi.PageHeader("TRACK ", "MAP", "", null,
                "Écran LED 64 × 64 : le circuit, ta voiture, ton rival et les autres. Le tracé s'apprend tout seul sur un tour propre.", _pill));

            // ------------------------------------------------------------------ Connexion | Apercu
            var cn = new StackPanel();
            var mode = AvixUi.Combo(260, "Automatique (Wi-Fi, découverte)", "Adresse IP manuelle (Wi-Fi)", "Port USB (COM)");
            mode.SelectedIndex = _s.ConnectionMode;
            mode.SelectionChanged += (o, e) => { if (_building) return; _s.ConnectionMode = mode.SelectedIndex; Changed(); };
            cn.Children.Add(LabelRow("Mode", mode));
            cn.Children.Add(TextRow("Adresse IP de l'écran", () => _s.ManualIp, v => _s.ManualIp = v, 160));

            _comPorts.Width = 160;
            FillPorts();
            _comPorts.SelectionChanged += (o, e) =>
            {
                if (_building) return;
                var it = _comPorts.SelectedIndex >= 0 && _comPorts.SelectedIndex < _comPorts.Items.Count ? _comPorts.Items[_comPorts.SelectedIndex] as string : null;
                if (it != null) { _s.ComPort = it; Changed(); }
            };
            var comLine = new StackPanel { Orientation = Orientation.Horizontal };
            comLine.Children.Add(_comPorts);
            var refresh = MakeButton("Actualiser", () => { _building = true; FillPorts(); _building = false; });
            refresh.Margin = new Thickness(8, 0, 0, 0);
            comLine.Children.Add(refresh);
            cn.Children.Add(LabelRow("Port COM", comLine));
            cn.Children.Add(AvixUi.ButtonRow(AvixUi.PrimaryButton("Tester (fait clignoter l'écran)", () => { try { _plugin.Link.RequestTest(); } catch (Exception ex) { _message.Text = "Erreur : " + ex.Message; } })));
            _linkStatus.TextWrapping = TextWrapping.Wrap; _linkStatus.Margin = new Thickness(0, 8, 0, 0); _linkStatus.Foreground = AvixTheme.Brush(AvixTheme.Text);
            cn.Children.Add(_linkStatus);
            _testResult.TextWrapping = TextWrapping.Wrap; _testResult.Foreground = AvixTheme.Brush(AvixTheme.Muted);
            cn.Children.Add(_testResult);
            var cnCard = AvixUi.Card("Connexion", null, cn);

            var pv = new StackPanel();
            _preview.Width = 256; _preview.Height = 256; _preview.HorizontalAlignment = HorizontalAlignment.Left;
            pv.Children.Add(new Border { Child = _preview, Background = Brushes.Black, Width = 272, Height = 272, Padding = new Thickness(8), CornerRadius = new CornerRadius(10), BorderBrush = AvixTheme.Brush(AvixTheme.Border), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left });
            _trackSend.TextWrapping = TextWrapping.Wrap; _trackSend.Margin = new Thickness(0, 8, 0, 0); _trackSend.Foreground = AvixTheme.Brush(AvixTheme.Muted);
            pv.Children.Add(_trackSend);
            var pvCard = AvixUi.Card("Aperçu", "Comme sur l'écran, en direct.", pv);
            root.Children.Add(AvixUi.Columns(cnCard, pvCard, 1.25, 1));

            // ------------------------------------------------------------------ Affichage | Classement et rival
            var af = new StackPanel();
            af.Children.Add(NumberRow("Luminosité maximale (%)", () => _s.BrightnessPercent, v => _s.BrightnessPercent = (int)v));
            var idle = AvixUi.Combo(180, "Horloge", "Logo AVIX", "Éteint");
            idle.SelectedIndex = _s.IdleMode;
            idle.SelectionChanged += (o, e) => { if (_building) return; _s.IdleMode = idle.SelectedIndex; Changed(); };
            af.Children.Add(LabelRow("Veille (sans jeu)", idle));
            af.Children.Add(Check("Afficher le compteur de tours (en bas à gauche)", () => _s.ShowLap, v => _s.ShowLap = v));
            af.Children.Add(Check("Afficher le temps du tour au passage de la ligne (violet = meilleur tour)", () => _s.ShowLapTime, v => _s.ShowLapTime = v));
            var ym = AvixUi.Combo(260, "La zone de l'incident", "Le secteur de l'incident", "Toute la carte");
            ym.SelectedIndex = Math.Max(0, _s.YellowMode);
            ym.SelectionChanged += (o, e) => { if (_building) return; _s.YellowMode = ym.SelectedIndex; Changed(); };
            af.Children.Add(LabelRow("Drapeau jaune : faire clignoter", ym));
            var afCard = AvixUi.Card("Affichage", null, af);

            var rv = new StackPanel();
            var pos = AvixUi.Combo(260, "Général (toutes classes)", "Catégorie (ma classe)", "Alterné (général puis catégorie)");
            pos.SelectedIndex = _s.PosMode;
            pos.SelectionChanged += (o, e) => { if (_building) return; _s.PosMode = pos.SelectedIndex; Changed(); };
            rv.Children.Add(LabelRow("Position affichée", pos));
            rv.Children.Add(TextRow("Alterné : secondes par affichage", () => _s.PosAltSeconds.ToString(), v => { int n; if (int.TryParse(v, out n)) _s.PosAltSeconds = Math.Max(2, Math.Min(30, n)); }, 60));
            var rival = AvixUi.Combo(260, "Voiture devant moi, dans ma classe", "Voiture derrière moi, dans ma classe", "Numéro de voiture choisi", "Aucun rival");
            rival.SelectedIndex = _s.RivalMode;
            rival.SelectionChanged += (o, e) => { if (_building) return; _s.RivalMode = rival.SelectedIndex; Changed(); };
            rv.Children.Add(LabelRow("Choix du rival", rival));
            rv.Children.Add(TextRow("Numéro de voiture", () => _s.RivalNumber, v => _s.RivalNumber = v, 80));
            var rvCard = AvixUi.Card("Classement et rival", "Le rival est le carré magenta qui clignote.", rv);
            root.Children.Add(AvixUi.Columns(afCard, rvCard, 1, 1));

            // ------------------------------------------------------------------ Couleurs (2 colonnes)
            var c1 = new StackPanel(); var c2 = new StackPanel();
            c1.Children.Add(ColorRow("Pilote", () => _s.PlayerColor, v => _s.PlayerColor = v));
            c1.Children.Add(ColorRow("Rival", () => _s.RivalColor, v => _s.RivalColor = v));
            c1.Children.Add(ColorRow("Tracé", () => _s.TrackColor, v => _s.TrackColor = v));
            string[] names = { "Classe 0 (Hypercar)", "Classe 1 (LMP2)", "Classe 2 (LMGT3 / GT3)", "Classe 3 (GTE)", "Classe 4 (GT4)", "Classe 5 (autre)", "Classe 6", "Classe 7" };
            for (int i = 0; i < 8; i++)
            {
                int k = i;
                (k < 3 ? c1 : c2).Children.Add(ColorRow(names[k], () => _s.ClassColors[k], v => _s.ClassColors[k] = v));
            }
            root.Children.Add(AvixUi.Card("Couleurs", "Clique sur le témoin pour le nuancier, ou tape #RRGGBB.", AvixUi.Columns(c1, c2, 1, 1)));

            // ------------------------------------------------------------------ Trace
            var tr = new StackPanel();
            _trackStatus.TextWrapping = TextWrapping.Wrap; _trackStatus.FontFamily = AvixTheme.LabelFont; _trackStatus.FontWeight = FontWeights.Bold; _trackStatus.FontSize = 15; _trackStatus.Foreground = AvixTheme.Brush(AvixTheme.Text);
            _trackSummary.TextWrapping = TextWrapping.Wrap; _trackSummary.Foreground = AvixTheme.Brush(AvixTheme.Muted); _trackSummary.Margin = new Thickness(0, 4, 0, 0);
            tr.Children.Add(_trackStatus); tr.Children.Add(_trackSummary);
            tr.Children.Add(Check("Apprendre automatiquement le tracé quand il manque", () => _s.AutoLearn, v => _s.AutoLearn = v));
            tr.Children.Add(AvixUi.ButtonRow(
                MakeButton("Réapprendre", () => _message.Text = _plugin.Engine.Relearn()),
                MakeButton("Annuler l'apprentissage", () => _message.Text = _plugin.Engine.CancelLearning()),
                MakeButton("Rotation 90°", () => { var t = _plugin.Engine.CurrentTrack; _message.Text = t == null ? "Aucun tracé." : _plugin.Engine.SetOrientation(t.QuarterTurns + 1, t.Mirror); }),
                MakeButton("Miroir", () => { var t = _plugin.Engine.CurrentTrack; _message.Text = t == null ? "Aucun tracé." : _plugin.Engine.SetOrientation(t.QuarterTurns, !t.Mirror); })));
            tr.Children.Add(AvixUi.ButtonRow(
                MakeButton("Importer…", () =>
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Trace AVIX Track Map (*.json)|*.json", Title = "Importer un trace" };
                    if (dlg.ShowDialog() == true) _message.Text = _plugin.Engine.ImportTrack(dlg.FileName);
                }),
                MakeButton("Exporter…", () =>
                {
                    var t = _plugin.Engine.CurrentTrack;
                    var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Trace AVIX Track Map (*.json)|*.json", FileName = t == null ? "trace.json" : TrackStore.FileName(t.Game, t.Circuit, t.Layout), Title = "Exporter le trace" };
                    if (dlg.ShowDialog() == true) _message.Text = _plugin.Engine.ExportTrack(dlg.FileName);
                }),
                MakeButton("Supprimer ce tracé", () => _message.Text = _plugin.Engine.DeleteTrack())));
            _message.TextWrapping = TextWrapping.Wrap; _message.Margin = new Thickness(0, 8, 0, 0); _message.Foreground = AvixTheme.Brush(AvixTheme.Accent);
            tr.Children.Add(_message);
            root.Children.Add(AvixUi.Card("Tracé du circuit", null, tr));

            // ------------------------------------------------------------------ Table des classes
            var ct = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var h1 = AvixUi.Label("Nom dans le jeu"); h1.Width = 158; head.Children.Add(h1);
            var h2 = AvixUi.Label("Index"); h2.Width = 48; head.Children.Add(h2);
            var h3 = AvixUi.Label("Libellé"); h3.Width = 68; head.Children.Add(h3);
            ct.Children.Add(head);
            ct.Children.Add(_classRows);
            ct.Children.Add(AvixUi.ButtonRow(
                MakeButton("Ajouter une ligne", () => { _s.ClassTable.Add(new ClassEntry("nouvelle", 5, "")); RebuildClassRows(); Changed(); }),
                MakeButton("Valeurs par défaut", () => { _s.ClassTable = ClassMapper.DefaultTable(); RebuildClassRows(); Changed(); })));
            RebuildClassRows();
            root.Children.Add(AvixUi.Card("Table des classes",
                "Le nom de classe donné par le jeu est comparé (sans majuscules, par morceau de texte) à la colonne de gauche ; la première ligne qui correspond gagne. " +
                "Index = numéro de couleur 0 à 7 ci-dessus. Libellé = 4 caractères maximum affichés sur l'écran.", ct));
            root.Children.Add(AvixUi.Footer());

            Content = AvixUi.Page(root);
            _building = false;

            _timer.Interval = TimeSpan.FromMilliseconds(250);
            _timer.Tick += (o, e) => Refresh();
            _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            Loaded += (o, e) => _timer.Start();   // AviX : onglet re-affiche -> on reprend le rafraichissement
            Refresh();
        }

        void Changed() { try { _plugin.ApplyAndSave(); } catch (Exception ex) { _message.Text = "Erreur : " + ex.Message; } }

        void FillPorts()
        {
            _comPorts.Items.Clear();
            int sel = -1; int i = 0;
            try
            {
                foreach (string p in SerialPort.GetPortNames())
                {
                    _comPorts.Items.Add(p);
                    if (string.Equals(p, _s.ComPort, StringComparison.OrdinalIgnoreCase)) sel = i;
                    i++;
                }
            }
            catch (Exception) { }
            if (sel < 0 && !string.IsNullOrEmpty(_s.ComPort)) { _comPorts.Items.Add(_s.ComPort); sel = i; }
            _comPorts.SelectedIndex = sel;
        }

        void Refresh()
        {
            try
            {
                var st = _plugin.Link.GetStatus();
                _linkStatus.Text = "État : " + st.Text + (st.State == LinkState.Connected ? "  [" + st.TransportName + "]" : "");
                _pill.Set(st.State == LinkState.Connected ? "Connecté · " + st.TransportName : st.Text,
                    st.State == LinkState.Connected ? StatusLevel.Ok : (st.State == LinkState.Searching ? StatusLevel.Warn : StatusLevel.Neutral));
                _testResult.Text = st.TestResult;
                _trackStatus.Text = "Circuit : " + _plugin.Engine.ContextText + " - " + _plugin.Engine.StatusText;
                _trackSummary.Text = _plugin.Engine.TrackSummary;
                _trackSend.Text = st.State == LinkState.Connected ? "Écran : " + (string.IsNullOrEmpty(st.TrackText) ? "-" : st.TrackText) : "";
                if ((_tick++ % 2) == 0) DrawPreview();
            }
            catch (Exception) { /* l'ecran ne doit jamais faire planter SimHub */ }
        }

        void DrawPreview()
        {
            var pv = _plugin.Engine.GetPreview();
            var t = _plugin.Engine.CurrentTrack;
            byte[] small = PreviewRenderer.Render(pv, _s, t == null ? 21845 : t.S1End, t == null ? 43690 : t.S2End);
            const int k = 4, n = PreviewRenderer.Size * k;
            var big = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    Buffer.BlockCopy(small, ((y / k) * PreviewRenderer.Size + (x / k)) * 4, big, (y * n + x) * 4, 4);
            _preview.Source = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, big, n * 4);
        }

        // ------------------------------------------------------------ table des classes

        void RebuildClassRows()
        {
            _classRows.Children.Clear();
            for (int i = 0; i < _s.ClassTable.Count; i++)
            {
                var e = _s.ClassTable[i];
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                var m = new TextBox { Width = 150, Text = e.Match };
                m.LostFocus += (o, a) => { e.Match = (m.Text ?? "").Trim(); Changed(); };
                var ix = new TextBox { Width = 40, Text = e.Index.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(8, 0, 0, 0) };
                ix.LostFocus += (o, a) => { int v; if (int.TryParse((ix.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) e.Index = Math.Max(0, Math.Min(7, v)); ix.Text = e.Index.ToString(CultureInfo.InvariantCulture); Changed(); };
                var lb = new TextBox { Width = 60, Text = e.Label, Margin = new Thickness(8, 0, 0, 0) };
                lb.LostFocus += (o, a) => { e.Label = ClassMapper.CleanLabel(lb.Text); lb.Text = e.Label; Changed(); };
                var del = MakeButton("Supprimer", () => { _s.ClassTable.Remove(e); RebuildClassRows(); Changed(); });
                del.Margin = new Thickness(8, 0, 0, 0); del.Padding = new Thickness(12, 4, 12, 4);
                row.Children.Add(m); row.Children.Add(ix); row.Children.Add(lb); row.Children.Add(del);
                _classRows.Children.Add(row);
            }
        }

        // ------------------------------------------------------------ petits constructeurs d'UI (theme commun AviX)

        static UIElement LabelRow(string label, UIElement ctl)
        {
            return AvixUi.FieldRow(label, ctl, 190);
        }

        Button MakeButton(string text, Action a)
        {
            return AvixUi.SecondaryButton(text, () => { try { a(); } catch (Exception ex) { _message.Text = "Erreur : " + ex.Message; } });
        }

        CheckBox Check(string text, Func<bool> get, Action<bool> set)
        {
            var c = new CheckBox { Content = text, Margin = new Thickness(0, 6, 0, 4) };
            c.IsChecked = get();
            c.Click += (o, e) => { set(c.IsChecked == true); Changed(); };
            return c;
        }

        UIElement NumberRow(string label, Func<int> get, Action<double> set)
        {
            var tb = AvixUi.TextField(get().ToString(CultureInfo.InvariantCulture), 80);
            tb.LostFocus += (o, e) =>
            {
                double v; string t = (tb.Text ?? "").Trim().Replace(',', '.');
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) set(v);
                Changed();
                tb.Text = get().ToString(CultureInfo.InvariantCulture);
            };
            return LabelRow(label, tb);
        }

        UIElement TextRow(string label, Func<string> get, Action<string> set, double width)
        {
            var tb = AvixUi.TextField(get(), width);
            tb.LostFocus += (o, e) => { set((tb.Text ?? "").Trim()); Changed(); };
            return LabelRow(label, tb);
        }

        UIElement ColorRow(string label, Func<string> get, Action<string> set)
        {
            // meme validation qu'avant (Rgb.TryParse puis ToHex), en quittant le champ ou en cliquant une couleur du nuancier
            var field = new AvixColorField(get, text =>
            {
                Rgb c;
                if (!Rgb.TryParse(text, out c)) return false;
                set(c.ToHex()); Changed();
                return true;
            });
            return AvixUi.FieldRow(label, field, 170);
        }
    }
}
