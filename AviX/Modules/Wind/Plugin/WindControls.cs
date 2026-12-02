// Commandes visuelles de l'onglet Wind : jauge à glisser (Gauge) et courbe de correction éditable à la souris (CurveEditor).
// WPF construit en code, couleurs du thème AVIX (Kit). Aucune logique de calcul ici : la courbe est évaluée par ResponseCurve (Core).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Avix.Modules2;
using Avix.Suite;
using Avix.Wind.Core;

namespace Avix.Wind
{
    /// <summary>
    /// Jauge horizontale : clic ou glisser sur la barre pour choisir la valeur, ou taper la valeur dans la case à droite.
    /// La valeur est appliquée en direct pendant le glissement et enregistrée au relâchement.
    /// </summary>
    internal sealed class Gauge : StackPanel
    {
        const double W = 260, TH = 18, TrackY = 9, TrackH = 6;
        readonly Func<double> _get; readonly Action<double> _set; readonly Action _after;
        readonly double _min, _max, _step; readonly string _unit;
        readonly Canvas _c = new Canvas { Width = W + TH, Height = 36, Cursor = Cursors.Hand };
        readonly Border _fill, _thumb;
        readonly TextBox _tb = new TextBox { Width = 64, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
        bool _drag;

        public Gauge(Func<double> get, Action<double> set, Action after, double min, double max, double step, string unit)
        {
            _get = get; _set = set; _after = after; _min = min; _max = max; _step = step; _unit = unit ?? "";
            Orientation = Orientation.Horizontal;
            Margin = new Thickness(0, 2, 0, 0);
            _c.Background = Brushes.Transparent;   // zone cliquable sur toute la hauteur

            var track = new Border { Width = W, Height = TrackH, CornerRadius = new CornerRadius(3), Background = Kit.B(Color.FromRgb(0x2E, 0x2E, 0x2E)), IsHitTestVisible = false };
            Canvas.SetLeft(track, TH / 2); Canvas.SetTop(track, TrackY); _c.Children.Add(track);
            _fill = new Border { Width = 0, Height = TrackH, CornerRadius = new CornerRadius(3), Background = Kit.B(Kit.Accent), IsHitTestVisible = false };
            Canvas.SetLeft(_fill, TH / 2); Canvas.SetTop(_fill, TrackY); _c.Children.Add(_fill);
            _thumb = new Border { Width = TH, Height = TH, CornerRadius = new CornerRadius(TH / 2), Background = Kit.B(Kit.Accent), BorderBrush = Kit.B(Color.FromRgb(0x0A, 0x0A, 0x0A)), BorderThickness = new Thickness(3), IsHitTestVisible = false };
            Canvas.SetTop(_thumb, TrackY + TrackH / 2 - TH / 2); _c.Children.Add(_thumb);
            AddTick(Fmt(min) + (_unit != "" ? " " + _unit : ""), 0, false);
            AddTick(Fmt(max) + (_unit != "" ? " " + _unit : ""), W, true);

            _c.MouseLeftButtonDown += (o, e) => { _drag = true; _c.CaptureMouse(); FromMouse(e); e.Handled = true; };
            _c.MouseMove += (o, e) => { if (_drag) FromMouse(e); };
            _c.MouseLeftButtonUp += (o, e) => { if (!_drag) return; _drag = false; _c.ReleaseMouseCapture(); Commit(); e.Handled = true; };

            _tb.LostFocus += (o, e) => TypeIn();
            _tb.KeyDown += (o, e) => { if (e.Key == Key.Enter) { TypeIn(); e.Handled = true; } };

            Children.Add(_c);
            Children.Add(_tb);
            if (_unit != "") Children.Add(new TextBlock { Text = _unit, Foreground = Kit.B(Kit.MutedC), FontFamily = AvixTheme.BodyFont, Margin = new Thickness(6, 3, 0, 0), VerticalAlignment = VerticalAlignment.Top });
            Refresh();
        }

        void AddTick(string text, double x, bool right)
        {
            var t = new TextBlock { Text = text, FontSize = 10, Foreground = Kit.B(Kit.MutedC), FontFamily = AvixTheme.BodyFont, IsHitTestVisible = false };
            if (right) { t.Width = 80; t.TextAlignment = TextAlignment.Right; Canvas.SetLeft(t, TH / 2 + x - 80); }
            else Canvas.SetLeft(t, TH / 2 + x);
            Canvas.SetTop(t, TrackY + TrackH + 5);
            _c.Children.Add(t);
        }

        static string Fmt(double v) { return Kit.Fmt(v); }

        double Snap(double v)
        {
            if (v < _min) v = _min; if (v > _max) v = _max;
            if (_step > 0) v = _min + Math.Round((v - _min) / _step) * _step;
            return Math.Round(v, 4);
        }

        void FromMouse(MouseEventArgs e)
        {
            double f = (e.GetPosition(_c).X - TH / 2) / W;
            if (f < 0) f = 0; if (f > 1) f = 1;
            _set(Snap(_min + f * (_max - _min)));
            Refresh();
        }

        void TypeIn()
        {
            double v;
            if (double.TryParse((_tb.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v))
            { _set(v); Commit(); }
            else Refresh();
        }

        void Commit() { if (_after != null) _after(); Refresh(); }

        /// <summary>Relit la valeur (après validation des réglages) et replace le curseur.</summary>
        public void Refresh()
        {
            double v = _get();
            double f = _max > _min ? (v - _min) / (_max - _min) : 0;
            if (double.IsNaN(f)) f = 0; if (f < 0) f = 0; if (f > 1) f = 1;
            _fill.Width = f * W;
            Canvas.SetLeft(_thumb, f * W);
            _tb.Text = Fmt(v);
        }
    }

    /// <summary>
    /// Courbe de correction éditable à la souris : glisser un point pour le déplacer, cliquer ailleurs dans le graphique
    /// pour ajouter un point, clic droit sur un point pour le supprimer. Le 1er et le dernier point ne bougent que verticalement.
    /// </summary>
    internal sealed class CurveEditor : StackPanel
    {
        const double PW = 380, PH = 240, ML = 44, MT = 24, MB = 34, MR = 14, Hit = 11, PtR = 7;
        readonly Func<List<CurvePoint>> _get; readonly Action _save;
        readonly Canvas _c = new Canvas { Width = ML + PW + MR, Height = MT + PH + MB };
        readonly Border _live = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Kit.B(Kit.Good), IsHitTestVisible = false };
        readonly TextBlock _info = new TextBlock { Foreground = Kit.B(Kit.TextC), FontFamily = AvixTheme.BodyFont, Margin = new Thickness(0, 6, 0, 0) };
        int _drag = -1, _hover = -1;
        double _liveIn = -1;

        public CurveEditor(Func<List<CurvePoint>> get, Action save)
        {
            _get = get; _save = save;
            _c.Background = Brushes.Transparent;
            _c.Cursor = Cursors.Hand;
            _c.MouseLeftButtonDown += Down;
            _c.MouseMove += Move;
            _c.MouseLeftButtonUp += Up;
            _c.MouseRightButtonUp += RightUp;
            _c.MouseLeave += (o, e) => { if (_drag < 0) { _hover = -1; Redraw(); ShowInfo(null); } };
            Children.Add(_c);
            Children.Add(_info);
            Redraw();
            ShowInfo(null);
        }

        static double Cx(double x) { return ML + x / 100.0 * PW; }
        static double Cy(double y) { return MT + PH - y / 100.0 * PH; }
        static double Px(double cx) { return Clamp((cx - ML) / PW * 100.0); }
        static double Py(double cy) { return Clamp((MT + PH - cy) / PH * 100.0); }
        static double Clamp(double v) { return v < 0 ? 0 : (v > 100 ? 100 : v); }

        int Nearest(Point p)
        {
            var pts = _get(); int best = -1; double bd = Hit * Hit;
            for (int i = 0; i < pts.Count; i++)
            {
                double dx = Cx(pts[i].X) - p.X, dy = Cy(pts[i].Y) - p.Y, d = dx * dx + dy * dy;
                if (d <= bd) { bd = d; best = i; }
            }
            return best;
        }

        void Down(object o, MouseButtonEventArgs e)
        {
            var p = e.GetPosition(_c); var pts = _get();
            int i = Nearest(p);
            if (i < 0)
            {
                if (p.X < ML || p.X > ML + PW || p.Y < MT || p.Y > MT + PH || pts.Count >= 16) return;
                double x = Math.Round(Px(p.X)), y = Math.Round(Py(p.Y));
                if (x <= pts[0].X || x >= pts[pts.Count - 1].X) return;
                foreach (var q in pts) if (Math.Abs(q.X - x) < 1) return;
                int at = 0; while (at < pts.Count && pts[at].X < x) at++;
                pts.Insert(at, new CurvePoint(x, y));
                i = at;
            }
            _drag = i; _hover = i;
            _c.CaptureMouse();
            Redraw(); ShowInfo(pts[i]);
            e.Handled = true;
        }

        void Move(object o, MouseEventArgs e)
        {
            var p = e.GetPosition(_c); var pts = _get();
            if (_drag >= 0 && _drag < pts.Count)
            {
                var q = pts[_drag];
                if (_drag > 0 && _drag < pts.Count - 1)
                {
                    double lo = pts[_drag - 1].X + 1, hi = pts[_drag + 1].X - 1;
                    double x = Math.Round(Px(p.X));
                    q.X = x < lo ? lo : (x > hi ? hi : x);
                }
                q.Y = Math.Round(Py(p.Y));
                Redraw(); ShowInfo(q);
                return;
            }
            int h = Nearest(p);
            if (h != _hover) { _hover = h; Redraw(); }
            if (h >= 0) ShowInfo(pts[h]);
            else if (p.X >= ML && p.X <= ML + PW && p.Y >= MT && p.Y <= MT + PH)
            {
                double x = Math.Round(Px(p.X));
                _info.Text = "Puissance voulue " + x + " %  →  envoyée " + Math.Round(ResponseCurve.Eval(pts, x)) + " %   (clic : ajouter un point ici)";
            }
            else ShowInfo(null);
        }

        void Up(object o, MouseButtonEventArgs e)
        {
            if (_drag < 0) return;
            _drag = -1;
            _c.ReleaseMouseCapture();
            _save();          // Sanitize -> ResponseCurve.Normalize : nouvelle liste triée
            _hover = -1;
            Redraw();
            e.Handled = true;
        }

        void RightUp(object o, MouseButtonEventArgs e)
        {
            var pts = _get(); int i = Nearest(e.GetPosition(_c));
            if (i <= 0 || i >= pts.Count - 1 || pts.Count <= 2) return;   // le 1er et le dernier point restent
            pts.RemoveAt(i);
            _save(); _hover = -1;
            Redraw(); ShowInfo(null);
            e.Handled = true;
        }

        void ShowInfo(CurvePoint q)
        {
            _info.Text = q != null
                ? "Point : puissance voulue " + Kit.Fmt(q.X) + " %  →  envoyée " + Kit.Fmt(q.Y) + " %   (clic droit : supprimer)"
                : "Glisse un point pour le déplacer · clic dans le graphique : ajouter un point · clic droit sur un point : le supprimer.";
        }

        /// <summary>Position du point vert (puissance voulue en direct, 0..100) ; -1 = masqué.</summary>
        public void SetLive(double input)
        {
            _liveIn = input;
            PlaceLive();
        }

        void PlaceLive()
        {
            if (_liveIn < 0 || _drag >= 0) { _live.Visibility = Visibility.Hidden; return; }
            _live.Visibility = Visibility.Visible;
            double x = Clamp(_liveIn), y = ResponseCurve.Eval(_get(), x);
            Canvas.SetLeft(_live, Cx(x) - 6); Canvas.SetTop(_live, Cy(y) - 6);
        }

        public void Redraw()
        {
            var pts = _get();
            _c.Children.Clear();
            Brush grid = Kit.B(Color.FromRgb(0x2A, 0x2A, 0x2A)), muted = Kit.B(Kit.MutedC);

            var bg = new Border { Width = PW, Height = PH, Background = Kit.B(Color.FromRgb(0x10, 0x10, 0x10)), IsHitTestVisible = false };
            Canvas.SetLeft(bg, ML); Canvas.SetTop(bg, MT); _c.Children.Add(bg);
            for (int g = 0; g <= 4; g++)
            {
                double v = g * 25;
                _c.Children.Add(new Line { X1 = Cx(v), Y1 = MT, X2 = Cx(v), Y2 = MT + PH, Stroke = grid, StrokeThickness = 1, IsHitTestVisible = false });
                _c.Children.Add(new Line { X1 = ML, Y1 = Cy(v), X2 = ML + PW, Y2 = Cy(v), Stroke = grid, StrokeThickness = 1, IsHitTestVisible = false });
                Label(v + "", Cx(v) - 12, MT + PH + 3, 24, TextAlignment.Center);
                Label(v + "", ML - 34, Cy(v) - 8, 28, TextAlignment.Right);
            }
            Label("Puissance voulue (%)  →", ML, MT + PH + 17, PW, TextAlignment.Center);
            Label("Puissance envoyée (%)", 4, 2, 200, TextAlignment.Left);

            // repère "sans correction" (diagonale)
            _c.Children.Add(new Line { X1 = Cx(0), Y1 = Cy(0), X2 = Cx(100), Y2 = Cy(100), Stroke = Kit.B(Color.FromRgb(0x3A, 0x3A, 0x3A)), StrokeThickness = 1, IsHitTestVisible = false });

            var line = new Polyline { Stroke = Kit.B(Kit.Accent), StrokeThickness = 3, IsHitTestVisible = false, Points = new PointCollection() };
            for (int k = 0; k <= 100; k++) line.Points.Add(new Point(Cx(k), Cy(ResponseCurve.Eval(pts, k))));
            _c.Children.Add(line);

            for (int i = 0; i < pts.Count; i++)
            {
                bool hot = i == _hover || i == _drag;
                double r = hot ? PtR + 2 : PtR;
                var d = new Border
                {
                    Width = 2 * r, Height = 2 * r, CornerRadius = new CornerRadius(r), IsHitTestVisible = false,
                    Background = hot ? Kit.B(Kit.Accent) : Kit.B(Color.FromRgb(0xF2, 0xF2, 0xF2)),
                    BorderBrush = Kit.B(Color.FromRgb(0x0A, 0x0A, 0x0A)), BorderThickness = new Thickness(2)
                };
                Canvas.SetLeft(d, Cx(pts[i].X) - r); Canvas.SetTop(d, Cy(pts[i].Y) - r);
                _c.Children.Add(d);
            }
            _c.Children.Add(_live);
            PlaceLive();
        }

        void Label(string text, double x, double y, double w, TextAlignment a)
        {
            var t = new TextBlock { Text = text, Width = w, TextAlignment = a, FontSize = 10, Foreground = Kit.B(Kit.MutedC), FontFamily = AvixTheme.BodyFont, IsHitTestVisible = false };
            Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
            _c.Children.Add(t);
        }
    }
}
