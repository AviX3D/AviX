// Onglet Wind : mêmes cartes que SimHub ShakeIt Wind (repos, vitesse, virage, aspiration, vent forcé, correction), 2 ventilos G / D,
// valeurs choisies avec des jauges à glisser (Gauge), courbe de correction éditable à la souris (CurveEditor), explications sous chaque carte.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avix.Modules2;
using Avix.Wind.Core;
using Avix.Suite;

namespace Avix.Wind
{
    public class WindSettingsView : UserControl
    {
        const double BAR = 3.0;
        readonly AvixWind _m;
        readonly TextBlock _status = Kit.Text(""), _live = Kit.Text(""), _maxInfo = Kit.Text("");
        readonly Border[] _bars = { new Border { Height = 14, Width = 0, Background = Kit.B(Kit.Accent) }, new Border { Height = 0, Width = 0 }, new Border { Height = 14, Width = 0, Background = Kit.B(Kit.Accent) } };
        CurveEditor _curve;
        readonly DispatcherTimer _timer = new DispatcherTimer();

        public WindSettingsView(AvixWind m)
        {
            _m = m;
            var s = m.Settings;
            Action save = () => { s.Sanitize(); m.Save(); };

            var page = Kit.Page();
            page.Children.Add(Kit.Title("AVIX Wind"));
            page.Children.Add(Kit.Hint("Ventilation qui suit le jeu, comme SimHub ShakeIt Wind : 2 ventilos PC 4 fils (G sur D9, D sur D10) pilotés par l'Arduino AVIX Wind. Glisse les jauges pour régler, les changements s'appliquent tout de suite."));

            // ---------------------------------------------------------------- état + jauges en direct
            var st = Kit.Section(page, "État");
            st.Children.Add(Kit.Check("Vent activé", s.Enabled, v => { s.Enabled = v; save(); }));
            st.Children.Add(RowOf(Kit.Check("Ventilo G (gauche)", s.ChanLeft, v => { s.ChanLeft = v; save(); }), Kit.Check("   Ventilo D (droite)", s.ChanRight, v => { s.ChanRight = v; save(); })));
            st.Children.Add(_status);
            var bars = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            bars.Children.Add(Kit.Row("G (gauche)", _bars[0], 90)); bars.Children.Add(Kit.Row("D (droite)", _bars[2], 90));
            st.Children.Add(bars); st.Children.Add(_live);

            var cn = Kit.Section(page, "Sortie");
            var mode = new ComboBox { Width = 280 };
            mode.Items.Add("Série : Arduino AVIX Wind"); mode.Items.Add("Firmware SimHub standard (aucun port)");
            mode.SelectedIndex = (int)s.Mode;
            mode.SelectionChanged += (o, e) => { if (mode.SelectedIndex < 0) return; s.Mode = (WindOutputMode)mode.SelectedIndex; save(); m.ApplyMode(); };
            cn.Children.Add(Kit.Row("Mode", mode));
            cn.Children.Add(Kit.Row("Port COM (vide = automatique)", Kit.Str(() => s.Port, v => s.Port = v, () => { save(); m.Reconnect(); }, 90)));
            cn.Children.Add(Kit.Row("Douceur des changements", new Gauge(() => s.SmoothSeconds, v => s.SmoothSeconds = v, save, 0, 5, 0.1, "s")));
            cn.Children.Add(Kit.Hint("Temps pour passer de 0 à 100 %. 0 = réaction immédiate."));
            cn.Children.Add(Kit.Btn("Reconnecter", () => m.Reconnect()));

            // ---------------------------------------------------------------- vent au repos
            var idle = Kit.Section(page, "Vent au repos (hors course)");
            idle.Children.Add(Kit.Hint("Dans les menus, au garage ou en pause : un petit souffle fixe. 0 % = ventilos arrêtés."));
            idle.Children.Add(Kit.Check("Activer le vent au repos", s.IdleEnabled, v => { s.IdleEnabled = v; save(); }));
            idle.Children.Add(Kit.Row("Puissance au repos", new Gauge(() => s.IdlePct, v => s.IdlePct = v, save, 0, 100, 1, "%")));
            idle.Children.Add(Channels("Ventilos utilisés", () => s.IdleL, v => s.IdleL = v, () => s.IdleR, v => s.IdleR = v, save));

            // ---------------------------------------------------------------- vent basé sur la vitesse
            var sp = Kit.Section(page, "Vent basé sur la vitesse");
            sp.Children.Add(Kit.Hint("Plus tu roules vite, plus ça souffle : « minimum » dès que la voiture roule, « maximum » à la vitesse max de la voiture."));
            sp.Children.Add(Kit.Check("Activer le vent basé sur la vitesse", s.SpeedEnabled, v => { s.SpeedEnabled = v; save(); }));
            sp.Children.Add(Kit.Row("Puissance minimum", new Gauge(() => s.MinPct, v => s.MinPct = v, save, 0, 100, 1, "%")));
            sp.Children.Add(Kit.Row("Puissance maximum", new Gauge(() => s.MaxPct, v => s.MaxPct = v, save, 0, 100, 1, "%")));
            var vm = new ComboBox { Width = 260 }; vm.Items.Add("Automatique (mesurée en roulant)"); vm.Items.Add("Manuelle (je la règle)");
            vm.SelectedIndex = s.MaxSpeedAuto ? 0 : 1;
            sp.Children.Add(Kit.Row("Vitesse max de la voiture", vm));
            var rowAuto = Kit.Row("Vitesse max de départ", new Gauge(() => s.MaxSpeedStart, v => s.MaxSpeedStart = v, save, 50, 450, 1, "km/h"));
            var rowMan = Kit.Row("Vitesse max", new Gauge(() => s.MaxSpeedManual, v => s.MaxSpeedManual = v, save, 50, 450, 1, "km/h"));
            var autoBox = new StackPanel();
            autoBox.Children.Add(rowAuto);
            autoBox.Children.Add(Kit.Hint("Le plugin retient la vitesse la plus haute atteinte avec chaque voiture (jamais en dessous de cette valeur)."));
            autoBox.Children.Add(_maxInfo);
            autoBox.Children.Add(Kit.Btn("Oublier la vitesse mesurée de cette voiture", () => { m.Engine.ResetMeasured(); m.Save(); }));
            sp.Children.Add(autoBox); sp.Children.Add(rowMan);
            Action showVmax = () => { autoBox.Visibility = s.MaxSpeedAuto ? Visibility.Visible : Visibility.Collapsed; rowMan.Visibility = s.MaxSpeedAuto ? Visibility.Collapsed : Visibility.Visible; };
            vm.SelectionChanged += (o, e) => { if (vm.SelectedIndex >= 0) { s.MaxSpeedAuto = vm.SelectedIndex == 0; save(); showVmax(); } };
            showVmax();
            sp.Children.Add(Kit.Check("Mode cockpit : souffler le minimum dès que le moteur tourne, même à l'arrêt", s.CockpitMode, v => { s.CockpitMode = v; save(); }));
            sp.Children.Add(Channels("Ventilos utilisés", () => s.SpeedL, v => s.SpeedL = v, () => s.SpeedR, v => s.SpeedR = v, save));
            sp.Children.Add(Kit.Check("Pas de vent aux stands", s.CutInPits, v => { s.CutInPits = v; save(); }));

            // ---------------------------------------------------------------- courbure
            var bd = Kit.Section(page, "Vent en virage (gauche / droite)");
            bd.Children.Add(Kit.Hint("En virage, le ventilo extérieur souffle plus et l'intérieur moins, comme le vent ressenti dans une vraie voiture. À 100 %, un côté double et l'autre s'arrête dans les virages les plus forts."));
            bd.Children.Add(Kit.Check("Activer le vent en virage", s.BendEnabled, v => { s.BendEnabled = v; save(); }));
            bd.Children.Add(Kit.Row("Intensité", new Gauge(() => s.BendPct, v => s.BendPct = v, save, 0, 100, 1, "%")));
            bd.Children.Add(Kit.Check("Inverser gauche / droite (si le vent part du mauvais côté)", s.InvertSides, v => { s.InvertSides = v; save(); }));
            bd.Children.Add(Kit.Text("Réglages avancés"));
            var src = new ComboBox { Width = 220 }; src.Items.Add("Automatique"); src.Items.Add("G latéral"); src.Items.Add("Vitesse de lacet");
            src.SelectedIndex = (int)s.BalanceSource;
            src.SelectionChanged += (o, e) => { if (src.SelectedIndex >= 0) { s.BalanceSource = (LateralSource)src.SelectedIndex; save(); } };
            bd.Children.Add(Kit.Row("Détection du virage", src));
            var un = new ComboBox { Width = 220 }; un.Items.Add("G"); un.Items.Add("m/s²");
            un.SelectedIndex = (int)s.LateralUnit;
            un.SelectionChanged += (o, e) => { if (un.SelectedIndex >= 0) { s.LateralUnit = (LateralUnit)un.SelectedIndex; save(); } };
            bd.Children.Add(Kit.Row("Unité du G latéral du jeu", un));
            bd.Children.Add(Kit.Row("Effet maximal à partir de", new Gauge(() => s.LateralFullG, v => s.LateralFullG = v, save, 0.2, 4, 0.1, "G")));
            bd.Children.Add(Kit.Row("ou d'un lacet de", new Gauge(() => s.YawFullDegPerSec, v => s.YawFullDegPerSec = v, save, 5, 120, 1, "°/s")));
            bd.Children.Add(Kit.Row("Ignorer les petits virages", new Gauge(() => s.LateralDeadzone * 100, v => s.LateralDeadzone = v / 100, save, 0, 50, 1, "%")));

            // ---------------------------------------------------------------- aspiration (grisée)
            var su = Kit.Section(page, "Effet d'aspiration");
            var suBox = new StackPanel { IsEnabled = false, Opacity = 0.45 };
            suBox.Children.Add(Kit.Check("Activer l'effet d'aspiration", s.SuctionEnabled, v => { s.SuctionEnabled = v; save(); }));
            suBox.Children.Add(Kit.Row("Intensité", new Gauge(() => s.SuctionPct, v => s.SuctionPct = v, save, 0, 100, 1, "%")));
            su.Children.Add(suBox);
            su.Children.Add(Kit.Hint("Non disponible : SimHub ne donne aucune donnée d'aspiration exploitable, donc rien n'est simulé."));

            // ---------------------------------------------------------------- vent forcé
            var fo = Kit.Section(page, "Vent forcé");
            fo.Children.Add(Kit.Hint("Souffle fixe sur les ventilos cochés, quelle que soit la vitesse. Se met aussi en marche avec un bouton (action AviX.Wind.ToggleForce)."));
            fo.Children.Add(Kit.Check("Activer le vent forcé", s.ForcedEnabled, v => { s.ForcedEnabled = v; save(); }));
            fo.Children.Add(Kit.Row("Puissance", new Gauge(() => s.ForcedPct, v => s.ForcedPct = v, save, 0, 100, 1, "%")));
            fo.Children.Add(Channels("Ventilos forcés", () => s.ForcedL, v => s.ForcedL = v, () => s.ForcedR, v => s.ForcedR = v, save));

            // ---------------------------------------------------------------- correction
            var co = Kit.Section(page, "Correction de vitesse des ventilos");
            co.Children.Add(Kit.Hint("Un ventilo PC n'est pas linéaire : à 20 % il souffle souvent déjà fort. Cette courbe transforme la puissance voulue (en bas) en puissance réellement envoyée (à gauche). Le point vert montre la valeur en direct."));
            co.Children.Add(Kit.Check("Utiliser la courbe de correction", s.CorrEnabled, v => { s.CorrEnabled = v; save(); }));
            co.Children.Add(RowOf(Kit.Check("Pour le vent basé sur la vitesse", s.CorrSpeed, v => { s.CorrSpeed = v; save(); }), Kit.Check("      Pour le vent au repos", s.CorrIdle, v => { s.CorrIdle = v; save(); })));
            _curve = new CurveEditor(() => s.CorrPoints, save);
            _curve.Margin = new Thickness(0, 8, 0, 0);
            co.Children.Add(_curve);
            co.Children.Add(Kit.Btn("Revenir à la courbe par défaut", () => { s.CorrPoints = WindSettings.DefaultCorrection(); save(); _curve.Redraw(); }));

            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _timer.Interval = TimeSpan.FromMilliseconds(100);
            _timer.Tick += (o, e) => Refresh();
            _timer.Start();
            Unloaded += (o, e) => _timer.Stop();
            Loaded += (o, e) => _timer.Start();
            Refresh();
        }

        static StackPanel RowOf(params UIElement[] els) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var e in els) p.Children.Add(e); return p; }

        static StackPanel Channels(string label, Func<bool> gl, Action<bool> sl, Func<bool> gr, Action<bool> sr, Action save)
        {
            return Kit.Row(label, RowOf(Kit.Check("G", gl(), v => { sl(v); save(); }), Kit.Check("   D", gr(), v => { sr(v); save(); })));
        }

        void Refresh()
        {
            try
            {
                var o = _m.Engine.Output; var s = _m.Settings;
                _status.Text = "Sortie : " + (s.Mode == WindOutputMode.Serial ? "série - " + _m.LinkStatus : "firmware SimHub standard (aucun port ouvert)")
                    + (o.Reason != "" ? "\nVent : " + o.Reason : "");
                _bars[0].Width = BAR * o.Left; _bars[2].Width = BAR * o.Right;
                _live.Text = "G " + Math.Round(o.Left) + " %   D " + Math.Round(o.Right) + " %   (vent vitesse " + Math.Round(o.Target) + " %)";
                _maxInfo.Text = "Mesurée avec cette voiture : " + Math.Round(o.MeasuredMax) + " km/h  ·  utilisée : " + Math.Round(o.UsedMax) + " km/h" + (s.CockpitMode && s.MinPct <= 0 ? "   (mode cockpit sans effet : minimum = 0 %)" : "");
                if (_curve != null) _curve.SetLive(o.InRace && o.Target > 0 ? o.Target : -1);
            }
            catch (Exception) { }
        }
    }
}
