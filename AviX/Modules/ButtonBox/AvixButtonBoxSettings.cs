using System.Collections.Generic;

namespace Avix.ButtonBox
{
    /// <summary>Ce que montre la LED d'un bouton.</summary>
    public enum FonctionBouton
    {
        Aucune,          // couleur "repos" (ou l'animation si l'option est cochée)
        CouleurFixe,     // toujours allumé, couleur "Actif"
        Bascule,         // on/off à chaque appui (action AvixButtonBoxPlugin.BasculeXX)
        Contact,         // contact mis
        Demarreur,       // moteur tournant (clignote si contact sans moteur)
        Limiteur,        // limiteur de stand (alerte si pit lane sans limiteur)
        DRS,             // DRS disponible / ouvert
        TC,              // antipatinage en action
        ABS,             // ABS en action
        EssenceBasse,    // essence sous le seuil
        Drapeaux         // drapeau en cours
    }

    /// <summary>Animation des LEDs (hors jeu, et en jeu pour les boutons sans fonction si l'option est cochée).</summary>
    public enum AnimationLed
    {
        Eteint,
        CouleursBoutons,   // pas d'animation : chaque bouton affiche sa couleur "repos"
        ArcEnCiel,
        CycleCouleurs,
        Respiration,
        Vague,
        Chenillard,
        Scintillement
    }

    public class ReglageBouton
    {
        public string Nom { get; set; } = "";
        public FonctionBouton Fonction { get; set; } = FonctionBouton.Aucune;
        public string CouleurActif { get; set; } = "#C1C107";   // jaune AVIX
        public string CouleurRepos { get; set; } = "#000000";   // éteint
    }

    public class AvixButtonBoxSettings
    {
        public List<ReglageBouton> Boutons { get; set; } = new List<ReglageBouton>();
        public double SeuilEssencePct { get; set; } = 10;
        public bool[] Bascules { get; set; } = new bool[16];
        /// <summary>Port COM de la box ("" = recherche automatique).</summary>
        public string Port { get; set; } = "";

        // ---- animations (v1.2)
        public AnimationLed AnimationHorsJeu { get; set; } = AnimationLed.ArcEnCiel;
        public string CouleurAnimation { get; set; } = "#C1C107";   // jaune AVIX
        public double VitesseAnimation { get; set; } = 1.0;      // 0,2 à 3
        public int LuminositeAnimation { get; set; } = 80;       // % (n'agit que sur les animations)
        public bool IntroDemarrage { get; set; } = true;         // balayage quand une session démarre
        public bool AnimerBoutonsLibresEnJeu { get; set; } = false;

        public static AvixButtonBoxSettings ParDefaut()
        {
            var s = new AvixButtonBoxSettings();
            var defaut = new[]
            {
                (FonctionBouton.Contact,     "Contact",   "#00DC3C", "#FF0000"),
                (FonctionBouton.Demarreur,   "Démarreur", "#00DC3C", "#000000"),
                (FonctionBouton.Limiteur,    "Limiteur",  "#005AFF", "#000000"),
                (FonctionBouton.DRS,         "DRS",       "#00DC3C", "#000000"),
                (FonctionBouton.TC,          "TC",        "#FFC800", "#000000"),
                (FonctionBouton.ABS,         "ABS",       "#FFC800", "#000000"),
                (FonctionBouton.EssenceBasse,"Essence",   "#FF0000", "#000000"),
                (FonctionBouton.Drapeaux,    "Drapeaux",  "#FFFFFF", "#000000"),
            };
            for (int i = 0; i < 16; i++)
            {
                var r = new ReglageBouton { Nom = "Bouton " + (i + 1) };
                if (i < defaut.Length)
                {
                    r.Fonction = defaut[i].Item1;
                    r.Nom = defaut[i].Item2;
                    r.CouleurActif = defaut[i].Item3;
                    r.CouleurRepos = defaut[i].Item4;
                }
                else
                {
                    r.Fonction = FonctionBouton.Bascule;     // lignes 3 et 4 : bascules on/off
                    r.CouleurActif = "#C1C107";
                    r.CouleurRepos = "#202000";
                }
                s.Boutons.Add(r);
            }
            return s;
        }

        /// <summary>Complète un réglage chargé d'une ancienne version.</summary>
        public void Normaliser()
        {
            if (Boutons == null) Boutons = new List<ReglageBouton>();
            var d = ParDefaut();
            while (Boutons.Count < 16) Boutons.Add(d.Boutons[Boutons.Count]);
            if (Bascules == null || Bascules.Length != 16) Bascules = new bool[16];
            if (string.IsNullOrWhiteSpace(CouleurAnimation)) CouleurAnimation = "#C1C107";
            if (VitesseAnimation < 0.2 || VitesseAnimation > 3) VitesseAnimation = 1.0;
            if (LuminositeAnimation < 5 || LuminositeAnimation > 100) LuminositeAnimation = 80;
        }
    }
}
