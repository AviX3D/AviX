// =====================================================================================================
//  IAvixModule : un produit AVIX dans la suite (un onglet + ses proprietes/actions SimHub).
//
//  AJOUTER UN MODULE (exemple complet : Modules/LmuDashSwitcher, ancien plugin AvixLmuDashSwitcher.dll) :
//   1. Copier ses fichiers dans Modules/<Nom>/ et faire deriver sa classe principale de AvixModuleBase
//      (au lieu de IPlugin / IDataPlugin / IWPFSettingsV2) : Init/End/DataUpdate deviennent "override",
//      GetWPFSettingsControl devient CreateSettingsView(). Les appels this.AttachDelegate / this.AddAction /
//      this.ReadCommonSettings / this.SaveCommonSettings restent IDENTIQUES (AvixModuleBase a les memes noms).
//   2. GARDER LE NOM DE LA CLASSE de l'ancien plugin : c'est lui qui donne le prefixe historique des proprietes
//      (ex. classe AvixButtonBoxPlugin -> [AvixButtonBoxPlugin.B01_Couleur]) et le nom de l'ancien fichier de reglages.
//   3. Renseigner Id (cle des reglages + prefixe "AviX.<Id>."), Title, Description, LegacyAssemblyName
//      (nom de l'ancien DLL sans ".dll", pour detecter un doublon).
//   4. L'ajouter dans AviX.CreateModules() (ordre = ordre des onglets), ajouter l'ancien DLL dans
//      "Installer dans SimHub.bat" (liste ANCIENS) et un avertissement dans AviX.csproj (cible CopieDansSimHub).
//   5. Ressources embarquees de l'ancien plugin : les declarer dans AviX.csproj ET _verify/AvixSuite.Verify.csproj
//      avec un LogicalName qui ne casse pas son code (GetManifestResourceStream("nom")) ; un doublon = erreur de compilation.
//   6. Interface : utiliser le theme commun (Host/Theme.cs, Host/ThemeControls.cs, GUIDE.md section 10).
//   Un produit NOUVEAU (sans ancien plugin, ex. Wind) : LegacyType = null et LegacyAssemblyName = null (noms AviX.<Id>.* seulement).
//   Un module sans choix enregistre (ajoute dans une version plus recente) est active d'office seulement si son ancien
//   fichier de reglages existe (AviX.ApplyDefaultsForNewModules).
// =====================================================================================================
using System;
using GameReaderCommon;
using SimHub.Plugins;

namespace Avix.Suite
{
    public interface IAvixModule
    {
        /// <summary>Identifiant stable (sans espace) : cle des reglages "AviX.&lt;Id&gt;_..." et prefixe "AviX.&lt;Id&gt;.".</summary>
        string Id { get; }
        /// <summary>Nom affiche (onglet, liste des modules).</summary>
        string Title { get; }
        /// <summary>Une phrase pour l'onglet General.</summary>
        string Description { get; }
        /// <summary>true = module annonce mais pas encore disponible (onglet "bientot", ne peut pas etre active).</summary>
        bool IsPlaceholder { get; }
        /// <summary>Type dont le NOM est le prefixe historique des proprietes / actions / reglages (null = aucun).</summary>
        Type LegacyType { get; }
        /// <summary>Nom d'assembly de l'ancien plugin separe (ex. "Avix.ButtonBox"), null = aucun.</summary>
        string LegacyAssemblyName { get; }
        /// <summary>true entre Init et End (module en marche).</summary>
        bool Enabled { get; }

        /// <summary>Lit ses reglages, declare ses proprietes/actions, demarre ses threads / ports. Peut etre rappele apres End.</summary>
        void Init(AvixModuleContext context);
        /// <summary>Appele a chaque trame de donnees SimHub, seulement si le module est en marche.</summary>
        void DataUpdate(PluginManager pluginManager, ref GameData data);
        /// <summary>Arrete threads et ports, sauvegarde les reglages.</summary>
        void End();
        /// <summary>Contenu de l'onglet du module (appele seulement quand le module est en marche).</summary>
        System.Windows.Controls.Control CreateSettingsView();
    }
}
