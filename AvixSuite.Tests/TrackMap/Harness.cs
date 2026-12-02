using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    static class T
    {
        static int _fail, _ok;
        public static void True(bool c, string name) { if (c) { _ok++; Console.WriteLine("  ok   " + name); } else { _fail++; Console.WriteLine("  FAIL " + name); } }
        public static void Near(double a, double b, double tol, string name) { True(Math.Abs(a - b) <= tol, name + " (" + a.ToString("0.###") + " ~ " + b.ToString("0.###") + ")"); }
        public static void Eq(string expected, string actual, string name)
        {
            if (expected == actual) { _ok++; Console.WriteLine("  ok   " + name); }
            else { _fail++; Console.WriteLine("  FAIL " + name + "\n         attendu : " + expected + "\n         obtenu  : " + actual); }
        }
        public static void Section(string s) { Console.WriteLine("\n== " + s); }
        public static int Done() { Console.WriteLine("\n" + _ok + " OK, " + _fail + " echec(s)"); return _fail == 0 ? 0 : 1; }

        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", ""); }
        public static byte[] FromHex(string h) { var r = new byte[h.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(h.Substring(2 * i, 2), 16); return r; }

        public static bool WaitUntil(Func<bool> c, int ms)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end) { if (c()) return true; Thread.Sleep(5); }
            return c();
        }
    }

    // ------------------------------------------------------------------ generateurs de trace
    static class Tracks
    {
        /// <summary>Echantillons (x,z,frac) le long d'une polyligne fermee, frac = abscisse curviligne / longueur. Premier echantillon a frac 0.</summary>
        public static List<Sample> FromPolyline(IList<double[]> v, int count, double noise = 0, int seed = 1)
        {
            int n = v.Count; var cum = new double[n + 1];
            for (int i = 0; i < n; i++) { var a = v[i]; var b = v[(i + 1) % n]; cum[i + 1] = cum[i] + Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1])); }
            double total = cum[n]; var rnd = new Random(seed);
            var res = new List<Sample>();
            int seg = 0;
            for (int k = 0; k < count; k++)
            {
                double f = (double)k / count, d = f * total;
                while (cum[seg + 1] < d) seg++;
                var a = v[seg]; var b = v[(seg + 1) % n];
                double t = (d - cum[seg]) / Math.Max(1e-9, cum[seg + 1] - cum[seg]);
                double x = a[0] + (b[0] - a[0]) * t, z = a[1] + (b[1] - a[1]) * t;
                if (noise > 0) { x += (rnd.NextDouble() - 0.5) * 2 * noise; z += (rnd.NextDouble() - 0.5) * 2 * noise; }
                res.Add(new Sample(x, z, f));
            }
            return res;
        }

        public static List<double[]> Ellipse(double a, double b, double rotDeg, int n = 720)
        {
            var l = new List<double[]>(); double r = rotDeg * Math.PI / 180;
            for (int i = 0; i < n; i++) { double t = 2 * Math.PI * i / n; double x = a * Math.Cos(t), z = b * Math.Sin(t); l.Add(new[] { 100 + x * Math.Cos(r) - z * Math.Sin(r), 200 + x * Math.Sin(r) + z * Math.Cos(r) }); }
            return l;
        }

        public static List<double[]> Resample(IList<double[]> v, int n) { return v.ToList(); }

        /// <summary>Ovale deforme : ellipse 1200 x 500 m + bosse, tournee de 30 deg, decalee dans le monde.</summary>
        public static List<double[]> DeformedOval(double a = 1200, double b = 500, double rotDeg = 30, int n = 720)
        {
            var l = new List<double[]>(); double r = rotDeg * Math.PI / 180;
            for (int i = 0; i < n; i++)
            {
                double t = 2 * Math.PI * i / n;
                double x = a * Math.Cos(t) * (1 + 0.12 * Math.Cos(3 * t)) + 90 * Math.Sin(2 * t);
                double z = b * Math.Sin(t) * (1 - 0.1 * Math.Sin(2 * t)) + 70 * Math.Cos(3 * t);
                l.Add(new[] { 5000 + x * Math.Cos(r) - z * Math.Sin(r), -3000 + x * Math.Sin(r) + z * Math.Cos(r) });
            }
            return l;
        }

        /// <summary>Trace avec une epingle : longue ligne droite, epingle (demi-cercle), retour parallele a legsGap metres, puis boucle large.</summary>
        public static List<double[]> Hairpin(double legsGap)
        {
            var l = new List<double[]>();
            double R = legsGap / 2;
            // aller : (0,0) -> (2000,0)
            for (double x = 0; x < 2000; x += 20) l.Add(new[] { x, 0.0 });
            // epingle : demi-cercle centre (2000, R)
            for (int i = 0; i <= 30; i++) { double t = -Math.PI / 2 + Math.PI * i / 30; l.Add(new[] { 2000 + R * Math.Cos(t), R + R * Math.Sin(t) }); }
            // retour parallele jusqu'a x = 700
            for (double x = 2000; x > 700; x -= 20) l.Add(new[] { x, legsGap });
            // grande boucle de retour vers le depart (par le "haut")
            for (int i = 0; i <= 40; i++) { double t = Math.PI * i / 40; l.Add(new[] { 700 - 700 * Math.Sin(t) * 0.9, legsGap + 600 * (1 - Math.Cos(t)) / 2 * 1.0 }); }
            // fermeture vers (0,0)
            for (int i = 1; i <= 15; i++) l.Add(new[] { 70 - 70.0 * i / 15, legsGap + 600 - (legsGap + 600) * i / 15.0 });
            return l;
        }

        public static double SignedArea(TrackPoint[] p)
        {
            double a = 0;
            for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += (double)p[i].X * q.Y - (double)q.X * p[i].Y; }
            return a / 2;
        }
    }
}
