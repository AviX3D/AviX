using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Avix.ButtonBox
{
    /// <summary>
    /// Page de réglages du plugin, aux couleurs AVIX 3D (jaune chartreuse / noir / blanc).
    /// Construite en code (pas de XAML) : en-tête + box cliquable + éditeur du bouton + animations.
    /// </summary>
    public class AvixButtonBoxSettingsControl : UserControl
    {
        // ------------------------------------------------------------ charte AVIX 3D
        private static readonly Color Jaune = Color.FromRgb(0xC1, 0xC1, 0x07);
        private static readonly Color Noir = Color.FromRgb(0x00, 0x00, 0x00);
        private static readonly Color Fond = Color.FromRgb(0x0B, 0x0B, 0x0C);
        private static readonly Color Carte = Color.FromRgb(0x16, 0x16, 0x18);
        private static readonly Color Trait = Color.FromRgb(0x2A, 0x2A, 0x2E);
        private static readonly Color Doux = Color.FromRgb(0x9A, 0x9A, 0xA2);
        private static readonly Color Vert = Color.FromRgb(0x2E, 0xD0, 0x6E);
        private static readonly Color Ambre = Color.FromRgb(0xFF, 0x9A, 0x2E);
        // typo condensée grasse en italique (Bahnschrift est fournie avec Windows 10/11)
        private static readonly FontFamily Titres = new FontFamily("Bahnschrift SemiBold Condensed, Bahnschrift, Segoe UI");
        private static readonly FontFamily Texte = new FontFamily("Bahnschrift, Segoe UI");

        // ------------------------------------------------------------ géométrie de box.png (6 px/mm, marge 4 mm)
        private const double PxMm = 6, Marge = 4, BoxH = 164, CapPx = 150;
        private static readonly double[] CX = { 21, 53, 85, 117 };
        private static readonly double[] CY = { 136, 104, 72, 40 };

        private static readonly string[] NomsFonctions =
        {
            "Aucune (couleur repos / animation)", "Couleur fixe", "Bascule on/off", "Contact", "Démarreur",
            "Limiteur de stand", "DRS", "Antipatinage (TC)", "ABS", "Essence basse", "Drapeaux"
        };
        private static readonly string[] NomsAnimations =
        {
            "Éteint", "Couleurs repos", "Arc-en-ciel", "Cycle couleurs", "Respiration", "Vague", "Chenillard", "Scintillement"
        };
        private static readonly string[] NomsApercu = { "En direct", "Couleurs actives", "Couleurs repos", "Animation" };
        private static readonly string[] Palette =
        {
            "#C1C107", "#FF0000", "#FF5A00", "#FFC800", "#7DFF00", "#00DC3C", "#00FFC8", "#00C8FF",
            "#005AFF", "#7A00FF", "#FF00C8", "#FFFFFF", "#202000", "#000000"
        };

        private readonly AvixButtonBoxPlugin plugin;
        private readonly Border[] lumieres = new Border[AvixButtonBoxPlugin.NbBoutons];
        private readonly TextBlock[] etiquettes = new TextBlock[AvixButtonBoxPlugin.NbBoutons];
        private readonly Border[] cadres = new Border[AvixButtonBoxPlugin.NbBoutons];
        private readonly DropShadowEffect[] halos = new DropShadowEffect[AvixButtonBoxPlugin.NbBoutons];
        private readonly Border editeur = new Border();
        private readonly TextBlock etat = new TextBlock();
        private readonly Border pastilleEtat = new Border();
        private Action<int> choisirApercu;
        private int choisi = 0;

        public AvixButtonBoxSettingsControl(AvixButtonBoxPlugin plugin)
        {
            this.plugin = plugin;
            FontFamily = Texte;
            FontSize = 14;
            Foreground = new SolidColorBrush(Colors.White);

            var racine = new StackPanel { Margin = new Thickness(28, 22, 28, 28), MaxWidth = 1400 };

            racine.Children.Add(EnTete());

            // ---------------- box à gauche (s'adapte à la largeur), éditeur à droite
            var ligne = new Grid { Margin = new Thickness(0, 22, 0, 0) };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(11, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9, GridUnitType.Star) });

            var gauche = new StackPanel();
            gauche.Children.Add(TitreCarte("Ta button box", "Clique sur un bouton pour le régler. L'image et ta vraie box s'allument en direct."));
            gauche.Children.Add(ConstruireBox());
            gauche.Children.Add(Libelle("Aperçu sur la box"));
            gauche.Children.Add(Pilules(NomsApercu, 0, i => plugin.Apercu = (AvixButtonBoxPlugin.ModeApercu)i, out choisirApercu));
            var carteBox = CarteDe(gauche);
            Grid.SetColumn(carteBox, 0);
            ligne.Children.Add(carteBox);

            var carteEditeur = CarteDe(editeur);
            Grid.SetColumn(carteEditeur, 2);
            ligne.Children.Add(carteEditeur);
            racine.Children.Add(ligne);

            // ---------------- animations
            racine.Children.Add(CarteDe(ConstruireAnimations(), new Thickness(0, 20, 0, 0)));

            // ---------------- réglages
            var reglages = new StackPanel();
            reglages.Children.Add(TitreCarte("Réglages", null));
            var seuilBox = new TextBox { Text = plugin.Settings.SeuilEssencePct.ToString(), Width = 70, FontSize = 14 };
            seuilBox.TextChanged += (s, e) =>
            {
                if (double.TryParse(seuilBox.Text, out double v)) { plugin.Settings.SeuilEssencePct = v; plugin.Sauvegarder(); }
            };
            reglages.Children.Add(Ligne("Seuil essence basse (%)", seuilBox, 200));
            racine.Children.Add(CarteDe(reglages, new Thickness(0, 20, 0, 0)));

            // ---------------- pied de page
            racine.Children.Add(new TextBlock
            {
                Text = "AVIX 3D  ·  SIMRACING & IMPRESSION 3D  ·  avix3d.com",
                FontFamily = Titres, FontStyle = FontStyles.Italic, FontSize = 13,
                Foreground = new SolidColorBrush(Doux), HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 22, 0, 0)
            });

            Background = new SolidColorBrush(Fond);
            Content = new ScrollViewer { Content = racine, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

            Choisir(0);

            var minuterie = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            minuterie.Tick += (s, e) => Rafraichir();
            minuterie.Start();
            // on quitte la page : la box repasse en mode normal
            Unloaded += (s, e) => choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.Direct);
        }

        // =================================================================== en-tête
        private UIElement EnTete()
        {
            var p = new StackPanel();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var logo = ChargerImage("Avix.ButtonBox.logo_avix.png");
            UIElement marque = logo != null
                ? (UIElement)new Image { Source = logo, Height = 62, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center }
                : new TextBlock { Text = "AVIX 3D", FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 40, Foreground = new SolidColorBrush(Jaune) };
            Grid.SetColumn(marque, 0);
            g.Children.Add(marque);

            var titre = new StackPanel { Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            titre.Children.Add(new TextBlock
            {
                Text = "BUTTON BOX", FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold,
                FontSize = 38, Foreground = new SolidColorBrush(Colors.White)
            });
            titre.Children.Add(new TextBlock
            {
                Text = "PLUGIN SIMHUB  ·  V" + AvixButtonBoxPlugin.Version, FontFamily = Titres, FontStyle = FontStyles.Italic,
                FontSize = 15, Foreground = new SolidColorBrush(Jaune), Margin = new Thickness(2, -2, 0, 0)
            });
            Grid.SetColumn(titre, 1);
            g.Children.Add(titre);

            // connexion à la box : pastille d'état + port + reconnecter
            var co = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pastilleEtat.CornerRadius = new CornerRadius(14);
            pastilleEtat.Padding = new Thickness(12, 5, 14, 5);
            pastilleEtat.BorderThickness = new Thickness(1);
            pastilleEtat.MaxWidth = 420;
            etat.FontSize = 13;
            etat.TextWrapping = TextWrapping.Wrap;
            pastilleEtat.Child = etat;
            co.Children.Add(pastilleEtat);

            var ports = new ComboBox { Width = 96, Margin = new Thickness(10, 0, 0, 0), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            ports.Items.Add("Auto");
            foreach (var nom in AvixButtonBoxPlugin.PortsDisponibles()) ports.Items.Add(nom);
            if (!string.IsNullOrWhiteSpace(plugin.Settings.Port) && !ports.Items.Contains(plugin.Settings.Port)) ports.Items.Add(plugin.Settings.Port);
            ports.SelectedItem = string.IsNullOrWhiteSpace(plugin.Settings.Port) ? "Auto" : plugin.Settings.Port;
            ports.SelectionChanged += (s, e) =>
            {
                string v = ports.SelectedItem as string;
                plugin.Settings.Port = (v == null || v == "Auto") ? "" : v;
                plugin.Sauvegarder();
                plugin.Reconnecter();
            };
            co.Children.Add(ports);
            var reco = BoutonAvix("RECONNECTER", false, () => plugin.Reconnecter());
            reco.Margin = new Thickness(8, 0, 0, 0);
            co.Children.Add(reco);
            Grid.SetColumn(co, 2);
            g.Children.Add(co);
            p.Children.Add(g);

            // filet jaune façon livrée de course
            var filet = new Grid { Margin = new Thickness(0, 14, 0, 0), Height = 4 };
            filet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            filet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            filet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            filet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            foreach (int c in new[] { 0, 2, 4 })
            {
                var b = new Border { Background = new SolidColorBrush(Jaune), Opacity = c == 0 ? 1 : (c == 2 ? 0.6 : 0.3) };
                Grid.SetColumn(b, c);
                filet.Children.Add(b);
            }
            p.Children.Add(filet);
            return p;
        }

        // =================================================================== image de la box
        private UIElement ConstruireBox()
        {
            var img = ChargerImage("Avix.ButtonBox.box.png");
            double w = img != null ? img.PixelWidth : 876, h = img != null ? img.PixelHeight : 1032;
            var canvas = new Canvas { Width = w, Height = h };
            if (img != null)
                canvas.Children.Add(new Image { Source = img, Width = w, Height = h, Stretch = Stretch.Fill });
            else
                canvas.Children.Add(new Border { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(30, 32, 36)), CornerRadius = new CornerRadius(60) });

            for (int b = 0; b < AvixButtonBoxPlugin.NbBoutons; b++)
            {
                int bouton = b;
                double x = (CX[b % 4] + Marge) * PxMm, y = (BoxH + Marge - CY[b / 4]) * PxMm;

                var lumiere = new Border
                {
                    Width = CapPx, Height = CapPx, CornerRadius = new CornerRadius(10),
                    Background = Brushes.Transparent, IsHitTestVisible = false
                };
                Canvas.SetLeft(lumiere, x - CapPx / 2); Canvas.SetTop(lumiere, y - CapPx / 2);
                canvas.Children.Add(lumiere);
                lumieres[b] = lumiere;
                halos[b] = new DropShadowEffect { BlurRadius = 60, ShadowDepth = 0, Opacity = 0.95 };

                var texte = new TextBlock
                {
                    Width = CapPx - 14, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    FontFamily = Titres, FontStyle = FontStyles.Italic, FontSize = 26, FontWeight = FontWeights.Bold,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(texte, x - (CapPx - 14) / 2); Canvas.SetTop(texte, y - 16);
                canvas.Children.Add(texte);
                etiquettes[b] = texte;

                var numero = new TextBlock
                {
                    Text = (b + 1).ToString(), FontFamily = Titres, FontSize = 18, FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromArgb(140, 60, 60, 60)), IsHitTestVisible = false
                };
                Canvas.SetLeft(numero, x - CapPx / 2 + 10); Canvas.SetTop(numero, y - CapPx / 2 + 6);
                canvas.Children.Add(numero);

                // zone cliquable + cadre de sélection
                var cadre = new Border
                {
                    Width = CapPx + 18, Height = CapPx + 18, CornerRadius = new CornerRadius(16),
                    BorderThickness = new Thickness(7), BorderBrush = Brushes.Transparent,
                    Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Bouton " + (b + 1)
                };
                cadre.MouseEnter += (s, e) => { if (bouton != choisi) cadre.BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0xC1, 0xC1, 0x07)); };
                cadre.MouseLeave += (s, e) => { if (bouton != choisi) cadre.BorderBrush = Brushes.Transparent; };
                cadre.MouseLeftButtonUp += (s, e) => Choisir(bouton);
                Canvas.SetLeft(cadre, x - (CapPx + 18) / 2); Canvas.SetTop(cadre, y - (CapPx + 18) / 2);
                canvas.Children.Add(cadre);
                cadres[b] = cadre;
            }
            return new Viewbox { Child = canvas, MaxWidth = 640, Stretch = Stretch.Uniform, Margin = new Thickness(0, 6, 0, 10) };
        }

        private static BitmapImage ChargerImage(string ressource)
        {
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream(ressource))
                {
                    if (st == null) return null;
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = st;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { return null; }
        }

        /// <summary>Met à jour l'état de connexion et la lumière de chaque bouton (ses 2 vraies LEDs).</summary>
        private void Rafraichir()
        {
            bool ok = plugin.Connecte;
            Color ce = ok ? Vert : Ambre;
            etat.Text = (ok ? "●  " : "○  ") + plugin.EtatConnexion;
            etat.Foreground = new SolidColorBrush(ce);
            pastilleEtat.BorderBrush = new SolidColorBrush(Color.FromArgb(150, ce.R, ce.G, ce.B));
            pastilleEtat.Background = new SolidColorBrush(Color.FromArgb(28, ce.R, ce.G, ce.B));

            var leds = plugin.LedsActuelles;
            if (leds == null) return;
            for (int b = 0; b < AvixButtonBoxPlugin.NbBoutons; b++)
            {
                Color a = leds[AvixButtonBoxPlugin.IndexLed(b, 0)], c = leds[AvixButtonBoxPlugin.IndexLed(b, 1)];
                int max = Math.Max(Math.Max(Math.Max((int)a.R, a.G), Math.Max((int)a.B, c.R)), Math.Max((int)c.G, c.B));
                var l = lumieres[b];
                if (max < 8)
                {
                    l.Background = Brushes.Transparent;
                    l.Effect = null;
                    etiquettes[b].Foreground = new SolidColorBrush(Color.FromRgb(95, 95, 95));
                }
                else
                {
                    var arrets = new GradientStopCollection();
                    arrets.Add(new GradientStop(Clair(a), 0.0));
                    arrets.Add(new GradientStop(Clair(Moyenne(a, c)), 0.5));
                    arrets.Add(new GradientStop(Clair(c), 1.0));
                    l.Background = new LinearGradientBrush(arrets, new Point(0, 0), new Point(1, 1));
                    l.Opacity = 0.45 + 0.55 * max / 255.0;
                    halos[b].Color = Moyenne(a, c);
                    if (l.Effect == null) l.Effect = halos[b];
                    etiquettes[b].Foreground = new SolidColorBrush(Color.FromArgb(210, 15, 15, 15));
                }
                etiquettes[b].Text = plugin.Settings.Boutons[b].Nom;
            }
        }

        /// <summary>Couleur de LED -> teinte vue à travers la cap blanche (saturée, un peu éclaircie).</summary>
        private static Color Clair(Color c)
        {
            int m = Math.Max(1, Math.Max((int)c.R, Math.Max((int)c.G, (int)c.B)));
            double k = 255.0 / m;
            Func<double, byte> f = v => (byte)Math.Min(255, v * k * 0.85 + 38);
            return Color.FromRgb(f(c.R), f(c.G), f(c.B));
        }

        private static Color Moyenne(Color a, Color b) =>
            Color.FromRgb((byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2));

        // =================================================================== éditeur du bouton choisi
        private void Choisir(int b)
        {
            choisi = b;
            for (int i = 0; i < cadres.Length; i++)
                if (cadres[i] != null) cadres[i].BorderBrush = i == b ? new SolidColorBrush(Jaune) : Brushes.Transparent;

            var r = plugin.Settings.Boutons[b];
            var p = new StackPanel();

            var tete = new StackPanel { Orientation = Orientation.Horizontal };
            tete.Children.Add(new Border
            {
                Background = new SolidColorBrush(Jaune), CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = (b + 1).ToString("00"), FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 28, Foreground = new SolidColorBrush(Noir) }
            });
            tete.Children.Add(new TextBlock
            {
                Text = "BOUTON", FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 28,
                Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            });
            p.Children.Add(tete);

            p.Children.Add(Libelle("Nom"));
            var nom = new TextBox { Text = r.Nom, FontSize = 15, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Stretch };
            nom.TextChanged += (s, e) => { r.Nom = nom.Text; plugin.Sauvegarder(); };
            p.Children.Add(nom);

            p.Children.Add(Libelle("Fonction"));
            var fonction = new ComboBox { FontSize = 15, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var n in NomsFonctions) fonction.Items.Add(n);
            fonction.SelectedIndex = (int)r.Fonction;
            p.Children.Add(fonction);

            var bascule = BoutonAvix("BASCULER (TEST)", false, () => { plugin.Settings.Bascules[b] = !plugin.Settings.Bascules[b]; });
            bascule.Margin = new Thickness(0, 8, 0, 0);
            bascule.HorizontalAlignment = HorizontalAlignment.Left;
            bascule.Visibility = r.Fonction == FonctionBouton.Bascule ? Visibility.Visible : Visibility.Collapsed;
            p.Children.Add(bascule);
            fonction.SelectionChanged += (s, e) =>
            {
                if (fonction.SelectedIndex < 0) return;
                r.Fonction = (FonctionBouton)fonction.SelectedIndex;
                bascule.Visibility = r.Fonction == FonctionBouton.Bascule ? Visibility.Visible : Visibility.Collapsed;
                plugin.Sauvegarder();
            };

            p.Children.Add(ChoixCouleur("Couleur active", r.CouleurActif,
                v => { r.CouleurActif = v; plugin.Sauvegarder(); },
                () => choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.CouleursActives)));
            p.Children.Add(ChoixCouleur("Couleur repos", r.CouleurRepos,
                v => { r.CouleurRepos = v; plugin.Sauvegarder(); },
                () => choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.CouleursRepos)));

            var tous = BoutonAvix("APPLIQUER CES COULEURS À TOUS", false, () =>
            {
                foreach (var autre in plugin.Settings.Boutons) { autre.CouleurActif = r.CouleurActif; autre.CouleurRepos = r.CouleurRepos; }
                plugin.Sauvegarder();
            });
            tous.Margin = new Thickness(0, 18, 0, 0);
            tous.HorizontalAlignment = HorizontalAlignment.Left;
            p.Children.Add(tous);
            editeur.Child = p;
        }

        // =================================================================== animations
        private UIElement ConstruireAnimations()
        {
            var s = plugin.Settings;
            var p = new StackPanel();
            p.Children.Add(TitreCarte("Animations", "Jouées quand aucun jeu ne tourne. Clique sur une animation pour la voir sur la box."));

            Action<int> rien;
            p.Children.Add(Pilules(NomsAnimations, (int)s.AnimationHorsJeu, i =>
            {
                s.AnimationHorsJeu = (AnimationLed)i;
                choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.Animation);
                plugin.Sauvegarder();
            }, out rien));

            var g = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var col1 = new StackPanel();
            var vitesse = new Slider { Minimum = 0.2, Maximum = 3, Value = s.VitesseAnimation, Width = 260, TickFrequency = 0.1, IsSnapToTickEnabled = true };
            vitesse.ValueChanged += (o, e) => { s.VitesseAnimation = vitesse.Value; plugin.Sauvegarder(); };
            col1.Children.Add(Ligne("Vitesse", vitesse, 110));
            var lum = new Slider { Minimum = 5, Maximum = 100, Value = s.LuminositeAnimation, Width = 260, TickFrequency = 5, IsSnapToTickEnabled = true };
            lum.ValueChanged += (o, e) => { s.LuminositeAnimation = (int)lum.Value; plugin.Sauvegarder(); };
            col1.Children.Add(Ligne("Luminosité", lum, 110));

            var intro = new CheckBox { Content = "Intro au lancement d'une session (balayage de bas en haut)", IsChecked = s.IntroDemarrage, Margin = new Thickness(0, 12, 0, 0), Foreground = new SolidColorBrush(Colors.White), FontSize = 14 };
            intro.Checked += (o, e) => { s.IntroDemarrage = true; plugin.Sauvegarder(); };
            intro.Unchecked += (o, e) => { s.IntroDemarrage = false; plugin.Sauvegarder(); };
            col1.Children.Add(intro);
            var libres = new CheckBox { Content = "En jeu, les boutons sans fonction continuent l'animation", IsChecked = s.AnimerBoutonsLibresEnJeu, Margin = new Thickness(0, 6, 0, 0), Foreground = new SolidColorBrush(Colors.White), FontSize = 14 };
            libres.Checked += (o, e) => { s.AnimerBoutonsLibresEnJeu = true; plugin.Sauvegarder(); };
            libres.Unchecked += (o, e) => { s.AnimerBoutonsLibresEnJeu = false; plugin.Sauvegarder(); };
            col1.Children.Add(libres);
            Grid.SetColumn(col1, 0);
            g.Children.Add(col1);

            var col2 = ChoixCouleur("Couleur (respiration, vague, chenillard, scintillement, intro)", s.CouleurAnimation,
                v => { s.CouleurAnimation = v; plugin.Sauvegarder(); },
                () => choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.Animation));
            Grid.SetColumn(col2, 2);
            g.Children.Add(col2);
            p.Children.Add(g);
            return p;
        }

        // =================================================================== sélecteur de couleur
        /// <summary>Palette + code hex + curseurs R/V/B. "auChangement" sert à basculer l'aperçu.</summary>
        private static UIElement ChoixCouleur(string titre, string valeur, Action<string> enregistrer, Action auChangement)
        {
            var p = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            p.Children.Add(Libelle(titre));

            var haut = new StackPanel { Orientation = Orientation.Horizontal };
            var temoin = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), BorderBrush = new SolidColorBrush(Trait), Margin = new Thickness(0, 0, 10, 0) };
            var hex = new TextBox { Text = valeur, Width = 96, FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
            haut.Children.Add(temoin);
            haut.Children.Add(hex);
            p.Children.Add(haut);

            var nuancier = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            p.Children.Add(nuancier);

            var curseurs = new Slider[3];
            var lignesRvb = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            string[] noms = { "R", "V", "B" };
            Color[] teintes = { Color.FromRgb(255, 80, 80), Color.FromRgb(80, 220, 120), Color.FromRgb(90, 150, 255) };
            for (int i = 0; i < 3; i++)
            {
                curseurs[i] = new Slider { Minimum = 0, Maximum = 255, Width = 280, SmallChange = 1, LargeChange = 16, IsSnapToTickEnabled = true, TickFrequency = 1 };
                var l = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                l.Children.Add(new TextBlock { Text = noms[i], Width = 20, FontFamily = Titres, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(teintes[i]), VerticalAlignment = VerticalAlignment.Center });
                l.Children.Add(curseurs[i]);
                lignesRvb.Children.Add(l);
            }
            p.Children.Add(lignesRvb);

            bool occupe = false;
            Action<string, bool, bool> appliquer = (v, majHex, majCurseurs) =>
            {
                if (occupe) return;
                occupe = true;
                try
                {
                    string argb = AvixButtonBoxPlugin.Argb(v);
                    Color c = AvixButtonBoxPlugin.VersCouleur(argb);
                    temoin.Background = new SolidColorBrush(c);
                    string rgb = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
                    if (majHex) hex.Text = rgb;
                    if (majCurseurs) { curseurs[0].Value = c.R; curseurs[1].Value = c.G; curseurs[2].Value = c.B; }
                    enregistrer(rgb);
                    auChangement?.Invoke();
                }
                finally { occupe = false; }
            };

            foreach (var code in Palette)
            {
                string pc = code;
                var pastille = new Border
                {
                    Width = 30, Height = 30, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Trait), Cursor = Cursors.Hand, ToolTip = pc,
                    Background = new SolidColorBrush(AvixButtonBoxPlugin.VersCouleur(AvixButtonBoxPlugin.Argb(pc)))
                };
                pastille.MouseEnter += (s, e) => pastille.BorderBrush = new SolidColorBrush(Jaune);
                pastille.MouseLeave += (s, e) => pastille.BorderBrush = new SolidColorBrush(Trait);
                pastille.MouseLeftButtonUp += (s, e) => appliquer(pc, true, true);
                nuancier.Children.Add(pastille);
            }
            hex.TextChanged += (s, e) =>
            {
                string t = hex.Text.Trim().TrimStart('#');
                if (t.Length == 6) appliquer(t, false, true);
            };
            for (int i = 0; i < 3; i++)
                curseurs[i].ValueChanged += (s, e) =>
                    appliquer(Color.FromRgb((byte)curseurs[0].Value, (byte)curseurs[1].Value, (byte)curseurs[2].Value).ToString().Substring(3), true, false);

            // état initial, sans enregistrer ni toucher à l'aperçu
            Color c0 = AvixButtonBoxPlugin.VersCouleur(AvixButtonBoxPlugin.Argb(valeur));
            occupe = true;
            temoin.Background = new SolidColorBrush(c0);
            curseurs[0].Value = c0.R; curseurs[1].Value = c0.G; curseurs[2].Value = c0.B;
            occupe = false;
            return p;
        }

        // =================================================================== éléments de la charte
        /// <summary>Carte sombre arrondie avec un liseré.</summary>
        private static Border CarteDe(UIElement contenu, Thickness? marge = null)
        {
            return new Border
            {
                Background = new SolidColorBrush(Carte), BorderBrush = new SolidColorBrush(Trait), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(22, 18, 22, 20), Child = contenu,
                Margin = marge ?? new Thickness(0)
            };
        }

        /// <summary>Titre de carte : barre jaune + texte condensé italique en capitales, sous-titre gris.</summary>
        private static UIElement TitreCarte(string titre, string sousTitre)
        {
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var l = new StackPanel { Orientation = Orientation.Horizontal };
            l.Children.Add(new Border { Width = 5, Height = 22, Background = new SolidColorBrush(Jaune), CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
            l.Children.Add(new TextBlock { Text = titre.ToUpperInvariant(), FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 22, VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(l);
            if (!string.IsNullOrEmpty(sousTitre))
                p.Children.Add(new TextBlock { Text = sousTitre, Foreground = new SolidColorBrush(Doux), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(15, 4, 0, 0), FontSize = 13 });
            return p;
        }

        private static TextBlock Libelle(string t) =>
            new TextBlock
            {
                Text = t.ToUpperInvariant(), FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold,
                FontSize = 14, Foreground = new SolidColorBrush(Jaune), Margin = new Thickness(0, 16, 0, 6)
            };

        private static UIElement Ligne(string titre, UIElement controle, double largeurTitre)
        {
            var l = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) };
            l.Children.Add(new TextBlock { Text = titre, Width = largeurTitre, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Doux) });
            l.Children.Add(controle);
            return l;
        }

        /// <summary>Bouton à la charte : plein jaune (texte noir) ou contour jaune.</summary>
        private static Border BoutonAvix(string texte, bool plein, Action clic)
        {
            var t = new TextBlock { Text = texte, FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 14 };
            var b = new Border
            {
                Child = t, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), Padding = new Thickness(14, 6, 14, 6),
                BorderBrush = new SolidColorBrush(Jaune), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center
            };
            Action normal = () =>
            {
                b.Background = plein ? new SolidColorBrush(Jaune) : Brushes.Transparent;
                t.Foreground = new SolidColorBrush(plein ? Noir : Jaune);
            };
            normal();
            b.MouseEnter += (s, e) => { b.Background = new SolidColorBrush(Jaune); t.Foreground = new SolidColorBrush(Noir); };
            b.MouseLeave += (s, e) => normal();
            b.MouseLeftButtonUp += (s, e) => clic();
            return b;
        }

        /// <summary>Groupe de pilules à choix unique (style AVIX). "choisir" permet de changer la sélection depuis le code.</summary>
        private static UIElement Pilules(string[] textes, int initial, Action<int> auChoix, out Action<int> choisir)
        {
            var w = new WrapPanel();
            var bords = new Border[textes.Length];
            var mots = new TextBlock[textes.Length];
            int courant = initial;
            Action peindre = () =>
            {
                for (int i = 0; i < bords.Length; i++)
                {
                    bool on = i == courant;
                    bords[i].Background = on ? new SolidColorBrush(Jaune) : new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x22));
                    bords[i].BorderBrush = new SolidColorBrush(on ? Jaune : Trait);
                    mots[i].Foreground = new SolidColorBrush(on ? Noir : Colors.White);
                }
            };
            for (int i = 0; i < textes.Length; i++)
            {
                int k = i;
                mots[i] = new TextBlock { Text = textes[i].ToUpperInvariant(), FontFamily = Titres, FontStyle = FontStyles.Italic, FontWeight = FontWeights.Bold, FontSize = 14 };
                bords[i] = new Border
                {
                    Child = mots[i], CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand
                };
                bords[i].MouseEnter += (s, e) => { if (k != courant) bords[k].BorderBrush = new SolidColorBrush(Jaune); };
                bords[i].MouseLeave += (s, e) => { if (k != courant) bords[k].BorderBrush = new SolidColorBrush(Trait); };
                bords[i].MouseLeftButtonUp += (s, e) => { courant = k; peindre(); auChoix(k); };
                w.Children.Add(bords[i]);
            }
            peindre();
            choisir = k => { if (k == courant) return; courant = k; peindre(); auChoix(k); };
            return w;
        }
    }
}
