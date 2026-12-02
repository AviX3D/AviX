// =====================================================================================================
//  Petits composants d'interface communs a toute la suite (style avix3d.com, voir Host/Theme.cs).
//  Tout est construit EN CODE (pas de XAML) : en-tetes, cartes, titres de section, boutons jaune / contour,
//  interrupteur on/off, curseur avec valeur, champ, ligne "etiquette + controle", pastille d'etat, selecteur de couleur.
//  Mode d'emploi et exemples : GUIDE.md, section "Composants UI".
//
//  Regles : un composant ne fait JAMAIS planter SimHub (pas d'exception qui sort d'un clic) ; les couleurs et polices
//  viennent uniquement de AvixTheme ; espacements reguliers (multiples de 4 : 4, 8, 12, 16, 20, 24).
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Avix.Suite
{
    /// <summary>Niveau d'une pastille d'etat : gris, vert, orange, rouge, jaune AVIX.</summary>
    public enum StatusLevel { Neutral, Ok, Warn, Error, Accent }

    public static class AvixUi
    {
        public const double Gap = 16;
        public static readonly string[] DefaultPalette =
        {
            "#C1C107", "#FF0000", "#FF5A00", "#FFC800", "#7DFF00", "#00DC3C", "#00FFC8", "#00C8FF",
            "#005AFF", "#7A00FF", "#FF00C8", "#FFFFFF", "#202000", "#000000"
        };

        public static Color LevelColor(StatusLevel l)
        {
            switch (l)
            {
                case StatusLevel.Ok: return AvixTheme.Ok;
                case StatusLevel.Warn: return AvixTheme.Warn;
                case StatusLevel.Error: return AvixTheme.Error;
                case StatusLevel.Accent: return AvixTheme.Accent;
                default: return AvixTheme.Muted;
            }
        }

        // ================================================================== texte
        /// <summary>Titre Orbitron en capitales (blanc).</summary>
        public static TextBlock Title(string text, double size)
        {
            return new TextBlock
            {
                Text = (text ?? "").ToUpperInvariant(), FontFamily = AvixTheme.TitleFont, FontWeight = FontWeights.ExtraBold,
                FontSize = size, Foreground = AvixTheme.Brush(AvixTheme.Text), TextWrapping = TextWrapping.Wrap
            };
        }

        /// <summary>Titre en deux tons, comme le site : "LMU " blanc + "DASH" jaune + " SWITCHER" blanc.</summary>
        public static StackPanel TwoToneTitle(string before, string accent, string after, double size)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            if (!string.IsNullOrEmpty(before)) p.Children.Add(Title(before, size));
            if (!string.IsNullOrEmpty(accent)) { var t = Title(accent, size); t.Foreground = AvixTheme.Brush(AvixTheme.Accent); p.Children.Add(t); }
            if (!string.IsNullOrEmpty(after)) p.Children.Add(Title(after, size));
            return p;
        }

        /// <summary>Etiquette Rajdhani grasse en capitales, grise (au-dessus ou a gauche d'un champ).</summary>
        public static TextBlock Label(string text)
        {
            return new TextBlock
            {
                Text = (text ?? "").ToUpperInvariant(), FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 13,
                Foreground = AvixTheme.Brush(AvixTheme.Muted), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
            };
        }

        /// <summary>Paragraphe DM Sans (muted = gris, pour les explications).</summary>
        public static TextBlock Body(string text, bool muted)
        {
            return new TextBlock
            {
                Text = text ?? "", TextWrapping = TextWrapping.Wrap, LineHeight = 19, FontSize = 13, FontFamily = AvixTheme.BodyFont,
                Foreground = AvixTheme.Brush(muted ? AvixTheme.Muted : AvixTheme.Text)
            };
        }

        /// <summary>Petite pastille arrondie (version, compteur). accent = jaune plein, sinon contour gris.</summary>
        public static Border Chip(string text, bool accent)
        {
            return new Border
            {
                Background = accent ? AvixTheme.Brush(AvixTheme.Accent) : AvixTheme.Brush(AvixTheme.Surface2),
                BorderBrush = AvixTheme.Brush(accent ? AvixTheme.Accent : AvixTheme.Border), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20), Padding = new Thickness(9, 1, 9, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text ?? "", FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 13,
                    Foreground = AvixTheme.Brush(accent ? AvixTheme.Black : AvixTheme.Muted)
                }
            };
        }

        /// <summary>Barre d'accent degradee (bandeau du site).</summary>
        public static Border AccentBar()
        {
            return new Border
            {
                Height = 3, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 16, 0, 20),
                Background = new LinearGradientBrush(AvixTheme.AccentDark, AvixTheme.Accent, 0)
            };
        }

        // ================================================================== structure
        /// <summary>Contenu d'onglet : marge reguliere, largeur max, defilement vertical, fond #0A0A0A.</summary>
        public static ScrollViewer Page(UIElement content)
        {
            return new ScrollViewer
            {
                Content = content, Background = AvixTheme.Brush(AvixTheme.Bg),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
        }

        /// <summary>Pile verticale racine d'une page (a passer a Page()).</summary>
        public static StackPanel PageStack()
        {
            return new StackPanel { Margin = new Thickness(24, 20, 24, 24), MaxWidth = 1240, HorizontalAlignment = HorizontalAlignment.Stretch };
        }

        /// <summary>
        /// En-tete d'un onglet de module : titre deux tons + pastille de version + phrase d'accroche,
        /// element optionnel a droite (ex. pastille d'etat de connexion), puis barre d'accent.
        /// </summary>
        public static UIElement PageHeader(string before, string accent, string after, string version, string tagline, UIElement right)
        {
            var p = new StackPanel();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(TwoToneTitle(before, accent, after, 26));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            if (!string.IsNullOrEmpty(version)) sub.Children.Add(Chip(version.StartsWith("v") ? version : "v" + version, true));
            if (!string.IsNullOrEmpty(tagline))
            {
                var t = Body(tagline, true);
                t.Margin = new Thickness(string.IsNullOrEmpty(version) ? 0 : 12, 0, 0, 0);
                t.VerticalAlignment = VerticalAlignment.Center;
                sub.Children.Add(t);
            }
            left.Children.Add(sub);
            g.Children.Add(left);
            if (right != null)
            {
                var r = right as FrameworkElement;
                if (r != null) { r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new Thickness(16, 0, 0, 0); }
                Grid.SetColumn(right, 1);
                g.Children.Add(right);
            }
            p.Children.Add(g);
            p.Children.Add(AccentBar());
            return p;
        }

        /// <summary>En-tete avec le logo AVIX en grand (onglet General).</summary>
        public static UIElement LogoHeader(string title, string subtitle, string version, UIElement right)
        {
            var p = new StackPanel();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var logo = AvixTheme.Logo;
            UIElement brand;
            if (logo != null)
            {
                var img = new Image { Source = logo, Height = 96, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                brand = img;
            }
            else brand = TwoToneTitle("", "AVIX", " 3D", 40);
            g.Children.Add(brand);
            var t = new StackPanel { Margin = new Thickness(24, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(Title(title, 30));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            if (!string.IsNullOrEmpty(version)) sub.Children.Add(Chip("v" + version, true));
            if (!string.IsNullOrEmpty(subtitle)) { var s = Body(subtitle, true); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(12, 0, 0, 0); sub.Children.Add(s); }
            t.Children.Add(sub);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            if (right != null) { Grid.SetColumn(right, 2); g.Children.Add(right); }
            p.Children.Add(g);
            p.Children.Add(AccentBar());
            return p;
        }

        /// <summary>Titre de section : Orbitron 15 en capitales + petit trait jaune, sous-titre gris optionnel.</summary>
        public static UIElement SectionTitle(string title, string subtitle)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
            sp.Children.Add(Title(title, 15));
            sp.Children.Add(new Border
            {
                Width = 34, Height = 3, CornerRadius = new CornerRadius(3), Background = AvixTheme.Brush(AvixTheme.Accent),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, string.IsNullOrEmpty(subtitle) ? 12 : 8)
            });
            if (!string.IsNullOrEmpty(subtitle)) { var s = Body(subtitle, true); s.Margin = new Thickness(0, 0, 0, 12); sp.Children.Add(s); }
            return sp;
        }

        /// <summary>Carte facon "product-card" du site : fond #141414, bord #2A2A2A, coins 14 px.</summary>
        public static Border Card(UIElement content)
        {
            return new Border
            {
                Background = AvixTheme.Brush(AvixTheme.Surface), BorderBrush = AvixTheme.Brush(AvixTheme.Border), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 18, 20, 20), Margin = new Thickness(0, 0, 0, Gap), Child = content
            };
        }

        /// <summary>Carte avec titre de section (et sous-titre) puis le contenu, empile.</summary>
        public static Border Card(string title, string subtitle, params UIElement[] content)
        {
            var sp = new StackPanel();
            sp.Children.Add(SectionTitle(title, subtitle));
            if (content != null) foreach (var c in content) if (c != null) sp.Children.Add(c);
            return Card(sp);
        }

        /// <summary>Deux colonnes egales (ou ponderees) separees de 16 px. Les marges basses des cartes sont conservees.</summary>
        public static Grid Columns(UIElement left, UIElement right, double leftWeight = 1, double rightWeight = 1)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(leftWeight, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gap) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rightWeight, GridUnitType.Star) });
            if (left != null) { Grid.SetColumn(left, 0); g.Children.Add(left); }
            if (right != null) { Grid.SetColumn(right, 2); g.Children.Add(right); }
            return g;
        }

        /// <summary>Ligne "ETIQUETTE  [controle]" ; hint = petite aide grise sous le controle.</summary>
        public static Grid FieldRow(string label, UIElement control, double labelWidth = 220, string hint = null)
        {
            var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var l = Label(label);
            l.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(l);
            UIElement right = control;
            if (!string.IsNullOrEmpty(hint))
            {
                var sp = new StackPanel();
                sp.Children.Add(control);
                var h = Body(hint, true); h.FontSize = 12; h.Margin = new Thickness(0, 4, 0, 0);
                sp.Children.Add(h);
                right = sp;
            }
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            return g;
        }

        /// <summary>Rangee de boutons (passe a la ligne si la place manque).</summary>
        public static WrapPanel ButtonRow(params UIElement[] items)
        {
            var w = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (items != null) foreach (var i in items) if (i != null) w.Children.Add(i);
            return w;
        }

        /// <summary>Pied de page commun.</summary>
        public static UIElement Footer()
        {
            return new TextBlock
            {
                Text = "AVIX 3D  ·  SIMRACING & IMPRESSION 3D  ·  AVIX3D.COM", FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold,
                FontSize = 12, Foreground = AvixTheme.Brush(AvixTheme.Faint), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0)
            };
        }

        // ================================================================== controles
        static Button MakeButton(string text, Action onClick, string style)
        {
            var b = new Button { Content = text };
            var st = AvixTheme.NamedStyle(style);
            if (st != null) b.Style = st;
            b.Click += (o, e) =>
            {
                try { if (onClick != null) onClick(); }
                catch (Exception ex) { SuiteLog.Error("bouton « " + text + " » : " + ex); }
            };
            return b;
        }

        /// <summary>Bouton principal jaune, texte noir (action principale d'une carte : une seule par carte).</summary>
        public static Button PrimaryButton(string text, Action onClick) { return MakeButton(text, onClick, "AvxPrimary"); }

        /// <summary>Bouton secondaire : contour gris, texte clair.</summary>
        public static Button SecondaryButton(string text, Action onClick) { return MakeButton(text, onClick, "AvxSecondary"); }

        /// <summary>Champ texte au theme (largeur en px, ou NaN = toute la largeur).</summary>
        public static TextBox TextField(string text, double width)
        {
            var t = new TextBox { Text = text ?? "", FontFamily = AvixTheme.BodyFont, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Left, MinHeight = 30 };
            if (!double.IsNaN(width)) t.Width = width; else t.HorizontalAlignment = HorizontalAlignment.Stretch;
            return t;
        }

        /// <summary>Liste deroulante au theme.</summary>
        public static ComboBox Combo(double width, params string[] items)
        {
            var c = new ComboBox { Width = width, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 13 };
            if (items != null) foreach (var i in items) c.Items.Add(i);
            return c;
        }

        /// <summary>Interrupteur on/off. changed est appele a chaque clic de l'utilisateur (pas quand le code change IsOn).</summary>
        public static AvixToggle Toggle(bool on, Action<bool> changed)
        {
            var t = new AvixToggle(on);
            if (changed != null) t.Toggled += changed;
            return t;
        }

        /// <summary>Ligne "interrupteur + titre + description" (activer un module, une fonction).</summary>
        public static Grid ToggleRow(AvixToggle toggle, string title, string description, UIElement right)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            toggle.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(toggle);
            var txt = new StackPanel { Margin = new Thickness(14, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock
            {
                Text = (title ?? "").ToUpperInvariant(), FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 17,
                Foreground = AvixTheme.Brush(AvixTheme.Text), TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrEmpty(description)) { var d = Body(description, true); d.Margin = new Thickness(0, 2, 0, 0); txt.Children.Add(d); }
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);
            if (right != null)
            {
                var fe = right as FrameworkElement;
                if (fe != null) fe.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(right, 2);
                g.Children.Add(right);
            }
            return g;
        }

        /// <summary>Curseur + valeur affichee a droite (format = texte de la valeur, ex. v => v + " %").</summary>
        public static Grid SliderRow(Slider slider, Func<double, string> format)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            slider.VerticalAlignment = VerticalAlignment.Center;
            slider.Foreground = AvixTheme.Brush(AvixTheme.Accent);
            if (!double.IsNaN(slider.Width)) { slider.MaxWidth = slider.Width; slider.Width = double.NaN; slider.HorizontalAlignment = HorizontalAlignment.Stretch; }
            g.Children.Add(slider);
            var v = new TextBlock
            {
                FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 15, Foreground = AvixTheme.Brush(AvixTheme.Accent),
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right
            };
            Func<double, string> f = format ?? (x => x.ToString("0.##"));
            Action show = () => { try { v.Text = f(slider.Value); } catch (Exception) { } };
            show();
            slider.ValueChanged += (o, e) => show();
            Grid.SetColumn(v, 1);
            g.Children.Add(v);
            return g;
        }

        /// <summary>
        /// Choix unique en "pilules" (comme les filtres du site). select(k) change la selection depuis le code
        /// ET appelle onChoice (meme comportement que la page Button Box d'origine).
        /// </summary>
        public static WrapPanel Pills(string[] texts, int initial, Action<int> onChoice, out Action<int> select)
        {
            var w = new WrapPanel();
            var bords = new Border[texts.Length];
            var mots = new TextBlock[texts.Length];
            int courant = initial;
            Action peindre = () =>
            {
                for (int i = 0; i < bords.Length; i++)
                {
                    bool on = i == courant;
                    bords[i].Background = AvixTheme.Brush(on ? AvixTheme.Accent : AvixTheme.Surface2);
                    bords[i].BorderBrush = AvixTheme.Brush(on ? AvixTheme.Accent : AvixTheme.Border);
                    mots[i].Foreground = AvixTheme.Brush(on ? AvixTheme.Black : AvixTheme.Text);
                }
            };
            for (int i = 0; i < texts.Length; i++)
            {
                int k = i;
                mots[i] = new TextBlock { Text = texts[i].ToUpperInvariant(), FontFamily = AvixTheme.LabelFont, FontWeight = FontWeights.Bold, FontSize = 14 };
                bords[i] = new Border
                {
                    Child = mots[i], CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 5, 14, 6), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand
                };
                bords[i].MouseEnter += (s, e) => { if (k != courant) bords[k].BorderBrush = AvixTheme.Brush(AvixTheme.Accent); };
                bords[i].MouseLeave += (s, e) => { if (k != courant) bords[k].BorderBrush = AvixTheme.Brush(AvixTheme.Border); };
                bords[i].MouseLeftButtonUp += (s, e) => { courant = k; peindre(); onChoice(k); };
                w.Children.Add(bords[i]);
            }
            peindre();
            select = k => { if (k == courant) return; courant = k; peindre(); onChoice(k); };
            return w;
        }
    }

    /// <summary>Interrupteur on/off (piste 44 x 24, jaune quand actif). Construit en code, cliquable a la souris.</summary>
    public sealed class AvixToggle : Border
    {
        readonly Border _knob = new Border();
        bool _on, _hover;

        /// <summary>Clic de l'utilisateur (nouvelle valeur).</summary>
        public event Action<bool> Toggled;

        public AvixToggle(bool on)
        {
            Width = 44; Height = 24;
            CornerRadius = new CornerRadius(12);
            BorderThickness = new Thickness(1.5);
            Padding = new Thickness(2);
            Cursor = Cursors.Hand;
            HorizontalAlignment = HorizontalAlignment.Left;
            _knob.Width = 17; _knob.Height = 17;
            _knob.CornerRadius = new CornerRadius(9);
            _knob.VerticalAlignment = VerticalAlignment.Center;
            Child = _knob;
            _on = on;
            MouseEnter += (s, e) => { _hover = true; Paint(); };
            MouseLeave += (s, e) => { _hover = false; Paint(); };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!IsEnabled) return;
                _on = !_on; Paint();
                var h = Toggled;
                if (h != null) { try { h(_on); } catch (Exception ex) { SuiteLog.Error("interrupteur : " + ex); } }
            };
            Paint();
        }

        /// <summary>Etat affiche. Le changer depuis le code ne declenche pas Toggled.</summary>
        public bool IsOn { get { return _on; } set { if (_on == value) return; _on = value; Paint(); } }

        /// <summary>Grise l'interrupteur (module indisponible).</summary>
        public void SetAvailable(bool available) { IsEnabled = available; Opacity = available ? 1.0 : 0.4; Cursor = available ? Cursors.Hand : Cursors.Arrow; }

        void Paint()
        {
            Background = AvixTheme.Brush(_on ? AvixTheme.Accent : AvixTheme.Surface2);
            BorderBrush = AvixTheme.Brush(_on ? AvixTheme.Accent : (_hover ? AvixTheme.Accent : AvixTheme.Border));
            _knob.Background = AvixTheme.Brush(_on ? AvixTheme.Black : AvixTheme.Muted);
            _knob.HorizontalAlignment = _on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
    }

    /// <summary>Pastille d'etat : point de couleur + texte (vert = OK, orange = attention, rouge = erreur, gris = inactif).</summary>
    public sealed class AvixStatusPill : Border
    {
        readonly Border _dot = new Border();
        readonly TextBlock _text = new TextBlock();

        public AvixStatusPill(string text, StatusLevel level)
        {
            CornerRadius = new CornerRadius(14);
            Padding = new Thickness(10, 4, 12, 5);
            BorderThickness = new Thickness(1);
            HorizontalAlignment = HorizontalAlignment.Left;
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            _dot.Width = 8; _dot.Height = 8; _dot.CornerRadius = new CornerRadius(4);
            _dot.VerticalAlignment = VerticalAlignment.Center; _dot.Margin = new Thickness(0, 1, 8, 0);
            _text.FontFamily = AvixTheme.LabelFont; _text.FontWeight = FontWeights.Bold; _text.FontSize = 13;
            _text.TextWrapping = TextWrapping.Wrap; _text.VerticalAlignment = VerticalAlignment.Center; _text.MaxWidth = 460;
            sp.Children.Add(_dot); sp.Children.Add(_text);
            Child = sp;
            Set(text, level);
        }

        public StatusLevel Level { get; private set; }
        public string Text { get { return _text.Text; } }

        public void Set(string text, StatusLevel level)
        {
            if (_text.Text == text && Level == level && Background != null) return;
            Level = level;
            _text.Text = text ?? "";
            var c = AvixUi.LevelColor(level);
            _dot.Background = AvixTheme.Brush(c);
            _text.Foreground = AvixTheme.Brush(level == StatusLevel.Neutral ? AvixTheme.Muted : c);
            Background = AvixTheme.Brush(c, 26);
            BorderBrush = AvixTheme.Brush(c, 140);
        }
    }

    /// <summary>
    /// Selecteur de couleur compact : temoin (clic = ouvre / ferme le nuancier) + code hexadecimal.
    /// commit(texte) enregistre si le texte est valable (renvoie false sinon) ; get() relit la valeur enregistree,
    /// affichee ensuite (meme logique que les anciens champs "#RRGGBB" : on valide en quittant le champ).
    /// </summary>
    public sealed class AvixColorField : StackPanel
    {
        readonly Func<string> _get;
        readonly Func<string, bool> _commit;
        readonly Border _swatch = new Border();
        readonly TextBox _hex = new TextBox();
        readonly WrapPanel _palette = new WrapPanel();

        public AvixColorField(Func<string> get, Func<string, bool> commit, string[] palette = null)
        {
            _get = get; _commit = commit;
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            _swatch.Width = 30; _swatch.Height = 30; _swatch.CornerRadius = new CornerRadius(7);
            _swatch.BorderThickness = new Thickness(1.5); _swatch.BorderBrush = AvixTheme.Brush(AvixTheme.Border);
            _swatch.Cursor = Cursors.Hand; _swatch.ToolTip = "Choisir dans le nuancier";
            _swatch.MouseEnter += (s, e) => _swatch.BorderBrush = AvixTheme.Brush(AvixTheme.Accent);
            _swatch.MouseLeave += (s, e) => _swatch.BorderBrush = AvixTheme.Brush(AvixTheme.Border);
            _swatch.MouseLeftButtonUp += (s, e) => _palette.Visibility = _palette.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            _hex.Width = 96; _hex.FontFamily = AvixTheme.MonoFont; _hex.FontSize = 13; _hex.Margin = new Thickness(8, 0, 0, 0);
            _hex.VerticalAlignment = VerticalAlignment.Center; _hex.MinHeight = 30;
            _hex.LostFocus += (s, e) => Commit(_hex.Text);
            top.Children.Add(_swatch); top.Children.Add(_hex);
            Children.Add(top);

            _palette.Margin = new Thickness(0, 8, 0, 0); _palette.MaxWidth = 300; _palette.HorizontalAlignment = HorizontalAlignment.Left;
            _palette.Visibility = Visibility.Collapsed;
            foreach (var code in palette ?? AvixUi.DefaultPalette)
            {
                string pc = code;
                var b = new Border
                {
                    Width = 24, Height = 24, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(1), BorderBrush = AvixTheme.Brush(AvixTheme.Border), Cursor = Cursors.Hand, ToolTip = pc,
                    Background = AvixTheme.Brush(pc)
                };
                b.MouseEnter += (s, e) => b.BorderBrush = AvixTheme.Brush(AvixTheme.Accent);
                b.MouseLeave += (s, e) => b.BorderBrush = AvixTheme.Brush(AvixTheme.Border);
                b.MouseLeftButtonUp += (s, e) => { Commit(pc); _palette.Visibility = Visibility.Collapsed; };
                _palette.Children.Add(b);
            }
            Children.Add(_palette);
            Refresh();
        }

        void Commit(string text)
        {
            try { if (_commit != null) _commit(text); }
            catch (Exception ex) { SuiteLog.Error("couleur : " + ex.Message); }
            Refresh();
        }

        /// <summary>Relit la valeur enregistree et repeint le temoin.</summary>
        public void Refresh()
        {
            string v = null;
            try { v = _get != null ? _get() : null; } catch (Exception) { }
            _hex.Text = v ?? "";
            Color c;
            _swatch.Background = AvixTheme.TryParseHex(v, out c) ? AvixTheme.Brush(c) : AvixTheme.Brush(AvixTheme.Black);
        }
    }
}
