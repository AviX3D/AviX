// Page de reglages de la suite, construite ENTIEREMENT en code (pas de XAML), au theme commun avix3d.com (Host/Theme*.cs) :
// une barre d'onglets (logo AVIX + un onglet par module, avec un point d'etat) et la page de l'onglet choisi.
// Onglet "General" : logo en grand, version, liste des modules (interrupteur + etat), noms des proprietes, anciens reglages.
// L'onglet d'un module affiche SA page (construite a la demande) quand le module est en marche.
// Les styles implicites du theme (boutons, cases, champs, listes, tableaux) sont fusionnes ICI, une seule fois :
// toutes les pages de modules en heritent.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Avix.Suite
{
    public class SuiteSettingsView : UserControl
    {
        sealed class Tab
        {
            public ModuleHost Host;            // null = onglet General
            public Border Button;
            public TextBlock Text;
            public Border Underline;
            public Border Dot;
            public object Content;             // page construite (null = a construire)
        }

        readonly AviX _suite;
        readonly List<Tab> _tabs = new List<Tab>();
        readonly ContentControl _host = new ContentControl();
        Tab _selected;

        readonly Dictionary<ModuleHost, AvixStatusPill> _statusOf = new Dictionary<ModuleHost, AvixStatusPill>();
        readonly Dictionary<ModuleHost, AvixToggle> _toggleOf = new Dictionary<ModuleHost, AvixToggle>();
        readonly TextBlock _message = new TextBlock();
        readonly TextBlock _namingStatus = new TextBlock();
        readonly StackPanel _migrationLines = new StackPanel();
        readonly Border _legacyCard = new Border();
        readonly TextBlock _legacyText = new TextBlock();
        readonly DispatcherTimer _timer = new DispatcherTimer();

        public SuiteSettingsView(AviX suite)
        {
            _suite = suite;
            AvixTheme.Apply(this, true);

            var root = new Grid { Background = AvixTheme.Brush(AvixTheme.Bg) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.Children.Add(BuildTabBar());
            Grid.SetRow(_host, 1);
            root.Children.Add(_host);
            Content = root;

            Select(_tabs[0]);

            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (o, e) => RefreshStatus();
            Loaded += (o, e) => { _timer.Start(); RefreshStatus(); };
            Unloaded += (o, e) => _timer.Stop();
            RefreshStatus();
        }

        // ------------------------------------------------------------------ barre d'onglets
        UIElement BuildTabBar()
        {
            var bar = new Border
            {
                Background = AvixTheme.Brush(AvixTheme.Surface), BorderBrush = AvixTheme.Brush(AvixTheme.Border),
                BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 0, 20, 0)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var logo = AvixTheme.Logo;
            if (logo != null)
            {
                var img = new Image { Source = logo, Height = 30, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 20, 8) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                g.Children.Add(img);
            }
            var tabs = new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom };
            tabs.Children.Add(MakeTab(null, "Général"));
            foreach (var h in _suite.Hosts) tabs.Children.Add(MakeTab(h, h.Module.IsPlaceholder ? h.Module.Title + " (bientôt)" : h.Module.Title));
            Grid.SetColumn(tabs, 1);
            g.Children.Add(tabs);
            bar.Child = g;
            return bar;
        }

        UIElement MakeTab(ModuleHost h, string title)
        {
            var t = new Tab { Host = h };
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 10) };
            if (h != null)
            {
                t.Dot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center, Background = AvixTheme.Brush(AvixTheme.Faint) };
                line.Children.Add(t.Dot);
            }
            t.Text = new TextBlock { Text = title.ToUpperInvariant(), FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 15, Foreground = AvixTheme.Brush(AvixTheme.Muted), VerticalAlignment = VerticalAlignment.Center };
            line.Children.Add(t.Text);
            var col = new StackPanel();
            col.Children.Add(line);
            t.Underline = new Border { Height = 3, CornerRadius = new CornerRadius(2), Background = Brushes.Transparent };
            col.Children.Add(t.Underline);
            t.Button = new Border { Child = col, Padding = new Thickness(12, 0, 12, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            t.Button.MouseEnter += (o, e) => { if (t != _selected) t.Text.Foreground = AvixTheme.Brush(AvixTheme.Text); };
            t.Button.MouseLeave += (o, e) => { if (t != _selected) t.Text.Foreground = AvixTheme.Brush(AvixTheme.Muted); };
            t.Button.MouseLeftButtonUp += (o, e) => Select(t);
            _tabs.Add(t);
            return t.Button;
        }

        void Select(Tab t)
        {
            _selected = t;
            foreach (var x in _tabs)
            {
                bool on = x == t;
                x.Text.Foreground = AvixTheme.Brush(on ? AvixTheme.Text : AvixTheme.Muted);
                x.Underline.Background = on ? (Brush)AvixTheme.Brush(AvixTheme.Accent) : Brushes.Transparent;
            }
            if (t.Content == null)
            {
                try { t.Content = t.Host == null ? BuildGeneral() : BuildModuleTab(t.Host); }
                catch (Exception ex)
                {
                    SuiteLog.Error("page " + (t.Host == null ? "General" : t.Host.Module.Title) + " : " + ex);
                    t.Content = Info(t.Host == null ? "Général" : t.Host.Module.Title, "Cette page n'a pas pu s'afficher : " + ex.Message, StatusLevel.Error, null);
                }
            }
            _host.Content = t.Content;   // la page precedente est retiree de l'arbre (Unloaded), la nouvelle y entre (Loaded)
        }

        Tab TabOf(ModuleHost h)
        {
            foreach (var t in _tabs) if (t.Host == h) return t;
            return null;
        }

        // ------------------------------------------------------------------ onglets des modules (construits a la demande)
        object BuildModuleTab(ModuleHost h)
        {
            if (h.Module.IsPlaceholder || h.State == ModuleState.Running)
            {
                try { return h.Module.CreateSettingsView(); }
                catch (Exception ex)
                {
                    SuiteLog.Error(h.Module.Title + " : page de reglages : " + ex);
                    return Info(h.Module.Title, "La page de ce module n'a pas pu s'afficher : " + ex.Message + "\nLes autres modules ne sont pas touchés.", StatusLevel.Error, null);
                }
            }
            var host = h;
            UIElement action = h.State == ModuleState.Stopped
                ? AvixUi.PrimaryButton("Activer ce module", () => { Say(_suite.SetModuleEnabled(host, true)); ResetTab(host); RefreshStatus(); })
                : null;
            var level = h.State == ModuleState.Faulted || h.State == ModuleState.BlockedByLegacy ? StatusLevel.Error : StatusLevel.Neutral;
            return Info(h.Module.Title, h.Module.Description + "\n\nActive ce module ici ou dans l'onglet « Général » pour voir ses réglages.", level, action, h.StatusText);
        }

        /// <summary>Apres activation / desactivation : la page du module sera reconstruite.</summary>
        void ResetTab(ModuleHost h)
        {
            var t = TabOf(h);
            if (t == null) return;
            t.Content = null;
            if (t == _selected) Select(t);
        }

        // ------------------------------------------------------------------ onglet General
        UIElement BuildGeneral()
        {
            var root = AvixUi.PageStack();
            root.Children.Add(AvixUi.LogoHeader("AviX", "Tous tes produits AVIX 3D dans un seul plugin SimHub.", AviX.Version, null));

            // ancien plugin encore installe (carte rouge)
            _legacyText.TextWrapping = TextWrapping.Wrap;
            _legacyText.Foreground = AvixTheme.Brush(AvixTheme.Text);
            _legacyText.LineHeight = 19;
            var lp = new StackPanel();
            var lt = AvixUi.Title("Ancien plugin détecté", 15);
            lt.Foreground = AvixTheme.Brush(AvixTheme.Error);
            lp.Children.Add(lt);
            lp.Children.Add(new Border { Width = 34, Height = 3, CornerRadius = new CornerRadius(3), Background = AvixTheme.Brush(AvixTheme.Error), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) });
            lp.Children.Add(_legacyText);
            var ignore = new CheckBox { Content = "Démarrer quand même les modules (déconseillé : propriétés en double, port USB ouvert deux fois)", IsChecked = _suite.General.IgnoreLegacyPlugins, Margin = new Thickness(0, 12, 0, 0) };
            ignore.Click += (o, e) => { Say(_suite.SetIgnoreLegacy(ignore.IsChecked == true)); RefreshAllTabs(); };
            lp.Children.Add(ignore);
            _legacyCard.Child = lp;
            _legacyCard.Background = AvixTheme.Brush(Color.FromRgb(0x1A, 0x10, 0x10));
            _legacyCard.BorderBrush = AvixTheme.Brush(AvixTheme.Error, 170);
            _legacyCard.BorderThickness = new Thickness(1);
            _legacyCard.CornerRadius = new CornerRadius(14);
            _legacyCard.Padding = new Thickness(20, 18, 20, 20);
            _legacyCard.Margin = new Thickness(0, 0, 0, AvixUi.Gap);
            root.Children.Add(_legacyCard);
            root.Children.Add(BuildUpdateCard());

            // modules
            var mods = new StackPanel();
            bool first = true;
            foreach (var h in _suite.Hosts)
            {
                var host = h;
                if (!first) mods.Children.Add(new Border { Height = 1, Background = AvixTheme.Brush(AvixTheme.Border), Margin = new Thickness(0, 6, 0, 6) });
                first = false;
                var toggle = AvixUi.Toggle(_suite.IsEnabled(host.Module), v => { Say(_suite.SetModuleEnabled(host, v)); ResetTab(host); RefreshStatus(); });
                toggle.SetAvailable(!host.Module.IsPlaceholder);
                _toggleOf[host] = toggle;
                var pill = new AvixStatusPill(host.StatusText, StatusLevel.Neutral);
                _statusOf[host] = pill;
                mods.Children.Add(AvixUi.ToggleRow(toggle, host.Module.Title, host.Module.Description, pill));
            }
            _message.TextWrapping = TextWrapping.Wrap;
            _message.Foreground = AvixTheme.Brush(AvixTheme.Accent);
            _message.FontFamily = AvixTheme.LabelFont;
            _message.FontWeight = FontWeights.Bold;
            _message.FontSize = 14;
            _message.Margin = new Thickness(0, 10, 0, 0);
            mods.Children.Add(_message);
            root.Children.Add(AvixUi.Card("Modules", "Un module désactivé ne fait rien : pas de port USB ouvert, pas de thread, pas de calcul. Le changement s'applique tout de suite.", mods));

            // noms des proprietes
            var noms = new StackPanel();
            var mode = AvixUi.Combo(double.NaN,
                "Les deux : anciens noms + nouveaux noms (conseillé)",
                "Anciens noms seulement (AvixButtonBoxPlugin.…, AvixBrakeCoach.…, AvixTrackMap.…, AvixLmuDashPlugin.…)",
                "Nouveaux noms seulement (AviX.…)");
            mode.HorizontalAlignment = HorizontalAlignment.Stretch;
            mode.SelectedIndex = (int)_suite.General.Naming;
            mode.SelectionChanged += (o, e) =>
            {
                if (mode.SelectedIndex < 0) return;
                _suite.SetNaming((PropertyNaming)mode.SelectedIndex);
                Say("Choix enregistré : redémarre SimHub pour l'appliquer.");
                e.Handled = true;
            };
            noms.Children.Add(mode);
            _namingStatus.TextWrapping = TextWrapping.Wrap;
            _namingStatus.FontSize = 13;
            _namingStatus.Margin = new Thickness(0, 10, 0, 0);
            noms.Children.Add(_namingStatus);
            var corr = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            corr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            corr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[,] map =
            {
                { "AvixButtonBoxPlugin.X", "AviX.ButtonBox.X" },
                { "AvixBrakeCoach.X", "AviX.BrakeCoach.X" },
                { "AvixTrackMap.X", "AviX.TrackMap.X" },
                { "AvixLmuDashPlugin.X", "AviX.LmuDashSwitcher.X" },
            };
            for (int i = 0; i < map.GetLength(0); i++)
            {
                corr.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var a = new TextBlock { Text = map[i, 0], FontFamily = AvixTheme.MonoFont, FontSize = 12, Foreground = AvixTheme.Brush(AvixTheme.Muted), Margin = new Thickness(0, 2, 12, 2) };
                var b = new TextBlock { Text = "→  " + map[i, 1], FontFamily = AvixTheme.MonoFont, FontSize = 12, Foreground = AvixTheme.Brush(AvixTheme.Text), Margin = new Thickness(0, 2, 0, 2) };
                Grid.SetRow(a, i); Grid.SetRow(b, i); Grid.SetColumn(b, 1);
                corr.Children.Add(a); corr.Children.Add(b);
            }
            noms.Children.Add(corr);
            var more = AvixUi.Body("Wind et LED Dash sont nouveaux : ils n'ont que les noms AviX.Wind.… et AviX.DashLeds.…  Table complète et script de mise à jour des profils : GUIDE.md, section 6.", true);
            more.FontSize = 12; more.Margin = new Thickness(0, 10, 0, 0);
            noms.Children.Add(more);
            var namesCard = AvixUi.Card("Noms des propriétés", "Tes profils LED et dashboards utilisent les anciens noms : garde « Les deux » tant qu'ils ne sont pas mis à jour.", noms);

            // anciens reglages
            var mig = new StackPanel();
            mig.Children.Add(_migrationLines);
            mig.Children.Add(AvixUi.ButtonRow(
                AvixUi.SecondaryButton("Reprendre à nouveau les anciens réglages", () =>
                {
                    var r = MessageBox.Show("Les réglages actuels des modules en marche seront remplacés par ceux des anciens plugins (s'ils existent). Continuer ?",
                        "AviX", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (r != MessageBoxResult.Yes) return;
                    Say(_suite.ReimportLegacySettings());
                    RefreshAllTabs();
                }),
                AvixUi.SecondaryButton("Ouvrir le dossier des réglages", () =>
                {
                    string d = LegacySupport.CommonFolder;
                    if (!Directory.Exists(d)) d = LegacySupport.SimHubFolder;
                    Process.Start("explorer.exe", "\"" + d + "\"");
                })));
            var migCard = AvixUi.Card("Anciens réglages", "Au premier lancement, la suite reprend les réglages des anciens plugins. Les anciens fichiers ne sont pas modifiés.", mig);

            root.Children.Add(AvixUi.Columns(namesCard, migCard, 1, 1));
            root.Children.Add(AvixUi.Footer());
            return AvixUi.Page(root);
        }

        // ------------------------------------------------------------------ mises a jour (GitHub)
        readonly TextBlock _updText = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly TextBlock _updNotes = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly Border _updCard = new Border();
        Button _updDownload;
        DateTime _updShown = DateTime.MinValue;

        UIElement BuildUpdateCard()
        {
            _updText.Foreground = AvixTheme.Brush(AvixTheme.Text);
            _updText.FontFamily = AvixTheme.BodyFont;
            _updText.FontSize = 14;
            _updNotes.Foreground = AvixTheme.Brush(AvixTheme.Muted);
            _updNotes.FontFamily = AvixTheme.BodyFont;
            _updNotes.Margin = new Thickness(0, 8, 0, 0);
            var sp = new StackPanel();
            sp.Children.Add(_updText);
            sp.Children.Add(_updNotes);
            _updDownload = AvixUi.PrimaryButton("Télécharger la nouvelle version", () => Open(UpdateChecker.Last.DownloadUrl != "" ? UpdateChecker.Last.DownloadUrl : UpdateChecker.Last.Url));
            var check = new CheckBox { Content = "Vérifier les mises à jour au démarrage de SimHub", IsChecked = _suite.General.CheckUpdates, Margin = new Thickness(0, 12, 0, 0) };
            check.Click += (o, e) => { _suite.General.CheckUpdates = check.IsChecked == true; _suite.SaveGeneral(); };
            sp.Children.Add(AvixUi.ButtonRow(_updDownload,
                AvixUi.SecondaryButton("Vérifier maintenant", () => { UpdateChecker.CheckAsync(AviX.Version); _updText.Text = "Vérification en cours…"; }),
                AvixUi.SecondaryButton("Page des versions (GitHub)", () => Open(UpdateChecker.ReleasesPage))));
            sp.Children.Add(check);
            var card = AvixUi.Card("Mises à jour", "Version installée : v" + AviX.Version + ". Les nouvelles versions sont publiées sur github.com/" + UpdateChecker.Repo + ".", sp);
            _updCard.Child = card;
            RefreshUpdate();
            return _updCard;
        }

        static void Open(string url)
        {
            try { if (!string.IsNullOrEmpty(url)) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { }
        }

        void RefreshUpdate()
        {
            var u = UpdateChecker.Last;
            if (u.When == _updShown && _updText.Text != "") return;
            _updShown = u.When;
            if (!u.Checked) { _updText.Text = _suite.General.CheckUpdates ? "Vérification en cours…" : "Vérification automatique désactivée."; _updNotes.Text = ""; }
            else if (u.Error != "") { _updText.Text = "Impossible de vérifier : " + u.Error + "."; _updNotes.Text = ""; }
            else if (u.Available)
            {
                _updText.Text = "Nouvelle version disponible : v" + u.Latest + "  (tu as la v" + AviX.Version + "). Télécharge-la, ferme SimHub, puis lance « Installer dans SimHub.bat ».";
                _updNotes.Text = u.Notes;
            }
            else { _updText.Text = "Tu as la dernière version (v" + AviX.Version + ")."; _updNotes.Text = ""; }
            _updText.Foreground = AvixTheme.Brush(u.Available ? AvixTheme.Accent : AvixTheme.Text);
            _updDownload.Visibility = u.Available ? Visibility.Visible : Visibility.Collapsed;
            _updNotes.Visibility = _updNotes.Text != "" ? Visibility.Visible : Visibility.Collapsed;
        }

        void RefreshAllTabs()
        {
            foreach (var h in _suite.Hosts) ResetTab(h);
            RefreshStatus();
        }

        static StatusLevel LevelOf(ModuleHost h)
        {
            switch (h.State)
            {
                case ModuleState.Running: return h.ErrorCount > 0 ? StatusLevel.Warn : StatusLevel.Ok;
                case ModuleState.Faulted:
                case ModuleState.BlockedByLegacy: return StatusLevel.Error;
                default: return StatusLevel.Neutral;
            }
        }

        void RefreshStatus()
        {
            try { RefreshUpdate(); } catch (Exception) { }
            try
            {
                var legacy = new List<string>();
                foreach (var h in _suite.Hosts)
                {
                    var lvl = LevelOf(h);
                    AvixStatusPill st;
                    if (_statusOf.TryGetValue(h, out st)) st.Set(h.StatusText, lvl);
                    AvixToggle tg;
                    if (_toggleOf.TryGetValue(h, out tg)) tg.IsOn = _suite.IsEnabled(h.Module);
                    var t = TabOf(h);
                    if (t != null && t.Dot != null) t.Dot.Background = AvixTheme.Brush(lvl == StatusLevel.Neutral ? AvixTheme.Faint : AvixUi.LevelColor(lvl));
                    if (h.State == ModuleState.BlockedByLegacy) legacy.Add("• " + h.Module.Title + " : " + h.LegacyDetail);
                }
                _legacyCard.Visibility = legacy.Count > 0 || _suite.General.IgnoreLegacyPlugins ? Visibility.Visible : Visibility.Collapsed;
                _legacyText.Text = legacy.Count > 0
                    ? string.Join("\n", legacy) + "\n\nCes modules sont en pause pour éviter les doublons. Ferme SimHub, lance « Installer dans SimHub.bat » (il range les anciens DLL), puis relance SimHub."
                    : "Protection désactivée : les modules démarrent même si un ancien plugin est présent.";

                var r = _suite.Registry;
                string n;
                if (r == null) n = "";
                else if (r.LegacyFailed > 0)
                    n = "⚠ " + r.LegacyFailed + " ancien(s) nom(s) refusé(s) par SimHub (" + r.LastLegacyError + "). Les nouveaux noms sont publiés à la place : mets tes profils à jour (GUIDE.md, section 6).";
                else
                    n = "Publié : " + r.LegacyOk + " ancien(s) nom(s), " + r.NewOk + " nouveau(x) nom(s)." + (r.NewFailed > 0 ? " " + r.NewFailed + " refusé(s), voir le journal SimHub." : "");
                _namingStatus.Text = n;
                _namingStatus.Foreground = AvixTheme.Brush(r != null && r.LegacyFailed > 0 ? AvixTheme.Warn : AvixTheme.Muted);

                var log = _suite.General.MigrationLog;
                if (_migrationLines.Children.Count != Math.Max(1, log.Count))
                {
                    _migrationLines.Children.Clear();
                    if (log.Count == 0) _migrationLines.Children.Add(AvixUi.Body("Aucun ancien réglage repris (aucun fichier trouvé, ou déjà fait).", true));
                    foreach (var l in log)
                    {
                        var line = AvixUi.Body("✓  " + l, true);
                        line.FontSize = 12; line.Margin = new Thickness(0, 2, 0, 2);
                        _migrationLines.Children.Add(line);
                    }
                }
            }
            catch (Exception) { /* la page ne doit jamais faire planter SimHub */ }
        }

        void Say(string m) { _message.Text = m ?? ""; }

        // ------------------------------------------------------------------ page d'information (module arrete, erreur)
        static UIElement Info(string title, string text, StatusLevel level, UIElement action, string status = null)
        {
            var root = AvixUi.PageStack();
            root.Children.Add(AvixUi.PageHeader(title, "", "", null, null, status == null ? null : new AvixStatusPill(status, level)));
            var body = AvixUi.Body(text, false);
            var content = new StackPanel();
            content.Children.Add(body);
            if (action != null) content.Children.Add(AvixUi.ButtonRow(action));
            root.Children.Add(AvixUi.Card(content));
            return AvixUi.Page(root);
        }
    }
}
