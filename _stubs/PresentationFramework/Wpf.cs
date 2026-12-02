// STUB de PresentationFramework (VERIFICATION UNIQUEMENT, voir PresentationCore/Wpf.cs).
// Seulement les membres utilises par les pages de reglages de la suite ; rien n'est fonctionnel.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
namespace System.Windows
{
    public class FrameworkElement : UIElement
    {
        public double Width { get; set; } = double.NaN;
        public double Height { get; set; } = double.NaN;
        public double MaxWidth { get; set; } = double.PositiveInfinity;
        public double MinWidth { get; set; }
        public double MaxHeight { get; set; } = double.PositiveInfinity;
        public double MinHeight { get; set; }
        public ResourceDictionary Resources { get; set; } = new ResourceDictionary();
        public Style Style { get; set; }
        public object DataContext { get; set; }
        public object TryFindResource(object resourceKey) { return Resources[resourceKey]; }
        public Thickness Margin { get; set; }
        public HorizontalAlignment HorizontalAlignment { get; set; }
        public VerticalAlignment VerticalAlignment { get; set; }
        public System.Windows.Input.Cursor Cursor { get; set; }
        public object ToolTip { get; set; }
        public object Tag { get; set; }
        public DependencyObject Parent { get { return null; } }
        public event RoutedEventHandler Loaded;
        public event RoutedEventHandler Unloaded;
    }
    public class Style { }
    public class ResourceDictionary
    {
        readonly Dictionary<object, object> _items = new Dictionary<object, object>();
        public System.Collections.ObjectModel.Collection<ResourceDictionary> MergedDictionaries { get; } = new System.Collections.ObjectModel.Collection<ResourceDictionary>();
        public object this[object key]
        {
            get { object v; if (_items.TryGetValue(key, out v)) return v; foreach (var m in MergedDictionaries) { var r = m[key]; if (r != null) return r; } return null; }
            set { _items[key] = value; }
        }
        public void Add(object key, object value) { _items[key] = value; }
    }
    public class Application : System.Windows.Threading.DispatcherObject { public static Application Current { get { return null; } } }
    public enum MessageBoxButton { OK = 0, OKCancel = 1, YesNoCancel = 3, YesNo = 4 }
    public enum MessageBoxImage { None = 0, Error = 16, Question = 32, Warning = 48, Information = 64 }
    public enum MessageBoxResult { None = 0, OK = 1, Cancel = 2, Yes = 6, No = 7 }
    public static class MessageBox
    {
        public static MessageBoxResult Show(string messageBoxText, string caption) { return MessageBoxResult.OK; }
        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button) { return MessageBoxResult.None; }
        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon) { return MessageBoxResult.None; }
    }
}
namespace System.Windows.Controls
{
    public class UIElementCollection : List<UIElement> { }
    public class Control : FrameworkElement
    {
        public Thickness Padding { get; set; }
        public Brush Background { get; set; }
        public Brush Foreground { get; set; }
        public Brush BorderBrush { get; set; }
        public Thickness BorderThickness { get; set; }
        public FontFamily FontFamily { get; set; }
        public double FontSize { get; set; }
        public FontWeight FontWeight { get; set; }
        public FontStyle FontStyle { get; set; }
    }
    public class ContentControl : Control { public object Content { get; set; } }
    public class UserControl : ContentControl { }
    public enum ScrollBarVisibility { Disabled, Auto, Hidden, Visible }
    public class ScrollViewer : ContentControl { public ScrollBarVisibility VerticalScrollBarVisibility { get; set; } public ScrollBarVisibility HorizontalScrollBarVisibility { get; set; } }
    public class Decorator : FrameworkElement { public UIElement Child { get; set; } }
    public class Border : Decorator
    {
        public Brush Background { get; set; }
        public Brush BorderBrush { get; set; }
        public Thickness BorderThickness { get; set; }
        public CornerRadius CornerRadius { get; set; }
        public Thickness Padding { get; set; }
    }
    public class Viewbox : Decorator { public Stretch Stretch { get; set; } }
    public enum Orientation { Horizontal, Vertical }
    public class Panel : FrameworkElement { public UIElementCollection Children { get; } = new UIElementCollection(); public Brush Background { get; set; } }
    public class StackPanel : Panel { public Orientation Orientation { get; set; } }
    public class WrapPanel : Panel { public Orientation Orientation { get; set; } }
    public class Canvas : Panel
    {
        public static void SetLeft(UIElement element, double length) { }
        public static void SetTop(UIElement element, double length) { }
    }
    public enum GridUnitType { Auto, Pixel, Star }
    public struct GridLength
    {
        public GridLength(double pixels) : this(pixels, GridUnitType.Pixel) { }
        public GridLength(double value, GridUnitType type) { Value = value; GridUnitType = type; }
        public double Value { get; private set; }
        public GridUnitType GridUnitType { get; private set; }
        public static GridLength Auto { get { return new GridLength(1, GridUnitType.Auto); } }
    }
    public class ColumnDefinition { public GridLength Width { get; set; } }
    public class RowDefinition { public GridLength Height { get; set; } }
    public class Grid : Panel
    {
        public List<ColumnDefinition> ColumnDefinitions { get; } = new List<ColumnDefinition>();
        public List<RowDefinition> RowDefinitions { get; } = new List<RowDefinition>();
        public static void SetColumn(UIElement element, int value) { }
        public static void SetRow(UIElement element, int value) { }
        public static void SetColumnSpan(UIElement element, int value) { }
    }
    public class TextBlock : FrameworkElement
    {
        public string Text { get; set; }
        public TextWrapping TextWrapping { get; set; }
        public TextAlignment TextAlignment { get; set; }
        public FontWeight FontWeight { get; set; }
        public FontStyle FontStyle { get; set; }
        public FontFamily FontFamily { get; set; }
        public double FontSize { get; set; }
        public Brush Foreground { get; set; }
        public Brush Background { get; set; }
        public double LineHeight { get; set; }
        public System.Windows.Documents.InlineCollection Inlines { get; } = new System.Windows.Documents.InlineCollection();
    }
    namespace Primitives
    {
        public class ButtonBase : ContentControl { public event RoutedEventHandler Click; }
        public class ToggleButton : ButtonBase { public bool? IsChecked { get; set; } public event RoutedEventHandler Checked; public event RoutedEventHandler Unchecked; }
        public class RangeBase : Control
        {
            public double Minimum { get; set; }
            public double Maximum { get; set; }
            public double Value { get; set; }
            public double SmallChange { get; set; }
            public double LargeChange { get; set; }
            public event RoutedPropertyChangedEventHandler<double> ValueChanged;
        }
    }
    public class Button : Primitives.ButtonBase { }
    public class CheckBox : Primitives.ToggleButton { }
    public class Slider : Primitives.RangeBase { public double TickFrequency { get; set; } public bool IsSnapToTickEnabled { get; set; } }
    public class TextChangedEventArgs : RoutedEventArgs { }
    public delegate void TextChangedEventHandler(object sender, TextChangedEventArgs e);
    public class TextBox : Control { public string Text { get; set; } public bool IsReadOnly { get; set; } public bool AcceptsReturn { get; set; } public TextWrapping TextWrapping { get; set; } public event TextChangedEventHandler TextChanged; }
    public class ItemCollection : List<object> { public new int Add(object o) { base.Add(o); return Count - 1; } }
    public class SelectionChangedEventArgs : RoutedEventArgs { }
    public delegate void SelectionChangedEventHandler(object sender, SelectionChangedEventArgs e);
    public class ItemsControl : Control
    {
        public static readonly DependencyProperty ItemsSourceProperty = null;
        public ItemCollection Items { get; } = new ItemCollection();
        public System.Collections.IEnumerable ItemsSource { get; set; }
        public string DisplayMemberPath { get; set; }
    }
    public class Selector : ItemsControl { public int SelectedIndex { get; set; } public object SelectedItem { get; set; } public event SelectionChangedEventHandler SelectionChanged; }
    public class ComboBox : Selector
    {
        public static readonly DependencyProperty IsEditableProperty = null;
        public static readonly DependencyProperty TextProperty = null;
        public bool IsEditable { get; set; }
        public string Text { get; set; }
    }
    public enum DataGridSelectionMode { Single, Extended }
    [Flags] public enum DataGridHeadersVisibility { None = 0, Column = 1, Row = 2, All = 3 }
    public enum DataGridLengthUnitType { Auto, Pixel, SizeToCells, SizeToHeader, Star }
    public struct DataGridLength
    {
        public DataGridLength(double pixels) : this(pixels, DataGridLengthUnitType.Pixel) { }
        public DataGridLength(double value, DataGridLengthUnitType type) { Value = value; UnitType = type; }
        public double Value { get; private set; }
        public DataGridLengthUnitType UnitType { get; private set; }
        public static implicit operator DataGridLength(double value) { return new DataGridLength(value); }
    }
    public abstract class DataGridColumn { public object Header { get; set; } public DataGridLength Width { get; set; } }
    public abstract class DataGridBoundColumn : DataGridColumn { public System.Windows.Data.BindingBase Binding { get; set; } }
    public class DataGridCheckBoxColumn : DataGridBoundColumn { }
    public class DataGridTextColumn : DataGridBoundColumn { }
    public class DataGridComboBoxColumn : DataGridColumn { public System.Collections.IEnumerable ItemsSource { get; set; } public System.Windows.Data.BindingBase SelectedItemBinding { get; set; } }
    public class DataGridTemplateColumn : DataGridColumn { public DataTemplate CellTemplate { get; set; } }
    public class DataGridCellEditEndingEventArgs : EventArgs { }
    public class DataGrid : Selector
    {
        public bool AutoGenerateColumns { get; set; }
        public bool CanUserAddRows { get; set; }
        public bool CanUserDeleteRows { get; set; }
        public bool CanUserSortColumns { get; set; }
        public DataGridSelectionMode SelectionMode { get; set; }
        public DataGridHeadersVisibility HeadersVisibility { get; set; }
        public System.Collections.ObjectModel.ObservableCollection<DataGridColumn> Columns { get; } = new System.Collections.ObjectModel.ObservableCollection<DataGridColumn>();
        public event EventHandler<DataGridCellEditEndingEventArgs> CellEditEnding;
        public void ScrollIntoView(object item) { }
    }
    public class HeaderedContentControl : ContentControl { public object Header { get; set; } }
    public class TabItem : HeaderedContentControl { }
    public class TabControl : Selector { }
    public class Image : FrameworkElement { public System.Windows.Media.ImageSource Source { get; set; } public Stretch Stretch { get; set; } }
}
namespace System.Windows
{
    public class FrameworkElementFactory
    {
        public FrameworkElementFactory(Type type) { }
        public void SetValue(DependencyProperty dp, object value) { }
        public void SetBinding(DependencyProperty dp, System.Windows.Data.BindingBase binding) { }
    }
    public class FrameworkTemplate { public FrameworkElementFactory VisualTree { get; set; } }
    public class DataTemplate : FrameworkTemplate { }
}
namespace System.Windows.Data
{
    public enum BindingMode { TwoWay, OneWay, OneTime, OneWayToSource, Default }
    public enum UpdateSourceTrigger { Default, PropertyChanged, LostFocus, Explicit }
    public abstract class BindingBase { }
    public class Binding : BindingBase { public Binding() { } public Binding(string path) { } public BindingMode Mode { get; set; } public UpdateSourceTrigger UpdateSourceTrigger { get; set; } }
}
namespace System.Windows.Documents
{
    public abstract class Inline { public System.Windows.Media.Brush Foreground { get; set; } }
    public class Run : Inline { public Run() { } public Run(string text) { Text = text; } public string Text { get; set; } }
    public class InlineCollection : List<Inline> { }
}
namespace System.Windows.Markup
{
    public static class XamlReader { public static object Parse(string xamlText) { return new System.Windows.ResourceDictionary(); } }
}
namespace Microsoft.Win32
{
    public abstract class FileDialog { public string Filter { get; set; } public string FileName { get; set; } public string Title { get; set; } public bool? ShowDialog() { return null; } }
    public sealed class OpenFileDialog : FileDialog { }
    public sealed class SaveFileDialog : FileDialog { }
}

namespace System.Windows.Shapes
{
    public abstract class Shape : FrameworkElement { public Brush Stroke { get; set; } public Brush Fill { get; set; } public double StrokeThickness { get; set; } }
    public sealed class Polyline : Shape { public PointCollection Points { get; set; } }
    public sealed class Line : Shape { public double X1 { get; set; } public double Y1 { get; set; } public double X2 { get; set; } public double Y2 { get; set; } }
    public sealed class Ellipse : Shape { }
}
