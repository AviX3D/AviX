using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    static class GeometryTests
    {
        public static string Ascii(TrackPoint[] p)
        {
            var g = new char[64][]; for (int y = 0; y < 64; y++) { g[y] = new string('.', 64).ToCharArray(); }
            for (int i = 0; i < p.Length; i++) g[p[i].Y][p[i].X] = i == 0 ? 'S' : '#';
            var sb = new StringBuilder();
            for (int y = 10; y < 63; y++) sb.AppendLine(new string(g[y], 0, 64));
            return sb.ToString();
        }

        static void CheckTrack(string name, BuildResult r, bool expectNoBreaks, int minWidth = 56)
        {
            T.True(r.Ok, name + " : rasterisation reussie" + (r.Ok ? "" : " (" + r.Failure + ")"));
            if (!r.Ok) return;
            var p = r.Points;
            string err;
            T.True(TrackBuilder.ValidatePoints(p, out err), name + " : pixels distincts, dans la zone x 2..61 / y 12..61, frac non decroissant, index 0 a frac 0" + (err == null ? "" : " (" + err + ")"));
            if (expectNoBreaks) T.True(TrackBuilder.CountBreaks(p) == 0, name + " : boucle fermee 8-connexe (" + p.Length + " points, 0 rupture)");
            else T.True(p.Length > 20, name + " : " + p.Length + " points, " + TrackBuilder.CountBreaks(p) + " rupture(s) signalee(s)");
            T.True(p.Length <= Proto.MaxPoints, name + " : <= 1024 points");
            int minX = p.Min(q => q.X), maxX = p.Max(q => q.X), minY = p.Min(q => q.Y), maxY = p.Max(q => q.Y);
            T.True((maxX - minX >= minWidth) || (maxY - minY >= minWidth - 10), name + " : remplit la zone (largeur " + (maxX - minX + 1) + ", hauteur " + (maxY - minY + 1) + ")");
            T.True(p[p.Length - 1].Frac > 60000, name + " : le dernier point est proche de frac 1.0 (" + p[p.Length - 1].Frac + ")");
            // le tour est parcouru dans l'ordre des frac : somme des sauts de frac = presque 1
            T.True(p.Select((q, i) => i == 0 ? 0 : q.Frac - p[i - 1].Frac).Max() < 6000, name + " : pas de trou de frac superieur a 9 % du tour");
        }

        public static void Run()
        {
            T.Section("Rasterisation : ovale deforme");
            var oval = Tracks.FromPolyline(Tracks.DeformedOval(), 1800, 0.3);
            var r1 = TrackBuilder.Build(oval, 0, false);
            CheckTrack("ovale", r1, true);
            Console.WriteLine(Ascii(r1.Points));
            // chaque quart de tour tombe sur un pixel different et loin des autres
            var idx = new[] { 0, 16384, 32768, 49152 }.Select(f => PreviewRenderer.NearestIndex(r1.Points, (ushort)f)).ToArray();
            double minD = 1e9;
            for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) { double dx = r1.Points[idx[i]].X - r1.Points[idx[j]].X, dy = r1.Points[idx[i]].Y - r1.Points[idx[j]].Y; minD = Math.Min(minD, Math.Sqrt(dx * dx + dy * dy)); }
            T.True(minD > 12, "ovale : les 4 quarts de tour sont a des endroits distincts (distance mini " + minD.ToString("0.0") + " px)");

            T.Section("Rasterisation : trace avec epingle");
            var hp = Tracks.FromPolyline(Tracks.Hairpin(130), 2500, 0.2);
            var r2 = TrackBuilder.Build(hp, 0, false);
            CheckTrack("epingle (branches a 130 m)", r2, true);
            Console.WriteLine(Ascii(r2.Points));
            var hp2 = Tracks.FromPolyline(Tracks.Hairpin(25), 2500, 0.1);
            var r3 = TrackBuilder.Build(hp2, 0, false);
            CheckTrack("epingle serree (branches a 25 m = moins d'1 pixel)", r3, false, 50);
            Console.WriteLine(Ascii(r3.Points));
            T.True(r3.Breaks <= 2, "epingle serree : au plus 2 ruptures de continuite apres decalage de pixels (" + r3.Breaks + ")");

            T.Section("Rotation automatique, rotation manuelle, miroir");
            // ellipse tres allongee (3000 x 500), verticale dans le monde : la zone 60 x 50 px est mieux remplie en diagonale
            var el = Tracks.FromPolyline(Tracks.DeformedOval(1500, 250, 90, 600), 1500, 0);
            var u = el.Select(s => s.X).ToArray(); var v = el.Select(s => -s.Z).ToArray();
            double auto = TrackBuilder.ChooseAutoAngle(u, v);
            var ra = TrackBuilder.Build(el, 0, false);
            int w = ra.Points.Max(q => q.X) - ra.Points.Min(q => q.X) + 1, hgt = ra.Points.Max(q => q.Y) - ra.Points.Min(q => q.Y) + 1;
            T.True(ra.Ok && w >= 58 && hgt >= 48, "rotation auto : l'ellipse verticale est mise en diagonale et remplit la zone (" + w + " x " + hgt + " px, angle " + auto + " deg)");
            double sBest = Scale(u, v, auto), s0 = Scale(u, v, 0);
            T.True(sBest > s0 * 1.25, "rotation auto : echelle nettement meilleure que sans rotation (" + sBest.ToString("0.0000") + " > " + s0.ToString("0.0000") + ")");
            bool optimal = true;
            for (int a2 = 0; a2 < 180; a2++) if (Scale(u, v, a2) > sBest * (1 + 1e-6)) { optimal = false; break; }
            T.True(optimal, "rotation auto : aucun angle entier de 0 a 179 deg ne fait mieux (optimum)");
            // ellipse trapue (3000 x 2200), verticale dans le monde : l'optimum est de la mettre a plat
            var fat = Tracks.FromPolyline(Tracks.Ellipse(1500, 1100, 90, 600), 1500, 0);
            var rf = TrackBuilder.Build(fat, 0, false);
            int wf = rf.Points.Max(q => q.X) - rf.Points.Min(q => q.X) + 1, hf = rf.Points.Max(q => q.Y) - rf.Points.Min(q => q.Y) + 1;
            T.True(rf.Ok && wf >= 58 && hf >= 40, "rotation auto : ellipse trapue verticale remise a l'horizontale, pleine largeur (" + wf + " x " + hf + " px)");
            var rq = TrackBuilder.Build(el, 1, false);
            T.True(rq.Ok && Corr(rq.Points) * Corr(ra.Points) < 0, "rotation manuelle +90 deg : la diagonale passe de \\ a / (correlation x/y " + Corr(ra.Points).ToString("0.00") + " -> " + Corr(rq.Points).ToString("0.00") + ")");
            var rqf = TrackBuilder.Build(fat, 1, false);
            int hq = rqf.Points.Max(q => q.Y) - rqf.Points.Min(q => q.Y) + 1;
            T.True(rqf.Ok && hq >= 48, "rotation manuelle +90 deg de l'ellipse trapue : devient verticale (hauteur " + hq + ")");
            var rq2 = TrackBuilder.Build(el, 2, false);
            int w2 = rq2.Points.Max(q => q.X) - rq2.Points.Min(q => q.X) + 1;
            T.True(rq2.Ok && w2 >= 58 && Corr(rq2.Points) * Corr(ra.Points) > 0, "rotation manuelle +180 deg : meme diagonale que 0 deg, parcours en sens oppose de lecture");
            T.True(Tracks.SignedArea(ra.Points) * Tracks.SignedArea(rq.Points) > 0 && Tracks.SignedArea(ra.Points) * Tracks.SignedArea(rq2.Points) > 0, "rotations : le sens de parcours est conserve");
            var rm = TrackBuilder.Build(el, 0, true);
            T.True(rm.Ok && Tracks.SignedArea(rm.Points) * Tracks.SignedArea(ra.Points) < 0, "miroir : le sens de parcours est inverse (image miroir)");
            var rm2 = TrackBuilder.Build(oval, 0, true); var rn2 = TrackBuilder.Build(oval, 0, false);
            T.True(rm2.Ok && TrackBuilder.ValidatePoints(rm2.Points, out _) && !rm2.Points.Select(p => p.X * 64 + p.Y).SequenceEqual(rn2.Points.Select(p => p.X * 64 + p.Y)), "miroir de l'ovale : valide et different");
            // le rendu de la rotation 90 deg est valide pour l'ovale
            for (int k = 0; k < 4; k++) { var rk = TrackBuilder.Build(oval, k, k % 2 == 1); string err; T.True(rk.Ok && TrackBuilder.ValidatePoints(rk.Points, out err) && TrackBuilder.CountBreaks(rk.Points) == 0, "ovale rotation " + (90 * k) + " deg" + (k % 2 == 1 ? " + miroir" : "") + " : valide et connexe"); }

            T.Section("Cas limites de la rasterisation");
            var tiny = new List<Sample>(); for (int i = 0; i < 50; i++) tiny.Add(new Sample(i * 0.001, 0, i / 50.0));
            T.True(!TrackBuilder.Build(tiny, 0, false).Ok || TrackBuilder.Build(tiny, 0, false).Points.Length >= 8, "trace degenere (ligne) : pas d'exception");
            var nan = oval.ToList(); nan[10] = new Sample(double.NaN, 0, 0.01);
            T.True(!TrackBuilder.Build(nan, 0, false).Ok, "echantillon NaN : refuse proprement");
            T.True(!TrackBuilder.Build(new List<Sample>(), 0, false).Ok, "aucun echantillon : refuse");
            var flat = Enumerable.Range(0, 100).Select(i => new Sample(5, 5, i / 100.0)).ToList();
            T.True(!TrackBuilder.Build(flat, 0, false).Ok, "coordonnees constantes : refuse");
            var late = oval.Select(s => new Sample(s.X, s.Z, 0.2 + 0.8 * s.F)).ToList();
            T.True(!TrackBuilder.Build(late, 0, false).Ok, "premier echantillon loin de la ligne : refuse");
            // grand circuit tres sinueux : plafond de 1024 points respecte
            var wiggly = new List<double[]>(); for (int i = 0; i < 2000; i++) { double t = 2 * Math.PI * i / 2000; double rr = 1000 + 300 * Math.Sin(23 * t) + 100 * Math.Sin(61 * t); wiggly.Add(new[] { rr * Math.Cos(t), rr * Math.Sin(t) }); }
            var rw = TrackBuilder.Build(Tracks.FromPolyline(wiggly, 4000), 0, false);
            T.True(rw.Ok && rw.Points.Length <= 1024 && TrackBuilder.ValidatePoints(rw.Points, out _), "trace tres sinueux : valide et <= 1024 points (" + (rw.Ok ? rw.Points.Length.ToString() : rw.Failure) + ")");
        }

        static double Corr(TrackPoint[] p)
        {
            double mx = p.Average(q => (double)q.X), my = p.Average(q => (double)q.Y), sxy = 0, sxx = 0, syy = 0;
            foreach (var q in p) { sxy += (q.X - mx) * (q.Y - my); sxx += (q.X - mx) * (q.X - mx); syy += (q.Y - my) * (q.Y - my); }
            return sxy / Math.Sqrt(sxx * syy);
        }

        static double Scale(double[] u, double[] v, double deg)
        {
            double r = deg * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
            double x0 = 1e18, x1 = -1e18, y0 = 1e18, y1 = -1e18;
            for (int i = 0; i < u.Length; i++) { double x = u[i] * c - v[i] * s, y = u[i] * s + v[i] * c; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            return Math.Min(TrackBuilder.FitW / (x1 - x0), TrackBuilder.FitH / (y1 - y0));
        }
    }
}
