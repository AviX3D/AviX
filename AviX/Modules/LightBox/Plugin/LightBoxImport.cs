// Import d'une image (PNG, JPG, BMP) ou d'un GIF anime pour le studio LightBox : chaque image est reduite a la taille
// de la LightBox (8 x 8 ou 16 x 8) par moyenne de zones (LbImage.Downscale, teste sous Linux). GIF : vitesse reprise du fichier.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Avix.LightBox.Core;

namespace Avix.LightBox
{
    internal static class LightBoxImport
    {
        const int Work = 128;                   // l'image est d'abord ramenee a 128 px max (rapide, meme pour un gros GIF)

        public static List<string> Load(string path, int width, bool cover, out double fps)
        {
            fps = 6;
            var frames = new List<string>();
            try
            {
                using (var img = Image.FromFile(path))
                {
                    int n = 1;
                    FrameDimension dim = null;
                    if (Array.IndexOf(img.FrameDimensionsList, FrameDimension.Time.Guid) >= 0) { dim = FrameDimension.Time; n = Math.Max(1, img.GetFrameCount(dim)); }
                    fps = GifFps(img, n);
                    double k = Math.Min(1.0, (double)Work / Math.Max(img.Width, img.Height));
                    int w = Math.Max(1, (int)Math.Round(img.Width * k)), h = Math.Max(1, (int)Math.Round(img.Height * k));
                    int step = n > LbCreation.MaxFrames ? (int)Math.Ceiling((double)n / LbCreation.MaxFrames) : 1;   // GIF tres long : une image sur deux...
                    if (step > 1) fps = Math.Max(0.5, fps / step);
                    for (int i = 0; i < n && frames.Count < LbCreation.MaxFrames; i += step)
                    {
                        if (dim != null) img.SelectActiveFrame(dim, i);
                        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                        {
                            using (var g = Graphics.FromImage(bmp))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.Clear(System.Drawing.Color.Transparent);
                                g.DrawImage(img, 0, 0, w, h);
                            }
                            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                            var bytes = new byte[w * h * 4];
                            try
                            {
                                for (int y = 0; y < h; y++) Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), bytes, y * w * 4, w * 4);
                            }
                            finally { bmp.UnlockBits(data); }
                            var px = LbImage.Downscale(bytes, w, h, width, 8, cover, 12);
                            frames.Add(LbImage.ToFrame(px, width));
                        }
                    }
                }
            }
            catch (Exception ex) { SimHub.Logging.Current.Error("AVIX LightBox import image : " + ex.Message); }
            return frames;
        }

        /// <summary>Vitesse d'un GIF : delai moyen des images (propriete 0x5100, en 1/100 s).</summary>
        static double GifFps(Image img, int n)
        {
            try
            {
                if (n <= 1) return 6;
                foreach (var p in img.PropertyItems)
                {
                    if (p.Id != 0x5100 || p.Value == null || p.Value.Length < 4) continue;
                    double total = 0; int c = 0;
                    for (int i = 0; i + 3 < p.Value.Length && c < n; i += 4, c++) { int d = BitConverter.ToInt32(p.Value, i); total += d <= 1 ? 10 : d; }
                    if (c > 0 && total > 0) return Math.Max(0.5, Math.Min(30, 100.0 * c / total));
                }
            }
            catch (Exception) { }
            return 10;
        }
    }
}
