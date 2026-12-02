using System;
using System.Collections.Generic;

namespace Avix.TrackMap.Core
{
    public struct Sample
    {
        public double X, Z, F;   // coordonnees monde (plan sol) et position sur le tour 0..1
        public Sample(double x, double z, double f) { X = x; Z = z; F = f; }
    }

    public sealed class BuildResult
    {
        public TrackPoint[] Points = new TrackPoint[0];
        public double AutoAngleDeg;
        public double Scale;            // pixels par unite monde
        public int Breaks;              // nombre de ruptures de connexite (0 = boucle 8-connexe parfaite)
        public string Failure;          // null si OK
        public bool Ok { get { return Failure == null; } }
    }

    /// <summary>
    /// Geometrie du trace : rotation automatique optimale, rotation/miroir manuels, rasterisation en pixels
    /// distincts et connexes dans la zone x 2..61, y 12..61 (SPEC 3.3 et 4).
    /// </summary>
    public static class TrackBuilder
    {
        // Etendue (en pixels, centres de pixels) disponible dans la zone : 60 colonnes -> 59, 50 lignes -> 49.
        public const int FitW = Proto.ZoneX1 - Proto.ZoneX0, FitH = Proto.ZoneY1 - Proto.ZoneY0;
        public const double CenterX = (Proto.ZoneX0 + Proto.ZoneX1) / 2.0, CenterY = (Proto.ZoneY0 + Proto.ZoneY1) / 2.0;
        const double Step = 0.35;   // pas d'echantillonnage de la polyligne (< 1 px => connexite garantie sans decalage)

        /// <summary>Angle (degres, 0..179) qui maximise l'echelle d'ajustement dans la zone 60 x 50 px. Egalite : plus petit angle.</summary>
        public static double ChooseAutoAngle(double[] u, double[] v)
        {
            double best = -1, bestAngle = 0;
            for (int a = 0; a < 180; a++)
            {
                double s = FitScale(u, v, a);
                if (s > best * (1 + 1e-9) + 1e-12) { best = s; bestAngle = a; }
            }
            return bestAngle;
        }

        static double FitScale(double[] u, double[] v, double angleDeg)
        {
            double r = angleDeg * Math.PI / 180.0, c = Math.Cos(r), s = Math.Sin(r);
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
            for (int i = 0; i < u.Length; i++)
            {
                double x = u[i] * c - v[i] * s, y = u[i] * s + v[i] * c;
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
            }
            double bw = Math.Max(x1 - x0, 1e-9), bh = Math.Max(y1 - y0, 1e-9);
            return Math.Min(FitW / bw, FitH / bh);
        }

        /// <summary>Echantillons (x,z,frac) -> pixels. quarterTurns : rotation manuelle (x 90 deg, 0..3) ajoutee a la rotation automatique.</summary>
        public static BuildResult Build(IList<Sample> samples, int quarterTurns, bool mirror)
        {
            var res = new BuildResult();
            if (samples == null || samples.Count < 8) { res.Failure = "Trop peu d'echantillons."; return res; }
            int n = samples.Count;
            var u = new double[n]; var v = new double[n]; var f = new double[n];
            double prev = 0;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                if (double.IsNaN(s.X) || double.IsNaN(s.Z) || double.IsNaN(s.F) || double.IsInfinity(s.X) || double.IsInfinity(s.Z))
                { res.Failure = "Echantillon invalide (NaN)."; return res; }
                u[i] = mirror ? -s.X : s.X;       // ecran : x vers la droite
                v[i] = -s.Z;                      // ecran : y vers le bas, donc le nord (+z) est en haut
                double ff = Math.Max(0, Math.Min(1, s.F)); if (ff < prev) ff = prev; prev = ff; f[i] = ff;
            }
            if (f[0] > 0.05) { res.Failure = "Le premier echantillon n'est pas pres de la ligne."; return res; }
            f[0] = 0;

            double auto = ChooseAutoAngle(u, v);
            res.AutoAngleDeg = auto;
            double total = (auto + 90.0 * (((quarterTurns % 4) + 4) % 4)) * Math.PI / 180.0;
            double c = Math.Cos(total), sn = Math.Sin(total);
            var x = new double[n]; var y = new double[n];
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                x[i] = u[i] * c - v[i] * sn; y[i] = u[i] * sn + v[i] * c;
                if (x[i] < x0) x0 = x[i]; if (x[i] > x1) x1 = x[i]; if (y[i] < y0) y0 = y[i]; if (y[i] > y1) y1 = y[i];
            }
            double bw = x1 - x0, bh = y1 - y0;
            if (bw < 1e-6 && bh < 1e-6) { res.Failure = "Trace de taille nulle (coordonnees constantes)."; return res; }
            double sc = Math.Min(FitW / Math.Max(bw, 1e-9), FitH / Math.Max(bh, 1e-9));
            res.Scale = sc;
            double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
            for (int i = 0; i < n; i++) { x[i] = CenterX + (x[i] - mx) * sc; y[i] = CenterY + (y[i] - my) * sc; }

            // essais : plusieurs echelles / decalages sous-pixel pour eviter les collisions de pixels (epingles serrees)
            double[] adjs = { 1.0, 0.97, 0.94, 0.91, 0.88, 0.84, 0.80, 0.75, 0.70, 0.64 };
            double[][] offs = { new[] { 0.0, 0.0 }, new[] { 0.3, 0.3 }, new[] { -0.3, 0.3 }, new[] { 0.3, -0.3 }, new[] { -0.3, -0.3 } };
            TrackPoint[] best = null; int bestBreaks = int.MaxValue;
            foreach (double adj in adjs)
            {
                foreach (var o in offs)
                {
                    int br; TrackPoint[] pts = Raster(x, y, f, adj, o[0], o[1], out br);
                    if (pts.Length > Proto.MaxPoints || pts.Length < 8) continue;
                    if (br < bestBreaks) { best = pts; bestBreaks = br; }
                    if (br == 0) break;
                }
                if (bestBreaks == 0) break;
            }
            if (best == null) { res.Failure = "Rasterisation impossible (trace trop petit ou trop complexe)."; return res; }
            res.Points = best; res.Breaks = bestBreaks;
            return res;
        }

        // ------------------------------------------------------------------------------------------ rasterisation

        sealed class Raster_
        {
            public readonly bool[,] Used = new bool[64, 64];
            public readonly List<int> X = new List<int>(), Y = new List<int>();
            public readonly List<double> F = new List<double>();
            int _idealX = -1, _idealY = -1;

            static int Clamp(int v, int a, int b) { return v < a ? a : (v > b ? b : v); }

            public void Feed(double px, double py, double f)
            {
                int ix = Clamp((int)Math.Round(px, MidpointRounding.AwayFromZero), Proto.ZoneX0, Proto.ZoneX1);
                int iy = Clamp((int)Math.Round(py, MidpointRounding.AwayFromZero), Proto.ZoneY0, Proto.ZoneY1);
                if (X.Count == 0) { Add(ix, iy, f); _idealX = ix; _idealY = iy; return; }
                if (ix == _idealX && iy == _idealY) return;      // meme pixel ideal que l'echantillon precedent
                _idealX = ix; _idealY = iy;
                int lx = X[X.Count - 1], ly = Y[Y.Count - 1];
                if (ix == lx && iy == ly) return;
                if (X.Count >= 8 && ix == X[0] && iy == Y[0]) return;   // retour sur le pixel de depart : fermeture de la boucle
                bool adj = Math.Abs(ix - lx) <= 1 && Math.Abs(iy - ly) <= 1;
                if (!Used[ix, iy])
                {
                    if (adj) { Add(ix, iy, f); return; }
                    Nudge(px, py, f);               // ideal non adjacent (suite d'un decalage precedent)
                    return;
                }
                if (IsRecent(ix, iy)) return;       // gigue locale : on reste sur le pixel recent
                Nudge(px, py, f);                   // collision avec une autre partie du trace : on se decale d'un pixel
            }

            bool IsRecent(int ix, int iy)
            {
                int n = X.Count;
                for (int k = Math.Max(0, n - 4); k < n; k++) if (X[k] == ix && Y[k] == iy) return true;
                return false;
            }

            void Nudge(double px, double py, double f)
            {
                int lx = X[X.Count - 1], ly = Y[Y.Count - 1];
                double bestD = 1e9; int bx = -1, by = -1;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = lx + dx, ny = ly + dy;
                        if (nx < Proto.ZoneX0 || nx > Proto.ZoneX1 || ny < Proto.ZoneY0 || ny > Proto.ZoneY1 || Used[nx, ny]) continue;
                        double d = Math.Sqrt((nx - px) * (nx - px) + (ny - py) * (ny - py));
                        if (d < bestD) { bestD = d; bx = nx; by = ny; }
                    }
                if (bx >= 0 && bestD <= 1.9) Add(bx, by, f);
            }

            public void Add(int x, int y, double f) { X.Add(x); Y.Add(y); F.Add(f); Used[x, y] = true; }
        }

        static TrackPoint[] Raster(double[] x, double[] y, double[] f, double adj, double ox, double oy, out int breaks)
        {
            int n = x.Length;
            var ax = new double[n]; var ay = new double[n];
            for (int i = 0; i < n; i++)
            {
                ax[i] = CenterX + (x[i] - CenterX) * adj + ox;
                ay[i] = CenterY + (y[i] - CenterY) * adj + oy;
            }
            var r = new Raster_();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double fa = f[i], fb = (i == n - 1) ? Math.Max(1.0, fa) : f[j];
                double dx = ax[j] - ax[i], dy = ay[j] - ay[i];
                double len = Math.Sqrt(dx * dx + dy * dy);
                int k = Math.Max(1, (int)Math.Ceiling(len / Step));
                for (int s = 0; s < k; s++)
                {
                    double t = (double)s / k;
                    r.Feed(ax[i] + dx * t, ay[i] + dy * t, fa + (fb - fa) * t);
                }
            }
            CloseLoop(r);
            int m = r.X.Count;
            var pts = new TrackPoint[m];
            int prev = 0;
            for (int i = 0; i < m; i++)
            {
                int fr = (int)Math.Round(Math.Max(0, Math.Min(1, r.F[i])) * 65535.0);
                if (fr < prev) fr = prev; prev = fr;
                pts[i] = new TrackPoint(r.X[i], r.Y[i], fr);
            }
            if (m > 0) pts[0].Frac = 0;
            breaks = CountBreaks(pts);
            return pts;
        }

        /// <summary>Relie le dernier pixel au premier par un plus court chemin de pixels libres (BFS court) si besoin.</summary>
        static void CloseLoop(Raster_ r)
        {
            int n = r.X.Count; if (n < 2) return;
            int fx = r.X[0], fy = r.Y[0], lx = r.X[n - 1], ly = r.Y[n - 1];
            if (Math.Abs(fx - lx) <= 1 && Math.Abs(fy - ly) <= 1) return;
            // BFS depuis le dernier pixel vers un voisin du premier, a travers les pixels libres, rayon max 8
            var prev = new Dictionary<int, int>();
            var q = new Queue<int>();
            int start = ly * 64 + lx; prev[start] = -1; q.Enqueue(start);
            int found = -1;
            while (q.Count > 0 && found < 0)
            {
                int cur = q.Dequeue(); int cx = cur % 64, cy = cur / 64;
                for (int dy = -1; dy <= 1 && found < 0; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < Proto.ZoneX0 || nx > Proto.ZoneX1 || ny < Proto.ZoneY0 || ny > Proto.ZoneY1) continue;
                        int id = ny * 64 + nx;
                        if (prev.ContainsKey(id) || r.Used[nx, ny]) continue;
                        if (Math.Abs(nx - lx) > 8 || Math.Abs(ny - ly) > 8) continue;
                        prev[id] = cur; q.Enqueue(id);
                        if (Math.Abs(nx - fx) <= 1 && Math.Abs(ny - fy) <= 1) { found = id; break; }
                    }
            }
            if (found < 0) return;
            var path = new List<int>();
            for (int c = found; c != start; c = prev[c]) path.Add(c);
            path.Reverse();
            double ff = r.F[n - 1];
            foreach (int id in path) r.Add(id % 64, id / 64, ff);
        }

        /// <summary>Nombre de paires consecutives (cycliques) de pixels non adjacents (distance de Chebyshev &gt; 1).</summary>
        public static int CountBreaks(TrackPoint[] p)
        {
            int br = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                if (Math.Abs(a.X - b.X) > 1 || Math.Abs(a.Y - b.Y) > 1) br++;
            }
            return br;
        }

        /// <summary>Verifie les invariants du protocole : zone, pixels distincts, frac non decroissant, index 0 a la ligne, 1..1024 points.</summary>
        public static bool ValidatePoints(TrackPoint[] p, out string error)
        {
            error = null;
            if (p == null || p.Length < 1 || p.Length > Proto.MaxPoints) { error = "nombre de points hors 1..1024"; return false; }
            var seen = new HashSet<int>();
            int prev = 0;
            for (int i = 0; i < p.Length; i++)
            {
                if (p[i].X < Proto.ZoneX0 || p[i].X > Proto.ZoneX1 || p[i].Y < Proto.ZoneY0 || p[i].Y > Proto.ZoneY1) { error = "point " + i + " hors zone"; return false; }
                if (!seen.Add(p[i].Y * 64 + p[i].X)) { error = "pixel en double (point " + i + ")"; return false; }
                if (p[i].Frac < prev) { error = "frac decroissant (point " + i + ")"; return false; }
                prev = p[i].Frac;
            }
            if (p[0].Frac != 0) { error = "le point 0 doit etre a frac 0"; return false; }
            return true;
        }
    }
}
