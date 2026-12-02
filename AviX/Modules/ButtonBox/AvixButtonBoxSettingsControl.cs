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
using Avix.Suite;

namespace Avix.ButtonBox
{
    /// <summary>
    /// Page de réglages du plugin, aux couleurs AVIX 3D (jaune chartreuse / noir / blanc).
    /// Construite en code (pas de XAML) : en-tête + box cliquable + éditeur du bouton + animations.
    /// AviX : couleurs, polices et petits éléments (cartes, titres, boutons, pilules) viennent du thème commun
    /// (Host/Theme*.cs) ; réglages, box cliquable, aperçu et sélecteur de couleur : logique inchangée.
    /// </summary>
    public class AvixButtonBoxSettingsControl : UserControl
    {
        // ------------------------------------------------------------ charte AVIX 3D
        private static readonly Color Jaune = AvixTheme.Accent;
        private static readonly Color Noir = AvixTheme.Black;
        private static readonly Color Trait = AvixTheme.Border;
        private static readonly Color Vert = AvixTheme.Ok;
        private static readonly Color Ambre = AvixTheme.Warn;
        // thème commun : Rajdhani pour les libellés des boutons de la box, DM Sans pour le texte
        private static readonly FontFamily Titres = AvixTheme.LabelFont;
        private static readonly FontFamily Texte = AvixTheme.BodyFont;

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
        private readonly AvixStatusPill pastilleEtat = new AvixStatusPill("Recherche de la box…", StatusLevel.Warn);
        private Action<int> choisirApercu;
        private int choisi = 0;

        public AvixButtonBoxSettingsControl(AvixButtonBoxPlugin plugin)
        {
            this.plugin = plugin;
            AvixTheme.Apply(this, false);

            var racine = AvixUi.PageStack();
            racine.MaxWidth = 1400;

            racine.Children.Add(EnTete());

            // ---------------- box à gauche (s'adapte à la largeur), éditeur à droite
            var ligne = new Grid();
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(11, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AvixUi.Gap) });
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
            racine.Children.Add(CarteDe(ConstruireAnimations()));

            // ---------------- réglages
            var reglages = new StackPanel();
            reglages.Children.Add(TitreCarte("Réglages", null));
            var seuilBox = AvixUi.TextField(plugin.Settings.SeuilEssencePct.ToString(), 80);
            seuilBox.TextChanged += (s, e) =>
            {
                if (double.TryParse(seuilBox.Text, out double v)) { plugin.Settings.SeuilEssencePct = v; plugin.Sauvegarder(); }
            };
            reglages.Children.Add(Ligne("Seuil essence basse (%)", seuilBox, 200));
            racine.Children.Add(CarteDe(reglages));

            // ---------------- pied de page
            racine.Children.Add(AvixUi.Footer());

            Content = AvixUi.Page(racine);

            Choisir(0);

            var minuterie = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            minuterie.Tick += (s, e) => Rafraichir();
            minuterie.Start();
            // on quitte la page : la box repasse en mode normal
            Unloaded += (s, e) => choisirApercu((int)AvixButtonBoxPlugin.ModeApercu.Direct);
        }

        // =================================================================== en-tête (thème commun)
        private UIElement EnTete()
        {
            // connexion à la box : pastille d'état + port + reconnecter
            var co = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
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
            var reco = BoutonAvix("Reconnecter", false, () => plugin.Reconnecter());
            reco.Margin = new Thickness(8, 0, 0, 0);
            co.Children.Add(reco);
            return AvixUi.PageHeader("BUTTON ", "BOX", "", "v" + AvixButtonBoxPlugin.Version,
                "Clique sur un bouton de ta box pour le régler.", co);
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
                    FontFamily = Titres, FontSize = 26, FontWeight = FontWeights.Bold,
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
            pastilleEtat.Set(plugin.EtatConnexion, ok ? StatusLevel.Ok : StatusLevel.Warn);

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
                Child = new TextBlock { Text = (b + 1).ToString("00"), FontFamily = AvixTheme.TitleFont, FontWeight = FontWeights.ExtraBold, FontSize = 22, Foreground = new SolidColorBrush(Noir), Margin = new Thickness(0, 2, 0, 2) }
            });
            tete.Children.Add(new TextBlock
            {
                Text = "BOUTON", FontFamily = AvixTheme.TitleFont, FontWeight = FontWeights.ExtraBold, FontSize = 22,
                Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            });
            p.Children.Add(tete);

            p.Children.Add(Libelle("Nom"));
            var nom = new TextBox { Text = r.Nom, FontSize = 14, FontFamily = Texte, MaxWidth = 360, MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Stretch };
            nom.TextChanged += (s, e) => { r.Nom = nom.Text; plugin.Sauvegarder(); };
            p.Children.Add(nom);

            p.Children.Add(Libelle("Fonction"));
            var fonction = new ComboBox { FontSize = 14, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var n in NomsFonctions) fonction.Items.Add(n);
            fonction.SelectedIndex = (int)r.Fonction;
            p.Children.Add(fonction);

            var bascule = BoutonAvix("Basculer (test)", false, () => { plugin.Settings.Bascules[b] = !plugin.Settings.Bascules[b]; });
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

            var tous = BoutonAvix("Appliquer ces couleurs à tous", false, () =>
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
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var col1 = new StackPanel();
            var vitesse = new Slider { Minimum = 0.2, Maximum = 3, Value = s.VitesseAnimation, Width = 260, TickFrequency = 0.1, IsSnapToTickEnabled = true };
            vitesse.ValueChanged += (o, e) => { s.VitesseAnimation = vitesse.Value; plugin.Sauvegarder(); };
            col1.Children.Add(Ligne("Vitesse", AvixUi.SliderRow(vitesse, v => "× " + v.ToString("0.0")), 110));
            var lum = new Slider { Minimum = 5, Maximum = 100, Value = s.LuminositeAnimation, Width = 260, TickFrequency = 5, IsSnapToTickEnabled = true };
            lum.ValueChanged += (o, e) => { s.LuminositeAnimation = (int)lum.Value; plugin.Sauvegarder(); };
            col1.Children.Add(Ligne("Luminosité", AvixUi.SliderRow(lum, v => v.ToString("0") + " %"), 110));

            var intro = new CheckBox { Content = "Intro au lancement d'une session (balayage de bas en haut)", IsChecked = s.IntroDemarrage, Margin = new Thickness(0, 12, 0, 0) };
            intro.Checked += (o, e) => { s.IntroDemarrage = true; plugin.Sauvegarder(); };
            intro.Unchecked += (o, e) => { s.IntroDemarrage = false; plugin.Sauvegarder(); };
            col1.Children.Add(intro);
            var libres = new CheckBox { Content = "En jeu, les boutons sans fonction continuent l'animation", IsChecked = s.AnimerBoutonsLibresEnJeu, Margin = new Thickness(0, 6, 0, 0) };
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
            var hex = new TextBox { Text = valeur, Width = 96, FontSize = 14, FontFamily = AvixTheme.MonoFont, MinHeight = 30, VerticalAlignment = VerticalAlignment.Center };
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

        // =================================================================== éléments de la charte (thème commun AviX)
        /// <summary>Carte sombre arrondie avec un liseré.</summary>
        private static Border CarteDe(UIElement contenu)
        {
            var b = AvixUi.Card(contenu);
            b.Margin = new Thickness(0, 0, 0, AvixUi.Gap);
            return b;
        }

        /// <summary>Titre de carte : titre Orbitron + trait jaune, sous-titre gris.</summary>
        private static UIElement TitreCarte(string titre, string sousTitre) => AvixUi.SectionTitle(titre, sousTitre);

        private static TextBlock Libelle(string t)
        {
            var l = AvixUi.Label(t);
            l.Margin = new Thickness(0, 16, 0, 6);
            l.HorizontalAlignment = HorizontalAlignment.Left;
            return l;
        }

        private static UIElement Ligne(string titre, UIElement controle, double largeurTitre) => AvixUi.FieldRow(titre, controle, largeurTitre);

        /// <summary>Bouton à la charte : principal jaune (plein) ou secondaire (contour).</summary>
        private static Button BoutonAvix(string texte, bool plein, Action clic)
        {
            var b = plein ? AvixUi.PrimaryButton(texte, clic) : AvixUi.SecondaryButton(texte, clic);
            b.VerticalAlignment = VerticalAlignment.Center;
            return b;
        }

        /// <summary>Groupe de pilules à choix unique (thème commun). "choisir" permet de changer la sélection depuis le code.</summary>
        private static UIElement Pilules(string[] textes, int initial, Action<int> auChoix, out Action<int> choisir)
            => AvixUi.Pills(textes, initial, auChoix, out choisir);
    }
}
