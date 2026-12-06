// Onglet Drink : etat de la box, declencheur (bouton du volant / touche, mode apprentissage), mode et dose, debit,
//  pompe (tester / amorcer / purger / STOP), calibration en ml, hydratation et rappel, journal.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avix.Modules2;
using Avix.Suite;
using Avix.Wind;
using Avix.Drink.Core;

namespace Avix.Drink
{
    public class DrinkSettingsView : UserControl
    {
        readonly AvixDrink _m;
        readonly TextBlock _status = Kit.Text(""), _appWarn = Kit.Text(""), _import = Kit.Text(""), _binding = Kit.Text(""), _trigState = Kit.Text(""), _devices = Kit.Hint(""),
            _pump = Kit.Text(""), _calib = Kit.Text(""), _session = Kit.Text(""), _today = Kit.Text(""), _log = Kit.Hint("");
        readonly Border _bar = new Border { Height = 8, Width = 0, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4) };
        readonly Button _learn, _purge;
        readonly TextBox _ml = new TextBox { Width = 70 };
        readonly StackPanel _calibAsk = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        readonly StackPanel _doseRow;
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        int _appCheck, _devCheck;

        public DrinkSettingsView(AvixDrink m)
        {
            _m = m;
            var s = m.Settings;
            Action save = () => m.Save();

            var page = Kit.Page();
            page.Children.Add(Kit.Title("AVIX Drink"));
            page.Children.Add(Kit.Hint("Boire en roulant : la pompe de la box AVIX Drink se commande avec un bouton de ton volant (ou une touche), directement depuis SimHub. L'appli Windows « AVIX Drink System » n'est plus nécessaire."));

            // ---------------------------------------------------------------- box
            var bx = Kit.Section(page, "Box");
            bx.Children.Add(_status);
            _appWarn.Foreground = Kit.B(Kit.Bad); _appWarn.TextWrapping = TextWrapping.Wrap;
            bx.Children.Add(_appWarn);
            bx.Children.Add(Kit.Hint("Branche la box en USB : AviX la trouve tout seul (elle se présente en « AVIX DRINK SYSTEM »). Ordre : USB d'abord, puis l'alimentation 12 V de la pompe."));
            var row = new WrapPanel();
            row.Children.Add(Kit.Btn("Reconnecter", () => m.Reconnect()));
            row.Children.Add(Kit.Btn("Reprendre les réglages de l'appli Windows", () => { m.ImportFromApp(true); Rebuild(); }));
            bx.Children.Add(row);
            _import.TextWrapping = TextWrapping.Wrap;
            bx.Children.Add(_import);
            bx.Children.Add(Kit.Row("Port imposé (avancé, vide = automatique)", Kit.Str(() => s.ForcedPort, v => s.ForcedPort = v.ToUpperInvariant(), () => { save(); m.Reconnect(); }, 90)));
            bx.Children.Add(Kit.Hint("À remplir seulement pour une très ancienne box qui ne se présente pas (firmware V1 sans bannière), par ex. COM5."));

            // ---------------------------------------------------------------- declencheur
            var tr = Kit.Section(page, "Bouton pour boire");
            tr.Children.Add(_binding);
            tr.Children.Add(_trigState);
            var trRow = new WrapPanel();
            _learn = Kit.Btn("Choisir le bouton", () => { if (m.Learning) m.CancelLearn(); else m.StartLearn(); });
            trRow.Children.Add(_learn);
            trRow.Children.Add(Kit.Btn("Aucun bouton", () => { s.Binding = new DrinkBinding(); save(); }));
            tr.Children.Add(trRow);
            _devices.TextWrapping = TextWrapping.Wrap;
            tr.Children.Add(_devices);
            var scanRow = new WrapPanel();
            scanRow.Children.Add(Kit.Btn("Relister les périphériques", () => { if (m.Input != null) m.Input.RequestScan(); }));
            tr.Children.Add(scanRow);
            tr.Children.Add(Kit.Hint("Clique sur « Choisir le bouton » puis appuie sur le bouton du volant, de la button box, du pédalier, une direction de la croix... ou sur une touche du clavier (Échap annule). " +
                "Il marche même quand le jeu est au premier plan. Si ton volant ou ta button box n'est pas dans la liste : rebranche-le puis « Relister ». " +
                "Autre possibilité : Contrôles et événements de SimHub, actions AviX.Drink.Boire / Stop / Purger."));

            // ---------------------------------------------------------------- mode
            var mo = Kit.Section(page, "Comment ça coule");
            var mode = new ComboBox { Width = 380 };
            mode.Items.Add("Une dose par appui (un 2e appui coupe)");
            mode.Items.Add("Tant que j'appuie (20 s maximum)");
            mode.SelectedIndex = (int)s.Mode;
            mo.Children.Add(Kit.Row("Mode", mode));
            _doseRow = Kit.Row("Durée d'une dose", new Gauge(() => s.DoseMs / 1000.0, v => s.DoseMs = (int)Math.Round(v * 1000), save, 0.5, 15, 0.5, "s"));
            mo.Children.Add(_doseRow);
            mode.SelectionChanged += (o, e) => { if (mode.SelectedIndex < 0) return; s.Mode = (DrinkMode)mode.SelectedIndex; save(); ShowMode(); };
            mo.Children.Add(Kit.Row("Débit de la pompe", new Gauge(() => Math.Round(s.Speed * 100.0 / 255), v => m.Do(c => c.SetSpeed((int)Math.Round(v * 2.55))), save, 25, 100, 1, "%")));
            mo.Children.Add(Kit.Hint("Débit réglable avec le firmware V2 de la box (les anciennes box tournent toujours à 100 %). Coupure de sécurité à 20 s, côté plugin et côté box."));

            // ---------------------------------------------------------------- pompe
            var pu = Kit.Section(page, "Pompe");
            pu.Children.Add(_pump);
            var track = new Border { Width = 300, Height = 8, CornerRadius = new CornerRadius(4), Background = Kit.B(Color.FromRgb(0x2E, 0x2E, 0x2E)), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 4), Child = _bar };
            _bar.Background = Kit.B(Kit.Accent);
            pu.Children.Add(track);
            var pr = new WrapPanel();
            pr.Children.Add(Kit.Btn("Tester une dose", () => m.Do(c => c.TestDose(m.Now))));
            var prime = Kit.Btn("Amorcer (maintenir le clic)", () => { });
            prime.PreviewMouseLeftButtonDown += (o, e) => { m.Do(c => c.Prime(true, m.Now)); prime.CaptureMouse(); e.Handled = true; };
            prime.PreviewMouseLeftButtonUp += (o, e) => { m.Do(c => c.Prime(false, m.Now)); prime.ReleaseMouseCapture(); e.Handled = true; };
            prime.LostMouseCapture += (o, e) => m.Do(c => c.Prime(false, m.Now));
            pr.Children.Add(prime);
            _purge = Kit.Btn("Purger (3 s à l'envers)", () => m.Do(c => c.Purge(m.Now)));
            pr.Children.Add(_purge);
            var stop = Kit.Btn("STOP", () => m.Do(c => c.EmergencyStop(m.Now)));
            stop.Foreground = Kit.B(Kit.Bad); stop.FontWeight = FontWeights.Bold;
            pr.Children.Add(stop);
            pu.Children.Add(pr);
            pu.Children.Add(Kit.Hint("Amorcer : remplit le tuyau tant que tu maintiens le clic (20 s max). Purger : renvoie la boisson du tuyau vers la gourde (puis 10 s d'attente). Le bouton du capot de la box marche aussi."));

            // ---------------------------------------------------------------- calibration
            var ca = Kit.Section(page, "Calibration (ml)");
            ca.Children.Add(_calib);
            ca.Children.Add(Kit.Hint("Place un verre doseur sous la sortie, lance : la pompe tourne 10 s au débit actuel. Entre ensuite la quantité obtenue : les compteurs passent en ml."));
            ca.Children.Add(Kit.Btn("Lancer la calibration (10 s)", () => m.Do(c => c.CalibStart(m.Now))));
            _calibAsk.Children.Add(Kit.Text("Quantité dans le verre : "));
            _calibAsk.Children.Add(_ml);
            _calibAsk.Children.Add(Kit.Text(" ml "));
            _calibAsk.Children.Add(Kit.Btn("Enregistrer", () =>
            {
                double ml;
                if (!double.TryParse((_ml.Text ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ml) || !CalibOk(ml))
                    MessageBox.Show("Entre une quantité entre 1 et 1000 ml.", "AVIX Drink");
                else _ml.Text = "";
            }));
            ca.Children.Add(_calibAsk);

            // ---------------------------------------------------------------- hydratation
            var hy = Kit.Section(page, "Hydratation");
            hy.Children.Add(_session);
            hy.Children.Add(_today);
            hy.Children.Add(Kit.Btn("Remettre à zéro aujourd'hui", () => m.Do(c => c.ResetToday())));
            hy.Children.Add(Kit.Row("Rappel « pense à boire » (0 = jamais)", new Gauge(() => s.ReminderMin, v => s.ReminderMin = (int)Math.Round(v), save, 0, 60, 5, "min")));
            hy.Children.Add(Kit.Check("Son Windows avec le rappel", s.ReminderSound, v => { s.ReminderSound = v; save(); }));
            hy.Children.Add(Kit.Hint("Le rappel arrive après ce temps sans gorgée. La propriété AviX.Drink.PenseABoire passe à vrai pendant 10 s : affiche-la sur ton dashboard ou ta LightBox."));

            // ---------------------------------------------------------------- journal
            var jo = Kit.Section(page, "Journal");
            _log.FontFamily = new FontFamily("Consolas");
            jo.Children.Add(_log);

            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _timer.Tick += (o, e) => Refresh();
            Loaded += (o, e) => _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            ShowMode();
            Refresh();
        }

        bool CalibOk(double ml)
        {
            bool ok = false;
            _m.Do(c => ok = c.CalibSave(ml));
            if (ok) _m.Save();
            return ok;
        }

        void ShowMode() { _doseRow.Visibility = _m.Settings.Mode == DrinkMode.OnePush ? Visibility.Visible : Visibility.Collapsed; }

        void Rebuild()
        {
            var parent = Parent as ContentControl;
            if (parent != null) parent.Content = new DrinkSettingsView(_m);
            else Refresh();
        }

        void Refresh()
        {
            try
            {
                var s = _m.Settings; var c = _m.Ctl; double now = _m.Now;
                bool con = _m.Link.IsConnected;
                _status.Text = _m.Link.Status;
                _status.Foreground = Kit.B(con ? Kit.Good : Kit.Bad);
                if (_appCheck-- <= 0)
                {
                    _appCheck = 30;
                    _appWarn.Text = !con && AvixDrink.AppRunning ? "L'appli Windows « AVIX Drink System » est ouverte : ferme-la (icône près de l'horloge > Quitter), elle garde le port de la box." : "";
                    _appWarn.Visibility = _appWarn.Text == "" ? Visibility.Collapsed : Visibility.Visible;
                }
                _import.Text = _m.ImportReport;
                _import.Visibility = _m.ImportReport == "" ? Visibility.Collapsed : Visibility.Visible;

                _binding.Text = _m.Learning ? "Appuie sur le bouton ou la touche à utiliser... (Échap pour annuler)" : "Déclencheur : " + s.Binding.Text;
                _binding.Foreground = Kit.B(_m.Learning ? Kit.Accent : s.Binding.IsSet ? Kit.TextC : Kit.Bad);
                _learn.Content = _m.Learning ? "Annuler" : "Choisir le bouton";
                if (_m.Input != null && _m.Input.DirectInputError != "") { _trigState.Text = _m.Input.DirectInputError; _trigState.Foreground = Kit.B(Kit.Bad); }
                else if (!s.Binding.IsSet) { _trigState.Text = ""; }
                else if (_m.TriggerMissing)
                {
                    _trigState.Text = s.Binding.DeviceName == "" ? "Bouton repris de l'ancienne appli : clique « Choisir le bouton » pour le rattacher à ton volant / ta button box."
                        : "Périphérique non branché (" + s.Binding.DeviceName + ")";
                    _trigState.Foreground = Kit.B(Kit.Bad);
                }
                else { _trigState.Text = _m.TriggerDown ? "● appuyé" : "○ relâché"; _trigState.Foreground = Kit.B(_m.TriggerDown ? Kit.Accent : Kit.MutedC); }

                if (_m.Input != null && _devCheck-- <= 0)
                {
                    _devCheck = 10;
                    var pads = _m.Input.Pads;
                    _devices.Text = pads.Count == 0 ? (_m.Input.DirectInputError != "" ? "" : "Aucun volant / button box détecté (clavier seulement).")
                        : "Détectés : " + string.Join(" · ", pads.Select(d => d.Label + " (" + d.Kind + ", " + d.Buttons + " bt" + (d.Povs > 0 ? ", " + d.Povs + " croix" : "") + ")"));
                }

                string p;
                if (!con) p = "Box non connectée";
                else if (c.Pump == PumpState.Rev) p = "Purge en cours...";
                else if (c.Pump == PumpState.On)
                    p = c.Source == "capot" ? "Ça coule (bouton du capot)" : c.Source == "prime" ? "Amorçage..." : c.Source == "calib" ? "Calibration : pompage 10 s..." : "Ça coule...";
                else p = "Prête" + (c.Firmware == "v2" ? " - débit " + Math.Round(s.Speed * 100.0 / 255) + " %" : "");
                _pump.Text = p;
                double prog = c.Progress(now);
                _bar.Width = prog < 0 ? 0 : 300 * prog;
                _purge.IsEnabled = c.PurgeReady;
                _purge.Content = c.PurgeReady ? "Purger (3 s à l'envers)" : "Purger (patiente...)";

                _calib.Text = s.MlPerS > 0 ? "Calibrée : " + s.MlPerS.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " ml/s" : "Pas encore calibrée : les compteurs sont en secondes de pompage.";
                _calibAsk.Visibility = c.CalibWaitingMl ? Visibility.Visible : Visibility.Collapsed;

                _session.Text = "Cette session : " + DrinkController.Qty(c.SessionS, c.SessionSips, s.MlPerS);
                _today.Text = "Aujourd'hui : " + DrinkController.Qty(s.TodayS, s.TodaySips, s.MlPerS) + (c.Reminding(now) ? "   — pense à boire !" : "");
                _today.Foreground = Kit.B(c.Reminding(now) ? Kit.Accent : Kit.TextC);

                var lines = _m.LogLines;
                int from = Math.Max(0, lines.Length - 12);
                _log.Text = lines.Length == 0 ? "(rien pour l'instant)" : string.Join("\n", lines, from, lines.Length - from);
            }
            catch (Exception) { }
        }
    }
}
