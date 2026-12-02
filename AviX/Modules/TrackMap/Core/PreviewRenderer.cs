using System;

namespace Avix.TrackMap.Core
{
    /// <summary>Rendu 64x64 (BGRA) de ce que l'ecran affiche (trace + voitures), pour l'apercu des reglages. Logique pure, testable.</summary>
    public static class PreviewRenderer
    {
        public const int Size = 64;

        static void Put(byte[] px, int x, int y, Rgb c)
        {
            if (x < 0 || x >= Size || y < 0 || y >= Size) return;
            int o = (y * Size + x) * 4;
            px[o] = c.B; px[o + 1] = c.G; px[o + 2] = c.R; px[o + 3] = 255;
        }

        /// <summary>Indice du point du trace le plus proche (en frac, circulaire) de la position donnee.</summary>
        public static int NearestIndex(TrackPoint[] pts, ushort frac)
        {
            if (pts == null || pts.Length == 0) return -1;
            int lo = 0, hi = pts.Length - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (pts[mid].Frac < frac) lo = mid + 1; else hi = mid; }
            int best = lo;
            Func<int, int> d = i => { int x = Math.Abs(pts[i].Frac - frac); return Math.Min(x, 65536 - x); };
            if (lo > 0 && d(lo - 1) < d(best)) best = lo - 1;
            if (d(0) < d(best)) best = 0;
            if (d(pts.Length - 1) < d(best)) best = pts.Length - 1;
            return best;
        }

        public static byte[] Render(Preview pv, PluginSettings cfg, int s1End, int s2End)
        {
            var px = new byte[Size * Size * 4];
            for (int i = 3; i < px.Length; i += 4) px[i] = 255;
            if (pv == null || pv.Points == null || pv.Points.Length == 0) return px;
            Rgb track = Rgb.Parse(cfg.TrackColor, new Rgb(0x46, 0x4A, 0x5A));
            var pts = pv.Points;
            foreach (var p in pts) Put(px, p.X, p.Y, track);
            var light = new Rgb(190, 190, 200);
            foreach (int b in new[] { s1End, s2End })
            {
                int k = NearestIndex(pts, (ushort)b); if (k >= 0) Put(px, pts[k].X, pts[k].Y, light);
            }
            Put(px, pts[0].X, pts[0].Y, new Rgb(255, 255, 255));
            var f = pv.Frame;
            if (f == null || f.Cars == null) return px;
            Rgb player = Rgb.Parse(cfg.PlayerColor, new Rgb(0xC1, 0xC1, 0x07)), rival = Rgb.Parse(cfg.RivalColor, new Rgb(0xFF, 0, 0xC8));
            int px0 = -1, py0 = -1, rx0 = -1, ry0 = -1;
            foreach (var c in f.Cars)
            {
                int k = NearestIndex(pts, c.Frac); if (k < 0) continue;
                int x = pts[k].X, y = pts[k].Y;
                if ((c.St & Proto.StPlayer) != 0) { px0 = x; py0 = y; continue; }
                if ((c.St & Proto.StRival) != 0) { rx0 = x; ry0 = y; continue; }
                Rgb col = Rgb.Parse(cfg.ClassColors[Math.Min(7, (int)c.Cls)], new Rgb(160, 160, 160));
                if ((c.St & Proto.StPit) != 0) col = new Rgb((byte)(col.R * 3 / 10), (byte)(col.G * 3 / 10), (byte)(col.B * 3 / 10));
                Put(px, x, y, col);
            }
            if (rx0 >= 0) for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++) Put(px, rx0 + dx, ry0 + dy, rival);
            if (px0 >= 0)
            {
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) Put(px, px0 + dx, py0 + dy, player);
            }
            return px;
        }
    }
}
