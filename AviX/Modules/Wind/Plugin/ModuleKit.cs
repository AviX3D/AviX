// Petits composants d'interface communs a AVIX Wind et AVIX LED Dash (WPF construit en code, pas de XAML).
// Charte avix3d.com : accent #C1C107, fond #0A0A0A, titres Orbitron, libelles Rajdhani, texte DM Sans (polices de repli : Segoe UI).
// AviX : ce fichier est maintenant branche sur le theme commun (Host/Theme*.cs) ; les vues n'ont pas change.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avix.Suite;

namespace Avix.Modules2
{
    /// <summary>
    /// AviX : rebranche sur le theme commun (Host/Theme.cs + Host/ThemeControls.cs). Memes signatures qu'avant :
    /// les vues Wind et LED Dash ne changent pas. Seule la presentation change (cartes, titres, etiquettes, boutons).
    /// </summary>
    internal static class Kit
    {
        public static readonly Color Accent = AvixTheme.Accent;
        public static readonly Color Bg = AvixTheme.Bg;
        public static readonly Color Card = AvixTheme.Surface;
        public static readonly Color TextC = AvixTheme.Text;
        public static readonly Color MutedC = AvixTheme.Muted;
        public static readonly Color Bad = AvixTheme.Error;
        public static readonly Color Good = AvixTheme.Ok;
        const string BarTag = "avix-kit-bar";

        public static Brush B(Color c) { return AvixTheme.Brush(c); }

        public static StackPanel Page()
        {
            var p = AvixUi.PageStack();
            p.Background = B(Bg);
            return p;
        }

        /// <summary>Titre de page : "AVIX" en jaune, le reste en blanc (Orbitron, capitales).</summary>
        public static TextBlock Title(string t)
        {
            var tb = new TextBlock { FontFamily = AvixTheme.TitleFont, FontSize = 26, FontWeight = FontWeights.ExtraBold, Foreground = B(AvixTheme.Text), Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            string u = (t ?? "").ToUpperInvariant();
            if (u.StartsWith("AVIX "))
            {
                tb.Inlines.Add(new System.Windows.Documents.Run("AVIX ") { Foreground = B(AvixTheme.Accent) });
                tb.Inlines.Add(new System.Windows.Documents.Run(u.Substring(5)));
            }
            else tb.Text = u;
            return tb;
        }

        public static TextBlock Hint(string t)
        {
            var tb = AvixUi.Body(t, true);
            tb.Margin = new Thickness(0, 2, 0, 6);
            return tb;
        }

        public static TextBlock Text(string t)
        {
            var tb = AvixUi.Body(t, false);
            tb.VerticalAlignment = VerticalAlignment.Center;
            return tb;
        }

        /// <summary>Carte avec titre ; ajoute les lignes dans le StackPanel renvoye. La 1re carte d'une page est precedee de la barre d'accent.</summary>
        public static StackPanel Section(StackPanel page, string title)
        {
            if (!(page.Tag is string && (string)page.Tag == BarTag))
            {
                page.Tag = BarTag;
                var bar = AvixUi.AccentBar();
                bar.Margin = new Thickness(0, 8, 0, 20);
                page.Children.Add(bar);
            }
            var inner = new StackPanel();
            var outer = new StackPanel();
            outer.Children.Add(AvixUi.SectionTitle(title, null));
            outer.Children.Add(inner);
            page.Children.Add(AvixUi.Card(outer));
            return inner;
        }

        public static StackPanel Row(string label, UIElement control, double labelWidth = 250)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            var l = AvixUi.Label(label);
            l.Width = labelWidth; l.Margin = new Thickness(0, 0, 12, 0);
            row.Children.Add(l);
            row.Children.Add(control);
            return row;
        }

        public static CheckBox Check(string text, bool value, Action<bool> set)
        {
            var c = new CheckBox { Content = text, Foreground = B(TextC), FontFamily = AvixTheme.BodyFont, Margin = new Thickness(0, 4, 0, 4), IsChecked = value };
            c.Click += (o, e) => set(c.IsChecked == true);
            return c;
        }

        public static Button Btn(string text, Action a)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 8, 8, 0) };
            var st = AvixTheme.NamedStyle("AvxSecondary");
            if (st != null) b.Style = st;
            b.Click += (o, e) => { try { a(); } catch (Exception ex) { SimHub.Logging.Current.Error("AVIX : " + ex.Message); } };
            return b;
        }

        /// <summary>Champ numerique (virgule ou point), valide en quittant la case ; l'objet Sanitize ensuite et on relit la valeur.</summary>
        public static TextBox Num(Func<double> get, Action<double> set, Action after, double width = 70)
        {
            var tb = new TextBox { Width = width, Text = Fmt(get()) };
            tb.LostFocus += (o, e) =>
            {
                double v;
                if (double.TryParse((tb.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v)) { set(v); if (after != null) after(); }
                tb.Text = Fmt(get());
            };
            return tb;
        }

        public static TextBox Str(Func<string> get, Action<string> set, Action after, double width = 120)
        {
            var tb = new TextBox { Width = width, Text = get() ?? "" };
            tb.LostFocus += (o, e) => { set((tb.Text ?? "").Trim()); if (after != null) after(); tb.Text = get() ?? ""; };
            return tb;
        }

        public static string Fmt(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public static Border Dot(double size)
        {
            return new Border { Width = size, Height = size, Margin = new Thickness(2), CornerRadius = new CornerRadius(size / 2), Background = B(AvixTheme.Surface2) };
        }

        public static void Paint(Border b, byte r, byte g, byte bl) { b.Background = new SolidColorBrush(Color.FromRgb(r, g, bl)); }
    }
}
