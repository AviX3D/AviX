// =====================================================================================================
//  Theme commun de la suite, au style du site avix3d.com (repris du plugin AVIX LMU Dash Switcher v1.4.0, deja
//  utilise chez le client) : memes couleurs, memes polices, memes styles implicites (boutons, cases, champs, listes).
//
//   Couleurs :  accent #C1C107 (survol #D4D400)   fond #0A0A0A   surfaces #141414 / #1C1C1C   bordures #2A2A2A
//               texte #F0F0F0 / #AAAAAA            etats : vert #2ED06E, orange #FF9A2E, rouge #FF5050
//   Polices  :  Orbitron (titres)  Rajdhani (etiquettes, onglets)  DM Sans (texte)
//               embarquees dans AviX.dll (ressources "font.<fichier>.ttf"), extraites dans
//               %LOCALAPPDATA%\AviX\ui-fonts (pas besoin d'installer quoi que ce soit dans Windows).
//   Images   :  "avix_logo_600.png" (logo du client), "avix_icon24.png" (icone blanche du menu SimHub).
//
//  Composants prets a l'emploi : Host/ThemeControls.cs (classe AvixUi) ; mode d'emploi : GUIDE.md, "Composants UI".
//  NOMS DE RESSOURCES RESERVES (ne pas reutiliser dans un autre module) : avix_logo_600.png, avix_icon24.png, font.*.ttf
//  (ce sont les noms d'origine du Dash Switcher : son code les charge tels quels).
// =====================================================================================================
using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Avix.Suite
{
    public static class AvixTheme
    {
        // ------------------------------------------------------------------ couleurs (chaines : comme Theme.cs du Dash Switcher)
        public const string AccentHex = "#C1C107";
        public const string AccentLightHex = "#D4D400";
        public const string BgHex = "#0A0A0A";
        public const string SurfaceHex = "#141414";
        public const string Surface2Hex = "#1C1C1C";
        public const string BorderHex = "#2A2A2A";
        public const string TextHex = "#F0F0F0";
        public const string MutedHex = "#AAAAAA";

        public static readonly Color Accent = Color.FromRgb(0xC1, 0xC1, 0x07);
        public static readonly Color AccentLight = Color.FromRgb(0xD4, 0xD4, 0x00);
        public static readonly Color AccentDark = Color.FromRgb(0x8A, 0x8A, 0x05);
        public static readonly Color Bg = Color.FromRgb(0x0A, 0x0A, 0x0A);
        public static readonly Color Surface = Color.FromRgb(0x14, 0x14, 0x14);
        public static readonly Color Surface2 = Color.FromRgb(0x1C, 0x1C, 0x1C);
        public static readonly Color Border = Color.FromRgb(0x2A, 0x2A, 0x2A);
        public static readonly Color Text = Color.FromRgb(0xF0, 0xF0, 0xF0);
        public static readonly Color Muted = Color.FromRgb(0xAA, 0xAA, 0xAA);
        public static readonly Color Faint = Color.FromRgb(0x5A, 0x5A, 0x5A);
        public static readonly Color Ok = Color.FromRgb(0x2E, 0xD0, 0x6E);
        public static readonly Color Warn = Color.FromRgb(0xFF, 0x9A, 0x2E);
        public static readonly Color Error = Color.FromRgb(0xFF, 0x50, 0x50);
        public static readonly Color Black = Color.FromRgb(0x00, 0x00, 0x00);

        /// <summary>Pinceau fige (partageable entre threads et controles).</summary>
        public static SolidColorBrush Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>Pinceau a partir de "#RRGGBB" / "#AARRGGBB" (noir si illisible).</summary>
        public static SolidColorBrush Brush(string hex)
        {
            Color c;
            return Brush(TryParseHex(hex, out c) ? c : Black);
        }

        /// <summary>Meme couleur avec une transparence (0..255).</summary>
        public static SolidColorBrush Brush(Color c, byte alpha) { return Brush(Color.FromArgb(alpha, c.R, c.G, c.B)); }

        /// <summary>"#RGB", "#RRGGBB", "#AARRGGBB" (avec ou sans #). Ne leve jamais d'exception.</summary>
        public static bool TryParseHex(string hex, out Color c)
        {
            c = Black;
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return false;
                string h = hex.Trim();
                if (!h.StartsWith("#")) h = "#" + h;
                c = (Color)ColorConverter.ConvertFromString(h);
                return true;
            }
            catch (Exception) { return false; }
        }

        // ------------------------------------------------------------------ polices embarquees
        static readonly string[] FontFiles = { "Orbitron-Black.ttf", "Rajdhani-Bold.ttf", "Rajdhani-SemiBold.ttf", "DMSans-Regular.ttf", "DMSans-Bold.ttf" };
        static readonly object FontGate = new object();
        static string _fontDir;
        static FontFamily _title, _label, _body;

        static string FontDir()
        {
            lock (FontGate)
            {
                if (_fontDir != null) return _fontDir;
                try
                {
                    var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AviX", "ui-fonts");
                    Directory.CreateDirectory(d);
                    foreach (var f in FontFiles)
                    {
                        var p = Path.Combine(d, f);
                        var b = LoadResource("font." + f);
                        if (b != null && (!File.Exists(p) || new FileInfo(p).Length != b.Length)) File.WriteAllBytes(p, b);
                    }
                    _fontDir = d;
                }
                catch (Exception) { _fontDir = ""; }
                return _fontDir;
            }
        }

        static FontFamily Family(string family, string fallback)
        {
            try
            {
                var d = FontDir();
                if (!string.IsNullOrEmpty(d))
                    return new FontFamily(new Uri(d.TrimEnd('\\', '/') + Path.DirectorySeparatorChar), "./#" + family + ", " + fallback);
            }
            catch (Exception) { }
            return new FontFamily(fallback);
        }

        /// <summary>Orbitron (nom interne de la police embarquee : "Orbitron AVIX"). Titres, gros chiffres.</summary>
        public static FontFamily TitleFont { get { return _title ?? (_title = Family("Orbitron AVIX", "Segoe UI Black")); } }
        /// <summary>Rajdhani : etiquettes en capitales, onglets, pastilles.</summary>
        public static FontFamily LabelFont { get { return _label ?? (_label = Family("Rajdhani", "Segoe UI Semibold")); } }
        /// <summary>DM Sans : texte courant.</summary>
        public static FontFamily BodyFont { get { return _body ?? (_body = Family("DM Sans", "Segoe UI")); } }
        public static readonly FontFamily MonoFont = new FontFamily("Consolas, Cascadia Code, Courier New");

        // ------------------------------------------------------------------ ressources embarquees
        public static byte[] LoadResource(string name)
        {
            try
            {
                using (var st = typeof(AvixTheme).Assembly.GetManifestResourceStream(name))
                {
                    if (st == null) return null;
                    var ms = new MemoryStream(); st.CopyTo(ms); return ms.ToArray();
                }
            }
            catch (Exception) { return null; }
        }

        public static BitmapImage LoadImage(string name)
        {
            try
            {
                var b = LoadResource(name);
                if (b == null) return null;
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = new MemoryStream(b);
                img.EndInit();
                img.Freeze();
                return img;
            }
            catch (Exception) { return null; }
        }

        static ImageSource _logo, _icon;
        /// <summary>Logo AVIX 3D du client (jaune sur bandeau noir, 600 x 190).</summary>
        public static ImageSource Logo { get { return _logo ?? (_logo = LoadImage("avix_logo_600.png")); } }
        /// <summary>Icone blanche 24 x 24 (menu de gauche de SimHub).</summary>
        public static ImageSource Icon { get { return _icon ?? (_icon = LoadImage("avix_icon24.png")); } }

        // ------------------------------------------------------------------ styles implicites (XAML du Dash Switcher v1.4.0)
        // Reprise A L'IDENTIQUE du dictionnaire qui tourne chez le client (Theme.cs du Dash Switcher), plus un style
        // nomme "AvxSecondary" (= bouton contour). Les polices sont injectees par Create().
        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <SolidColorBrush x:Key='AvxAccent' Color='#C1C107'/>
  <SolidColorBrush x:Key='AvxAccentLight' Color='#D4D400'/>
  <SolidColorBrush x:Key='AvxBg' Color='#0A0A0A'/>
  <SolidColorBrush x:Key='AvxSurface' Color='#141414'/>
  <SolidColorBrush x:Key='AvxSurface2' Color='#1C1C1C'/>
  <SolidColorBrush x:Key='AvxBorder' Color='#2A2A2A'/>
  <SolidColorBrush x:Key='AvxText' Color='#F0F0F0'/>
  <SolidColorBrush x:Key='AvxMuted' Color='#AAAAAA'/>

  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderBrush' Value='#2A2A2A'/>
    <Setter Property='BorderThickness' Value='1.5'/>
    <Setter Property='Padding' Value='16,8'/>
    <Setter Property='Margin' Value='0,4,8,4'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxBodyFont}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='9' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#1C1C1C'/>
              <Setter TargetName='b' Property='BorderBrush' Value='#AAAAAA'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='b' Property='BorderBrush' Value='#C1C107'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.4'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='AvxSecondary' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'/>

  <Style x:Key='AvxPrimary' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Foreground' Value='#000000'/>
    <Setter Property='FontWeight' Value='Bold'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='#C1C107' CornerRadius='9' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#D4D400'/>
              <Setter TargetName='b' Property='Effect'>
                <Setter.Value><DropShadowEffect Color='#C1C107' BlurRadius='18' ShadowDepth='0' Opacity='0.45'/></Setter.Value>
              </Setter>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#A8A806'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxBodyFont}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Margin' Value='0,4,0,4'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border x:Name='box' Width='18' Height='18' CornerRadius='5' BorderThickness='1.5' BorderBrush='#2A2A2A' Background='#1C1C1C' VerticalAlignment='Center'>
              <Path x:Name='tick' Data='M 3.5,9 L 7.5,13 L 14.5,5' Stroke='#000000' StrokeThickness='2.4' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='box' Property='Background' Value='#C1C107'/>
              <Setter TargetName='box' Property='BorderBrush' Value='#C1C107'/>
              <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='box' Property='BorderBrush' Value='#C1C107'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='#1C1C1C'/>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='BorderBrush' Value='#2A2A2A'/>
    <Setter Property='CaretBrush' Value='#C1C107'/>
    <Setter Property='SelectionBrush' Value='#C1C107'/>
    <Setter Property='Padding' Value='6,4'/>
    <Setter Property='FontFamily' Value='Consolas'/>
  </Style>

  <!-- Menus deroulants : gabarit complet (le gabarit Windows par defaut ignore Background et reste blanc). -->
  <Style x:Key='AvxComboToggle' TargetType='ToggleButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='ClickMode' Value='Press'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToggleButton'>
          <Border x:Name='b' Background='#1C1C1C' BorderBrush='#2A2A2A' BorderThickness='1' CornerRadius='7'>
            <Path x:Name='arrow' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'
                  Data='M 0,0 L 4,4 L 8,0' Stroke='#AAAAAA' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='b' Property='BorderBrush' Value='#AAAAAA'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='b' Property='BorderBrush' Value='#C1C107'/>
              <Setter TargetName='arrow' Property='Stroke' Value='#C1C107'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Background' Value='#1C1C1C'/>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='BorderBrush' Value='#2A2A2A'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxBodyFont}'/>
    <Setter Property='Height' Value='32'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/>
    <Setter Property='ScrollViewer.CanContentScroll' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton x:Name='toggle' Style='{StaticResource AvxComboToggle}'
                          IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'/>
            <ContentPresenter x:Name='content' IsHitTestVisible='False' Margin='10,0,28,0' VerticalAlignment='Center' HorizontalAlignment='Left'
                              Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                              ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}' TextElement.Foreground='#F0F0F0'/>
            <TextBox x:Name='PART_EditableTextBox' Visibility='Hidden' Margin='6,0,26,0' VerticalAlignment='Center'
                     Background='Transparent' BorderThickness='0' Foreground='#F0F0F0' CaretBrush='#C1C107' Padding='2,0'
                     FontFamily='{TemplateBinding FontFamily}' FontSize='{TemplateBinding FontSize}'
                     IsReadOnly='{Binding IsReadOnly, RelativeSource={RelativeSource TemplatedParent}}'/>
            <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'
                   IsOpen='{TemplateBinding IsDropDownOpen}'>
              <Border Background='#141414' BorderBrush='#C1C107' BorderThickness='1' CornerRadius='7' Margin='0,3,0,0'
                      MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'
                      MaxHeight='{TemplateBinding MaxDropDownHeight}' SnapsToDevicePixels='True'>
                <ScrollViewer Margin='3' SnapsToDevicePixels='True'>
                  <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsEditable' Value='True'>
              <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
              <Setter TargetName='content' Property='Visibility' Value='Hidden'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
            <Trigger Property='HasItems' Value='False'>
              <Setter TargetName='PART_Popup' Property='MinHeight' Value='30'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxBodyFont}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='b' Background='Transparent' CornerRadius='5' Padding='9,6'>
            <ContentPresenter VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#2A2A2A'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#2A2A08'/>
              <Setter Property='Foreground' Value='#C1C107'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='DataGrid'>
    <Setter Property='Background' Value='#141414'/>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='BorderBrush' Value='#2A2A2A'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='RowBackground' Value='#141414'/>
    <Setter Property='AlternatingRowBackground' Value='#181818'/>
    <Setter Property='HorizontalGridLinesBrush' Value='#2A2A2A'/>
    <Setter Property='VerticalGridLinesBrush' Value='#222222'/>
    <Setter Property='GridLinesVisibility' Value='Horizontal'/>
    <Setter Property='RowHeight' Value='32'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxBodyFont}'/>
    <Setter Property='FontSize' Value='13'/>
  </Style>
  <Style TargetType='DataGridColumnHeader'>
    <Setter Property='Background' Value='#1C1C1C'/>
    <Setter Property='Foreground' Value='#AAAAAA'/>
    <Setter Property='BorderBrush' Value='#2A2A2A'/>
    <Setter Property='BorderThickness' Value='0,0,1,1'/>
    <Setter Property='Padding' Value='8,6'/>
    <Setter Property='FontFamily' Value='{DynamicResource AvxLabelFont}'/>
    <Setter Property='FontWeight' Value='Bold'/>
    <Setter Property='FontSize' Value='13'/>
  </Style>
  <Style TargetType='DataGridCell'>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='Padding' Value='6,0'/>
    <Style.Triggers>
      <Trigger Property='IsSelected' Value='True'>
        <Setter Property='Background' Value='#2A2A08'/>
        <Setter Property='Foreground' Value='#F0F0F0'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='#0A0A0A'/>
  </Style>
</ResourceDictionary>";

        /// <summary>Nouveau dictionnaire (styles implicites + polices). A fusionner UNE fois, a la racine de la page.</summary>
        public static ResourceDictionary CreateResources()
        {
            var rd = (ResourceDictionary)XamlReader.Parse(Xaml);
            rd["AvxTitleFont"] = TitleFont;
            rd["AvxLabelFont"] = LabelFont;
            rd["AvxBodyFont"] = BodyFont;
            return rd;
        }

        static ResourceDictionary _shared;
        /// <summary>Dictionnaire partage ou l'on prend les styles NOMMES (AvxPrimary, AvxSecondary) pour les boutons construits en code.</summary>
        internal static Style NamedStyle(string key)
        {
            try
            {
                if (_shared == null) _shared = CreateResources();
                return _shared[key] as Style;
            }
            catch (Exception ex) { SuiteLog.Error("theme : style " + key + " : " + ex.Message); return null; }
        }

        /// <summary>
        /// Habille une page : fond, texte, police, et (si mergeStyles) les styles implicites des boutons / cases / champs.
        /// La page de la suite le fait a sa racine : les pages des modules en heritent, elles n'ont pas besoin de le refaire.
        /// </summary>
        public static void Apply(System.Windows.Controls.Control page, bool mergeStyles)
        {
            if (page == null) return;
            if (mergeStyles)
            {
                try { page.Resources.MergedDictionaries.Add(CreateResources()); }
                catch (Exception ex) { SuiteLog.Error("theme : " + ex.Message); }
            }
            page.Background = Brush(Bg);
            page.Foreground = Brush(Text);
            page.FontFamily = BodyFont;
            page.FontSize = 13;
        }
    }
}
