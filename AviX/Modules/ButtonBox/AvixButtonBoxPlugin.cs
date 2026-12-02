using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Management;
using System.Text;
using System.Threading;
using System.Windows.Media;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;

namespace Avix.ButtonBox
{
    /// <summary>
    /// AVIX Button Box — plugin SimHub.
    /// Pour chacun des 16 boutons, calcule l'état et la couleur de sa LED à partir des données du jeu
    /// et les publie en propriétés, utilisables dans l'éditeur LED de l'appareil :
    ///   AvixButtonBoxPlugin.B01_Couleur   "#FFRRGGBB"
    ///   AvixButtonBoxPlugin.B01_Actif     true / false
    ///   AvixButtonBoxPlugin.B01_Nom       nom donné au bouton
    /// Actions (Contrôles et événements) : AvixButtonBoxPlugin.Bascule01 ... Bascule16, ToutesBasculesOff
    ///
    /// AviX : ce n'est plus un plugin SimHub à part mais un MODULE de la suite (AvixModuleBase).
    /// Le nom de la classe est gardé exprès : il donne le préfixe historique "AvixButtonBoxPlugin." des propriétés
    /// et le nom de l'ancien fichier de réglages (PluginsData\Common\AvixButtonBoxPlugin.Reglages.json).
    /// En plus : "AviX.ButtonBox.B01_Couleur" etc. (voir Host/PropertyRegistry.cs).
    /// </summary>
    public class AvixButtonBoxPlugin : AvixModuleBase
    {
        public const int NbBoutons = 16;

        public AvixButtonBoxSettings Settings;
        public override string Id => "ButtonBox";
        public override string Title => "Button Box";
        public override string Description => "Couleurs, animations et bascules des 16 boutons de la button box AVIX (liaison USB directe).";
        public override string LegacyAssemblyName => "Avix.ButtonBox";
        public const string NomModule = "Button Box";   // propriétaire des ports COM (PortRegistry)

        public const string Version = "1.4";
        private readonly string[] couleurs = new string[NbBoutons];
        /// <summary>Couleur actuelle du bouton b (ordre de lecture), pour l'aperçu de la page.</summary>
        public string CouleurBouton(int b) => couleurs[b] ?? "#FF000000";
        private readonly bool[] actifs = new bool[NbBoutons];
        private bool enJeu;

        // 32 LEDs dans l'ordre du câblage (serpent depuis le haut-gauche), 2 LEDs par bouton
        public const int LedsParBouton = 2;
        public const int NbColonnes = 4;
        private Color[] leds = new Color[NbBoutons * LedsParBouton];
        /// <summary>Les 32 LEDs actuelles, dans l'ordre de la chaîne (pour l'aperçu de la page).</summary>
        public Color[] LedsActuelles => leds;
        /// <summary>Index dans la chaîne de la LED k (0 = haut-gauche, 1 = bas-droite) du bouton b.</summary>
        public static int IndexLed(int b, int k) => PositionChaine(b) * LedsParBouton + k;

        /// <summary>Aperçu forcé depuis la page de réglages (non sauvegardé).</summary>
        public ModeApercu Apercu = ModeApercu.Direct;
        public enum ModeApercu { Direct, CouleursActives, CouleursRepos, Animation }

        private bool enJeuAvant;
        private double debutIntro = -10;
        private readonly System.Diagnostics.Stopwatch chrono = System.Diagnostics.Stopwatch.StartNew();

        // ------------------------------------------------------------ cycle de vie
        public override void Init(PluginManager pluginManager)
        {
            Settings = this.ReadCommonSettings<AvixButtonBoxSettings>("Reglages", () => AvixButtonBoxSettings.ParDefaut());
            Settings.Normaliser();

            for (int i = 0; i < NbBoutons; i++)
            {
                int b = i;                       // capture pour les délégués
                string n = (b + 1).ToString("00");
                couleurs[b] = "#FF000000";
                this.AttachDelegate("B" + n + "_Couleur", () => couleurs[b]);
                this.AttachDelegate("B" + n + "_Actif", () => actifs[b]);
                this.AttachDelegate("B" + n + "_Nom", () => Settings.Boutons[b].Nom);
                this.AttachDelegate("B" + n + "_Bascule", () => Settings.Bascules[b]);

                this.AddAction("Bascule" + n, (pm, nomAction) =>
                {
                    Settings.Bascules[b] = !Settings.Bascules[b];
                });
            }
            this.AttachDelegate("EnJeu", () => enJeu);
            // Toutes les LEDs d'un coup : à mettre dans UN effet "contenu scripté" de 32 LEDs
            this.AttachDelegate("Connecte", () => port != null);
            this.AttachDelegate("Port", () => nomPort);
            this.AddAction("ToutesBasculesOff", (pm, nomAction) =>
            {
                for (int i = 0; i < NbBoutons; i++) Settings.Bascules[i] = false;
            });
            this.AddAction("Reconnecter", (pm, nomAction) => { reconnecter = true; });

            enMarche = true;
            fil = new Thread(BoucleSerie) { IsBackground = true, Name = "AVIX Button Box" };
            fil.Start();
        }

        public override void End(PluginManager pluginManager)
        {
            enMarche = false;
            try { fil?.Join(1500); } catch { }
            this.SaveCommonSettings("Reglages", Settings);
        }

        // ------------------------------------------------------------ liaison série directe avec la box
        // Le plugin parle lui-même à la Pro Micro (firmware AVIX v2) : "!" + 32 x RRGGBB, ~33 fois/s.
        // Aucun profil LED SimHub n'est nécessaire.
        public const int Baud = 115200;
        private readonly object verrou = new object();
        private string trame;
        private SerialPort port;
        private Thread fil;
        private volatile bool enMarche;
        private volatile bool reconnecter;
        private volatile string nomPort = "";
        private volatile string etatConnexion = "Recherche de la box...";
        /// <summary>Texte d'état pour la page de réglages.</summary>
        public string EtatConnexion => etatConnexion;
        public bool Connecte => port != null;
        public void Reconnecter() { reconnecter = true; }

        private void BoucleSerie()
        {
            string dernierEnvoi = null;
            int dernierTemps = 0;
            while (enMarche)
            {
                try
                {
                    if (reconnecter) { reconnecter = false; Fermer(); }
                    if (port == null)
                    {
                        port = TrouverBox();
                        if (port == null) { Attendre(3000); continue; }
                        dernierEnvoi = null;
                    }
                    string aEnvoyer;
                    lock (verrou) aEnvoyer = trame;
                    int maintenant = Environment.TickCount;
                    // envoi si changement, et au moins toutes les 500 ms (la box reprend la main après 2 s sans trame)
                    if (aEnvoyer != null && (aEnvoyer != dernierEnvoi || maintenant - dernierTemps > 500))
                    {
                        port.Write(aEnvoyer);
                        dernierEnvoi = aEnvoyer;
                        dernierTemps = maintenant;
                    }
                    Thread.Sleep(30);
                }
                catch (Exception ex)
                {
                    etatConnexion = "Liaison perdue (" + ex.Message + "), nouvelle recherche...";
                    Fermer();
                    Attendre(1000);
                }
            }
            Fermer();
        }

        private void Attendre(int ms)
        {
            for (int t = 0; t < ms && enMarche && !reconnecter; t += 100) Thread.Sleep(100);
        }

        /// <summary>Ports COM candidats : celui choisi dans les réglages, sinon les cartes Arduino 32U4 branchées.</summary>
        private static List<string> PortsCandidats(string choisi)
        {
            var res = new List<string>();
            if (!string.IsNullOrWhiteSpace(choisi)) { res.Add(choisi.Trim()); return res; }
            try
            {
                // Arduino (2341), SparkFun (1B4F), Arduino.org (2A03) : on ne sonde que ces cartes,
                // pour ne jamais déranger un volant, un pédalier ou un autre appareil série.
                using (var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'"))
                {
                    foreach (ManagementObject o in q.Get())
                    {
                        string id = (o["PNPDeviceID"] as string ?? "").ToUpperInvariant();
                        string nom = o["Name"] as string ?? "";
                        if (!(id.Contains("VID_2341") || id.Contains("VID_1B4F") || id.Contains("VID_2A03"))) continue;
                        int a = nom.LastIndexOf("(COM"), b = nom.LastIndexOf(')');
                        if (a >= 0 && b > a) res.Add(nom.Substring(a + 1, b - a - 1));
                    }
                }
            }
            catch { }
            return res;
        }

        public static string[] PortsDisponibles()
        {
            try { return SerialPort.GetPortNames(); } catch { return new string[0]; }
        }

        private SerialPort TrouverBox()
        {
            var noms = PortsCandidats(Settings.Port);
            if (noms.Count == 0)
            {
                etatConnexion = string.IsNullOrWhiteSpace(Settings.Port)
                    ? "Aucune carte Arduino Pro Micro trouvée (branche la box en USB)."
                    : Settings.Port + " introuvable.";
                nomPort = "";
                return null;
            }
            foreach (string nom in noms)
            {
                SerialPort p = null;
                string proprio;
                if (!PortRegistry.TryClaim(nom, NomModule, out proprio))
                {
                    etatConnexion = nom + " est déjà utilisé par le module " + proprio + " de la suite.";
                    continue;
                }
                try
                {
                    p = new SerialPort(nom, Baud) { DtrEnable = true, RtsEnable = true, ReadTimeout = 600, WriteTimeout = 500, NewLine = "\n" };
                    p.Open();
                    Thread.Sleep(300);
                    p.DiscardInBuffer();
                    p.Write("?");
                    string reponse = p.ReadLine();
                    if (reponse != null && reponse.StartsWith("AVIXBB"))
                    {
                        nomPort = nom;               // le port reste réservé (PortRegistry) jusqu'à Fermer()
                        etatConnexion = "Box connectée sur " + nom + (reponse.StartsWith("AVIXBB,1") ? " (firmware v1 : mets à jour pour les animations)" : "");
                        return p;
                    }
                    etatConnexion = nom + " répond, mais ce n'est pas le firmware AVIX (firmware SimHub ?).";
                }
                catch (UnauthorizedAccessException)
                {
                    etatConnexion = nom + " est déjà utilisé (désactive cette carte dans Arduino de SimHub).";
                }
                catch (TimeoutException)
                {
                    etatConnexion = nom + " ne répond pas : firmware AVIX pas installé ?";
                }
                catch (Exception ex)
                {
                    etatConnexion = nom + " : " + ex.Message;
                }
                try { p?.Close(); } catch { }
                PortRegistry.Release(nom, NomModule);
            }
            nomPort = "";
            return null;
        }

        private void Fermer()
        {
            try { port?.Close(); } catch { }
            if (port != null || nomPort != "") PortRegistry.Release(nomPort, NomModule);
            port = null;
            nomPort = "";
        }

        private static string Trame(Color[] l)
        {
            var sb = new StringBuilder(1 + l.Length * 6);
            sb.Append('!');
            foreach (var c in l) sb.Append(c.R.ToString("X2")).Append(c.G.ToString("X2")).Append(c.B.ToString("X2"));
            return sb.ToString();
        }

        public override System.Windows.Controls.Control CreateSettingsView()
        {
            return new AvixButtonBoxSettingsControl(this);
        }

        public void Sauvegarder()
        {
            this.SaveCommonSettings("Reglages", Settings);
        }

        // ------------------------------------------------------------ calcul à chaque trame
        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            enJeu = data.GameRunning && data.NewData != null;
            long t = Environment.TickCount;
            double sec = chrono.Elapsed.TotalSeconds;
            if (enJeu && !enJeuAvant && Settings.IntroDemarrage) debutIntro = sec;
            enJeuAvant = enJeu;

            for (int i = 0; i < NbBoutons; i++)
            {
                var r = Settings.Boutons[i];
                bool actif;
                bool clignote = false;           // true = la couleur "Actif" clignote
                bool alerte = false;             // true = clignotement rouge rapide prioritaire

                switch (r.Fonction)
                {
                    case FonctionBouton.CouleurFixe:
                        actif = true; break;
                    case FonctionBouton.Bascule:
                        actif = Settings.Bascules[i]; break;
                    case FonctionBouton.Contact:
                        actif = enJeu && Num("EngineIgnitionOn") > 0; break;
                    case FonctionBouton.Demarreur:
                        actif = enJeu && (Num("EngineStarted") > 0 || Num("EngineIgnitionOn") > 0);
                        clignote = actif && Num("EngineStarted") <= 0; break;
                    case FonctionBouton.Limiteur:
                        actif = enJeu && Num("PitLimiterOn") > 0;
                        clignote = actif;
                        alerte = enJeu && !actif && Num("IsInPitLane") > 0; break;
                    case FonctionBouton.DRS:
                        actif = enJeu && (Num("DRSEnabled") > 0 || Num("DRSAvailable") > 0);
                        clignote = actif && Num("DRSEnabled") <= 0; break;
                    case FonctionBouton.TC:
                        actif = enJeu && Num("TCActive") > 0; break;
                    case FonctionBouton.ABS:
                        actif = enJeu && Num("ABSActive") > 0; break;
                    case FonctionBouton.EssenceBasse:
                        double pct = Num("FuelPercent");
                        actif = enJeu && pct > 0 && pct < Settings.SeuilEssencePct;
                        clignote = actif; break;
                    case FonctionBouton.Drapeaux:
                        actif = false;
                        if (enJeu)
                        {
                            string c = CouleurDrapeau(t);
                            if (c != null) { couleurs[i] = c; actifs[i] = true; continue; }
                        }
                        break;
                    default:
                        actif = false; break;
                }

                actifs[i] = actif || alerte;
                if (alerte)
                    couleurs[i] = Clignote(t, 150) ? "#FFFF0000" : "#FF000000";
                else if (actif)
                    couleurs[i] = (!clignote || Clignote(t, 300)) ? Argb(r.CouleurActif) : "#FF000000";
                else
                    couleurs[i] = Argb(r.CouleurRepos);
            }

            // ---- tableau des 32 LEDs, dans l'ordre de la chaîne
            var anim = Animation(sec);
            var nouvelles = new Color[NbBoutons * LedsParBouton];
            for (int b = 0; b < NbBoutons; b++)
            {
                var r = Settings.Boutons[b];
                for (int k = 0; k < LedsParBouton; k++)
                {
                    int i = IndexLed(b, k);
                    Color c;
                    switch (Apercu)
                    {
                        case ModeApercu.CouleursActives: c = VersCouleur(Argb(r.CouleurActif)); break;
                        case ModeApercu.CouleursRepos: c = VersCouleur(Argb(r.CouleurRepos)); break;
                        case ModeApercu.Animation: c = anim[i]; break;
                        default:
                            if (!enJeu)
                                c = Settings.AnimationHorsJeu == AnimationLed.CouleursBoutons ? VersCouleur(couleurs[b]) : anim[i];
                            else if (r.Fonction == FonctionBouton.Aucune && Settings.AnimerBoutonsLibresEnJeu)
                                c = anim[i];
                            else
                                c = VersCouleur(couleurs[b]);
                            break;
                    }
                    nouvelles[i] = c;
                }
            }
            if (enJeu && Apercu == ModeApercu.Direct) Intro(sec, nouvelles);
            for (int b = 0; b < NbBoutons; b++)                       // propriétés Bxx_Couleur = 1re LED du bouton
                couleurs[b] = VersHex(nouvelles[IndexLed(b, 0)]);
            leds = nouvelles;
            string tr = Trame(nouvelles);
            lock (verrou) trame = tr;
        }

        // ------------------------------------------------------------ animations
        /// <summary>Position (mm, repère box : x à droite, y vers le haut) de la LED n° i de la chaîne.</summary>
        private static void PositionLed(int i, out double x, out double y)
        {
            int p = i / LedsParBouton, k = i % LedsParBouton;
            int ligne = p / NbColonnes, pos = p % NbColonnes;
            int col = ligne % 2 == 0 ? pos : NbColonnes - 1 - pos;
            double cx = 21 + 32 * col, cy = 136 - 32 * ligne;
            x = k == 0 ? cx - 9.5 : cx + 9.5;
            y = k == 0 ? cy + 9.5 : cy - 9.5;
        }

        private Color[] Animation(double sec)
        {
            int n = NbBoutons * LedsParBouton;
            var res = new Color[n];
            double s = sec * Settings.VitesseAnimation;
            double lum = Settings.LuminositeAnimation / 100.0;
            Color baseC = VersCouleur(Argb(Settings.CouleurAnimation));
            for (int i = 0; i < n; i++)
            {
                PositionLed(i, out double x, out double y);
                double u = x / 138.0, v = y / 164.0;           // 0..1
                Color c;
                switch (Settings.AnimationHorsJeu)
                {
                    case AnimationLed.ArcEnCiel:
                        c = Hsv(Frac(s * 0.12 + u * 0.55 + (1 - v) * 0.45), 1, 1); break;
                    case AnimationLed.CycleCouleurs:
                        c = Hsv(Frac(s * 0.08), 1, 1); break;
                    case AnimationLed.Respiration:
                        c = Echelle(baseC, 0.06 + 0.94 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * s / 3.2))); break;
                    case AnimationLed.Vague:
                        c = Echelle(baseC, 0.04 + 0.96 * Math.Pow(0.5 + 0.5 * Math.Cos(2 * Math.PI * (v * 0.9 - s * 0.45)), 6)); break;
                    case AnimationLed.Chenillard:
                        double m = (s * 14) % 62, tete = m < 31 ? m : 62 - m;
                        double f = Math.Max(0, 1 - Math.Abs(i - tete) / 5.0);
                        c = Echelle(baseC, 0.03 + 0.97 * f * f); break;
                    case AnimationLed.Scintillement:
                        double h1 = Hash(i * 7 + 3), h2 = Hash(i * 13 + 5);
                        double sc = Math.Max(0, Math.Sin(s * (1.2 + h1 * 2.4) + h2 * 2 * Math.PI));
                        c = Echelle(baseC, 0.04 + 0.96 * Math.Pow(sc, 12)); break;
                    case AnimationLed.CouleursBoutons:
                        c = VersCouleur(Argb(Settings.Boutons[ButtonDeLed(i)].CouleurRepos)); lum = 1; break;
                    default:
                        c = Colors.Black; break;
                }
                res[i] = Echelle(c, lum);
            }
            return res;
        }

        /// <summary>Intro au démarrage d'une session : balayage de bas en haut puis fondu vers les couleurs du jeu.</summary>
        private void Intro(double sec, Color[] ledsJeu)
        {
            double e = sec - debutIntro;
            if (e < 0 || e > 1.6) return;
            Color ci = VersCouleur(Argb(Settings.CouleurAnimation));
            for (int i = 0; i < ledsJeu.Length; i++)
            {
                PositionLed(i, out double x, out double y);
                double v = y / 164.0;
                if (e < 0.9)
                    ledsJeu[i] = v < e / 0.8 ? ci : Colors.Black;
                else
                    ledsJeu[i] = Melange(ci, ledsJeu[i], (e - 0.9) / 0.7);
            }
        }

        private static int ButtonDeLed(int i)
        {
            int p = i / LedsParBouton, ligne = p / NbColonnes, pos = p % NbColonnes;
            int col = ligne % 2 == 0 ? pos : NbColonnes - 1 - pos;
            return ligne * NbColonnes + col;
        }

        private static double Frac(double a) => a - Math.Floor(a);
        private static double Hash(int n) { double h = Math.Sin(n * 12.9898) * 43758.5453; return h - Math.Floor(h); }

        private static Color Echelle(Color c, double f)
        {
            f = Math.Max(0, Math.Min(1, f));
            return Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));
        }

        private static Color Melange(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        private static Color Hsv(double h, double s, double v)
        {
            double r = 0, g = 0, b = 0;
            int k = (int)(h * 6) % 6;
            double f = h * 6 - Math.Floor(h * 6), p = v * (1 - s), q = v * (1 - f * s), w = v * (1 - (1 - f) * s);
            switch (k)
            {
                case 0: r = v; g = w; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = w; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = w; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        public static string VersHex(Color c) => "#FF" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");

        /// <summary>Bouton (ordre de lecture) -> position dans la chaîne en serpent.</summary>
        public static int PositionChaine(int b)
        {
            int ligne = b / NbColonnes, col = b % NbColonnes;
            if (ligne % 2 == 1) col = NbColonnes - 1 - col;      // lignes 2 et 4 : de droite à gauche
            return ligne * NbColonnes + col;
        }

        public static Color VersCouleur(string argb)
        {
            try { return (Color)ColorConverter.ConvertFromString(argb); }
            catch { return Colors.Black; }
        }

        // ------------------------------------------------------------ outils
        private double Num(string champ)
        {
            try
            {
                object v = PluginManager.GetPropertyValue("DataCorePlugin.GameData." + champ);
                if (v == null) return 0;
                if (v is bool) return (bool)v ? 1 : 0;
                return Convert.ToDouble(v);
            }
            catch { return 0; }
        }

        private string CouleurDrapeau(long t)
        {
            if (Num("Flag_Black") > 0) return "#FFFFFFFF";
            if (Num("Flag_Yellow") > 0) return Clignote(t, 250) ? "#FFFFC800" : "#FF000000";
            if (Num("Flag_Blue") > 0) return "#FF005AFF";
            if (Num("Flag_White") > 0) return "#FFFFFFFF";
            if (Num("Flag_Checkered") > 0) return Clignote(t, 500) ? "#FFFFFFFF" : "#FF000000";
            if (Num("Flag_Green") > 0) return "#FF00DC3C";
            return null;
        }

        private static bool Clignote(long t, int periodeMs) => (t / periodeMs) % 2 == 0;

        /// <summary>"#RRGGBB" ou "#AARRGGBB" -> "#AARRGGBB" (format attendu par SimHub).</summary>
        public static string Argb(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return "#FF000000";
            hex = hex.Trim().TrimStart('#');
            if (hex.Length == 6) hex = "FF" + hex;
            if (hex.Length != 8) return "#FF000000";
            return "#" + hex.ToUpperInvariant();
        }
    }
}
