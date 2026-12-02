// Onglet Lap Timer : etat des dashboards du pack, installation automatique, boutons installer / reinstaller.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avix.Modules2;

namespace Avix.LapTimer
{
    public class LapTimerSettingsView : UserControl
    {
        readonly AvixLapTimer _m;
        readonly StackPanel _list = new StackPanel();
        readonly TextBlock _report = Kit.Text("");
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        string _last = null;

        public LapTimerSettingsView(AvixLapTimer m)
        {
            _m = m;
            var s = m.Settings;
            var page = Kit.Page();
            page.Children.Add(Kit.Title("AviX Lap Timer"));
            page.Children.Add(Kit.Hint("Écran tactile VoCore 4\" (800×480). AviX installe tout seul ses dashboards et leurs polices dans SimHub ; " +
                "ensuite, choisis le dashboard sur l'écran dans SimHub (Dash Studio > appareil VoCore), comme d'habitude."));

            var dash = Kit.Section(page, "Dashboards du Lap Timer");
            dash.Children.Add(_list);
            dash.Children.Add(_report);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            btns.Children.Add(Kit.Btn("Installer ce qui manque", () => Run(false)));
            btns.Children.Add(Kit.Btn("Réinstaller tout (écrase, avec sauvegarde)", () => Run(true)));
            btns.Children.Add(Kit.Btn("Ouvrir le dossier des dashboards", () => Open(AvixLapTimer.TemplatesDir)));
            dash.Children.Add(btns);

            var opt = Kit.Section(page, "Installation automatique");
            opt.Children.Add(Kit.Check("Installer les dashboards manquants au démarrage de SimHub", s.AutoInstall, v => { s.AutoInstall = v; m.Save(); }));
            opt.Children.Add(Kit.Check("Remettre à jour les dashboards du pack après une mise à jour d'AviX", s.UpdateOnNewVersion, v => { s.UpdateOnNewVersion = v; m.Save(); }));
            opt.Children.Add(Kit.Hint("Avant une remise à jour, tes dashboards actuels sont copiés dans SimHub\\AvixLapTimer\\Sauvegardes."));
            opt.Children.Add(Kit.Check("Installer aussi les polices dans Windows (pour ton compte, sans droits administrateur)", s.InstallFontsInWindows, v => { s.InstallFontsInWindows = v; m.Save(); }));

            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _timer.Tick += (o, e) => Refresh();
            Loaded += (o, e) => { Refresh(); _timer.Start(); };
            Unloaded += (o, e) => _timer.Stop();
        }

        void Run(bool overwrite)
        {
            _report.Text = "Installation en cours…";
            new Thread(() =>
            {
                string r = _m.Install(overwrite, false);
                Dispatcher.BeginInvoke(new Action(() => { _report.Text = r; _last = null; Refresh(); }));
            }) { IsBackground = true }.Start();
        }

        static void Open(string dir)
        {
            try { if (Directory.Exists(dir)) Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch (Exception) { }
        }

        void Refresh()
        {
            try
            {
                var pack = AvixLapTimer.Pack();
                string key = string.Join("|", pack.Select(d => d.Name + d.Installed));
                if (_report.Text == "" || (_report.Text != _m.LastReport && _m.LastReport != "" && !_report.Text.StartsWith("Installation"))) _report.Text = _m.LastReport;
                if (key == _last) return;
                _last = key;
                _list.Children.Clear();
                if (pack.Count == 0)
                {
                    _list.Children.Add(Kit.Hint("Aucun dashboard trouvé dans " + AvixLapTimer.PackDir + ". Lance « Installer dans SimHub.bat » de la dernière version d'AviX."));
                    return;
                }
                foreach (var d in pack)
                {
                    var t = Kit.Text((d.Installed ? "✔  " : "✖  ") + d.Name + (d.Installed ? "  (installé)" : "  (pas encore installé)"));
                    t.Foreground = Kit.B(d.Installed ? Kit.Good : Kit.Bad);
                    _list.Children.Add(t);
                }
            }
            catch (Exception) { }
        }
    }
}
