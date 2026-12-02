// STUB de PresentationCore (VERIFICATION UNIQUEMENT : le pack WPF / NuGet n'est pas accessible sous Linux).
// Fusion des stubs AvixBrakeCoach + AvixTrackMap, etendue a ce qu'utilise la page de la Button Box et la page de la suite.
// Signatures = API WPF publique (learn.microsoft.com). Color / ColorConverter sont FONCTIONNELS (utilises par la logique
// de la Button Box pendant les tests mono) ; le reste ne fait rien.
// Point, DispatcherTimer, DependencyObject... viennent du WindowsBase.dll de Mono (reference net48).
using System;
using System.IO;
namespace System.Windows
{
    public struct Thickness { public Thickness(double u) { Left = Top = Right = Bottom = u; } public Thickness(double l, double t, double r, double b) { Left = l; Top = t; Right = r; Bottom = b; } public double Left, Top, Right, Bottom; }
    public struct CornerRadius { public CornerRadius(double u) { TopLeft = TopRight = BottomRight = BottomLeft = u; } public double TopLeft, TopRight, BottomRight, BottomLeft; }
    public enum HorizontalAlignment { Left, Center, Right, Stretch }
    public enum VerticalAlignment { Top, Center, Bottom, Stretch }
    public enum TextWrapping { WrapWithOverflow, NoWrap, Wrap }
    public enum TextAlignment { Left, Right, Center, Justify }
    public enum Visibility { Visible, Hidden, Collapsed }
    public struct FontWeight { }
    public static class FontWeights { public static FontWeight Bold { get { return default(FontWeight); } } public static FontWeight Normal { get { return default(FontWeight); } } public static FontWeight SemiBold { get { return default(FontWeight); } } public static FontWeight ExtraBold { get { return default(FontWeight); } } public static FontWeight Black { get { return default(FontWeight); } } }
    public struct FontStyle { }
    public static class FontStyles { public static FontStyle Italic { get { return default(FontStyle); } } public static FontStyle Normal { get { return default(FontStyle); } } }
    public class RoutedEventArgs : EventArgs { public object Source { get; set; } public object OriginalSource { get; set; } public bool Handled { get; set; } }
    public delegate void RoutedEventHandler(object sender, RoutedEventArgs e);
    public class RoutedPropertyChangedEventArgs<T> : RoutedEventArgs { public T OldValue { get; set; } public T NewValue { get; set; } }
    public delegate void RoutedPropertyChangedEventHandler<T>(object sender, RoutedPropertyChangedEventArgs<T> e);
    public class UIElement : DependencyObject, System.Windows.Input.IInputElement
    {
        public event RoutedEventHandler LostFocus;
        public event System.Windows.Input.MouseButtonEventHandler MouseLeftButtonDown;
        public event System.Windows.Input.MouseButtonEventHandler MouseRightButtonUp;
        public event System.Windows.Input.MouseButtonEventHandler MouseRightButtonDown;
        public event System.Windows.Input.MouseEventHandler MouseMove;
        public event System.Windows.Input.KeyEventHandler KeyDown;
        public event System.Windows.Input.MouseWheelEventHandler MouseWheel;
        public bool CaptureMouse() { return true; }
        public void ReleaseMouseCapture() { }
        public bool IsMouseCaptured { get { return false; } }
        public bool Focus() { return true; }
        public event System.Windows.Input.MouseEventHandler MouseEnter;
        public event System.Windows.Input.MouseEventHandler MouseLeave;
        public event System.Windows.Input.MouseButtonEventHandler MouseLeftButtonUp;
        public event System.Windows.Input.MouseButtonEventHandler PreviewMouseLeftButtonDown;
        public event System.Windows.Input.MouseButtonEventHandler PreviewMouseLeftButtonUp;
        public event System.Windows.Input.MouseEventHandler LostMouseCapture;
        public bool IsEnabled { get; set; }
        public bool IsHitTestVisible { get; set; }
        public double Opacity { get; set; }
        public Visibility Visibility { get; set; }
        public System.Windows.Media.Effects.Effect Effect { get; set; }
    }
}
namespace System.Windows.Input
{
    public class Cursor { }
    public static class Cursors { public static Cursor Hand { get { return new Cursor(); } } public static Cursor Arrow { get { return new Cursor(); } } }
    public interface IInputElement { }
    public class MouseEventArgs : RoutedEventArgs { public System.Windows.Point GetPosition(IInputElement relativeTo) { return new System.Windows.Point(); } }
    public class MouseWheelEventArgs : MouseEventArgs { public int Delta { get; set; } }
    public delegate void MouseWheelEventHandler(object sender, MouseWheelEventArgs e);
    public class KeyEventArgs : RoutedEventArgs { public Key Key { get; set; } }
    public delegate void KeyEventHandler(object sender, KeyEventArgs e);
    public delegate void MouseEventHandler(object sender, MouseEventArgs e);
    public class MouseButtonEventArgs : MouseEventArgs { }
    public delegate void MouseButtonEventHandler(object sender, MouseButtonEventArgs e);
}
namespace System.Windows.Media
{
    public struct Color
    {
        public byte A, R, G, B;
        public static Color FromRgb(byte r, byte g, byte b) { return new Color { A = 255, R = r, G = g, B = b }; }
        public static Color FromArgb(byte a, byte r, byte g, byte b) { return new Color { A = a, R = r, G = g, B = b }; }
        public override string ToString() { return "#" + A.ToString("X2") + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); }
    }
    public static class Colors
    {
        public static Color Black { get { return Color.FromRgb(0, 0, 0); } }
        public static Color White { get { return Color.FromRgb(255, 255, 255); } }
        public static Color Transparent { get { return Color.FromArgb(0, 255, 255, 255); } }
    }
    /// <summary>Fonctionnel pour "#RGB", "#RRGGBB" et "#AARRGGBB" (le vrai WPF accepte aussi les noms de couleurs).</summary>
    public class ColorConverter
    {
        public static object ConvertFromString(string value)
        {
            if (value == null) throw new FormatException("null");
            string h = value.Trim();
            if (!h.StartsWith("#")) throw new FormatException(value);
            h = h.Substring(1);
            if (h.Length == 3) h = "FF" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
            else if (h.Length == 6) h = "FF" + h;
            if (h.Length != 8) throw new FormatException(value);
            uint v = Convert.ToUInt32(h, 16);
            return Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }
    }
    public class FontFamily
    {
        public FontFamily(string familyName) { Source = familyName; }
        public FontFamily(Uri baseUri, string familyName) { Source = familyName; }
        public string Source { get; private set; }
        public System.Collections.Generic.Dictionary<string, string> FamilyNames { get; } = new System.Collections.Generic.Dictionary<string, string>();
    }
    public static class Fonts { public static System.Collections.Generic.ICollection<FontFamily> SystemFontFamilies { get { return new System.Collections.Generic.List<FontFamily>(); } } }
    public class GlyphTypeface
    {
        public GlyphTypeface(Uri typefaceSource) { throw new NotSupportedException("stub"); }
        public System.Collections.Generic.IDictionary<System.Globalization.CultureInfo, string> FamilyNames { get { return null; } }
        public System.Collections.Generic.IDictionary<System.Globalization.CultureInfo, string> Win32FamilyNames { get { return null; } }
    }
    public enum BitmapScalingMode { Unspecified = 0, LowQuality = 1, HighQuality = 2, Linear = 1, Fant = 2, NearestNeighbor = 3 }
    public static class RenderOptions { public static void SetBitmapScalingMode(DependencyObject target, BitmapScalingMode bitmapScalingMode) { } }
    public enum Stretch { None, Fill, Uniform, UniformToFill }
    public abstract class Brush { public double Opacity { get; set; } public void Freeze() { } public bool IsFrozen { get { return false; } } }
    public class SolidColorBrush : Brush { public SolidColorBrush(Color c) { Color = c; } public Color Color { get; set; } }
    public sealed class GradientStop { public GradientStop(Color color, double offset) { Color = color; Offset = offset; } public Color Color { get; set; } public double Offset { get; set; } }
    public sealed class GradientStopCollection : System.Collections.Generic.List<GradientStop> { }
    public class LinearGradientBrush : Brush { public LinearGradientBrush(GradientStopCollection gradientStopCollection, Point startPoint, Point endPoint) { } public LinearGradientBrush(Color startColor, Color endColor, double angle) { } }
    public static class Brushes
    {
        public static Brush Transparent { get { return new SolidColorBrush(Colors.Transparent); } }
        public static Brush Gray { get { return new SolidColorBrush(Color.FromRgb(128, 128, 128)); } }
        public static Brush Red { get { return new SolidColorBrush(Color.FromRgb(255, 0, 0)); } }
        public static Brush Green { get { return new SolidColorBrush(Color.FromRgb(0, 128, 0)); } }
        public static Brush Orange { get { return new SolidColorBrush(Color.FromRgb(255, 165, 0)); } }
        public static Brush Black { get { return new SolidColorBrush(Colors.Black); } }
        public static Brush White { get { return new SolidColorBrush(Colors.White); } }
    }
    public abstract class ImageSource { public void Freeze() { } }
    public struct PixelFormat { }
    public static class PixelFormats { public static PixelFormat Bgra32 { get { return default(PixelFormat); } } }
    public class BitmapPalette { }
    public sealed class PointCollection : System.Collections.Generic.List<Point> { }
}
namespace System.Windows.Media.Effects
{
    public abstract class Effect { }
    public sealed class DropShadowEffect : Effect { public double BlurRadius { get; set; } public double ShadowDepth { get; set; } public double Opacity { get; set; } public System.Windows.Media.Color Color { get; set; } }
}
namespace System.Windows.Media.Imaging
{
    public class BitmapSource : System.Windows.Media.ImageSource
    {
        public int PixelWidth { get; protected set; }
        public int PixelHeight { get; protected set; }
        public static BitmapSource Create(int pixelWidth, int pixelHeight, double dpiX, double dpiY, System.Windows.Media.PixelFormat pixelFormat, System.Windows.Media.BitmapPalette palette, Array pixels, int stride) { return new BitmapSource { PixelWidth = pixelWidth, PixelHeight = pixelHeight }; }
    }
    public enum BitmapCacheOption { Default, OnDemand, OnLoad, None }
    public sealed class BitmapImage : BitmapSource
    {
        public BitmapCacheOption CacheOption { get; set; }
        public Stream StreamSource { get; set; }
        public void BeginInit() { }
        public void EndInit() { }
    }
}
