// =====================================================================================================
//  AviX : UN seul plugin SimHub (un DLL, une entree dans le menu) qui regroupe les produits AVIX 3D.
//  Chaque produit est un module (Host/IAvixModule.cs) avec son onglet ; l'onglet "General" active / desactive.
//
//  API SimHub utilisee par cette classe = exactement celle du plugin AVIX Button Box compile et utilise chez le client :
//  IPlugin, IDataPlugin, IWPFSettingsV2, [PluginName/Author/Description], this.AttachDelegate, this.AddAction,
//  this.ReadCommonSettings, this.SaveCommonSettings. Seul ajout : PluginManager.AttachDelegate / AddAction avec un
//  parametre Type (voir Host/PropertyRegistry.cs pour les sources) pour garder les noms historiques.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameReaderCommon;
using SimHub.Plugins;

namespace Avix.Suite
{
    [PluginDescription("AVIX 3D : Button Box, Brake Coach, Track Map, Wind, LED Dash et LMU Dash Switcher dans un seul plugin (un onglet par produit).")]
    [PluginAuthor("AVIX 3D")]
    [PluginName("AviX")]
    public class AviX : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        public const string Version = "1.3";
        const string GeneralKey = "General";

        public PluginManager PluginManager { get; set; }
        public GeneralSettings General { get; private set; }
        public List<ModuleHost> Hosts { get; private set; }
        internal PropertyRegistry Registry { get; private set; }
        readonly object _settingsLock = new object();

        ImageSource _icon;
        bool _iconLoaded;

        public ImageSource PictureIcon
        {
            get
            {
                // icone AVIX blanche du theme (celle que le client voyait deja pour le LMU Dash Switcher) ; repli : icone jaune
                if (!_iconLoaded) { _iconLoaded = true; _icon = AvixTheme.Icon ?? LoadImage("Avix.Suite.icone_avix.png"); }
                return _icon;
            }
        }

        public string LeftMenuTitle { get { return "AviX"; } }

        /// <summary>Liste des modules, dans l'ordre des onglets.</summary>
        static List<IAvixModule> CreateModules()
        {
            return new List<IAvixModule>
            {
                new Avix.ButtonBox.AvixButtonBoxPlugin(),
                new Avix.BrakeCoach.AvixBrakeCoach(),
                new Avix.TrackMap.AvixTrackMap(),
                new Avix.Wind.AvixWind(),                                // nouveau produit (pas d'ancien plugin)
                new Avix.DashLeds.AvixDashLeds(),                        // nouveau produit (pas d'ancien plugin)
                new AvixLmuDash.AvixLmuDashPlugin(),                     // ancien AvixLmuDashSwitcher.dll v1.4.0
                new Avix.LightBox.AvixLightBox(),                        // LightBox (matrice LED) : mode appareil SimHub ou firmware AviX
                new Avix.LapTimer.AvixLapTimer(),                        // AviX Lap Timer (VoCore 4") : installe ses dashboards
                new Avix.Drink.AvixDrink(),                              // AVIX Drink (pompe a boisson), remplace l'appli Windows
            };
        }

        // ------------------------------------------------------------------ cycle de vie SimHub
        public void Init(PluginManager pluginManager)
        {
            SuiteLog.Info("demarrage v" + Version);
            try { int n = LegacySupport.MigrateOldSuiteFiles(LegacySupport.CommonFolder); if (n > 0) SuiteLog.Info(n + " fichier(s) de reglages de la 1re version (AVIX Suite) repris sous le nom AviX"); }
            catch (Exception ex) { SuiteLog.Error("reprise des reglages AVIX Suite : " + ex.Message); }
            General = this.ReadCommonSettings<GeneralSettings>(GeneralKey, () => new GeneralSettings { FirstRun = true }) ?? new GeneralSettings { FirstRun = true };
            General.Sanitize();
            Registry = new PropertyRegistry(this, General.Naming);
            Hosts = new List<ModuleHost>();
            foreach (var m in CreateModules()) Hosts.Add(new ModuleHost(m));

            ApplyDefaultsForNewModules();   // premier lancement, ou module ajoute a la suite depuis (ex. LMU Dash Switcher)
            General.FirstRun = false;

            this.AttachDelegate("Version", () => Version);
            this.AttachDelegate("MiseAJourDisponible", () => UpdateChecker.Last.Available);
            this.AttachDelegate("DerniereVersion", () => UpdateChecker.Last.Latest);
            if (General.CheckUpdates) UpdateChecker.CheckAsync(Version);
            foreach (var h in Hosts)
            {
                var host = h;
                this.AttachDelegate(host.Module.Id + ".ModuleActif", () => host.State == ModuleState.Running);
            }

            foreach (var h in Hosts)
            {
                if (h.Module.IsPlaceholder) continue;
                string detail;
                if (!General.IgnoreLegacyPlugins && LegacySupport.DetectLegacyPlugin(h.Module.LegacyAssemblyName, out detail))
                {
                    h.Block(detail);
                    SuiteLog.Error(h.Module.Title + " mis en pause : " + detail + ". Retire l'ancien DLL (Installer dans SimHub.bat le fait) puis redemarre SimHub.");
                    continue;
                }
                if (IsEnabled(h.Module)) h.Start(new AvixModuleContext(this, h.Module, false));
            }
            SaveGeneral();
        }

        /// <summary>
        /// Choix par defaut pour chaque module qui n'a pas encore de choix enregistre (premier lancement de la suite, ou
        /// module ajoute dans une version plus recente) : Button Box, Lap Timer et LightBox activees ; les autres actives seulement si leur ancien
        /// fichier de reglages existe (le client les utilisait). Sinon on n'ouvre ni port ni thread pour un produit absent.
        /// Un choix deja enregistre n'est jamais modifie.
        /// </summary>
        void ApplyDefaultsForNewModules()
        {
            foreach (var h in Hosts)
            {
                var m = h.Module;
                if (m.IsPlaceholder || General.ModuleEnabled.ContainsKey(m.Id)) continue;
                // Lap Timer (installe seulement des dashboards) et LightBox (mode Appareil SimHub par defaut : aucun port ouvert) : sans risque
                bool on = m.Id == "ButtonBox" || m.Id == "LapTimer" || m.Id == "LightBox";
                // Drink : actif d'office seulement si l'appli Windows AVIX Drink System a deja servi sur ce PC (sinon on ne sonde pas les ports COM)
                if (m.Id == "Drink") { try { on = File.Exists(Avix.Drink.AvixDrink.AppSettingsPath); } catch (Exception) { } }
                if (!on && m.LegacyType != null)
                {
                    try { on = Directory.Exists(LegacySupport.CommonFolder) && Directory.GetFiles(LegacySupport.CommonFolder, m.LegacyType.Name + ".*.json").Length > 0; }
                    catch (Exception) { }
                }
                General.ModuleEnabled[m.Id] = on;
            }
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            var hosts = Hosts;
            if (hosts == null) return;
            for (int i = 0; i < hosts.Count; i++) hosts[i].DataUpdate(pluginManager, ref data);
        }

        public void End(PluginManager pluginManager)
        {
            if (Hosts != null) foreach (var h in Hosts) h.Stop();
            SaveGeneral();
            SuiteLog.Info("arret");
        }

        public System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            return new SuiteSettingsView(this);
        }

        // ------------------------------------------------------------------ activation des modules (onglet General)
        public bool IsEnabled(IAvixModule m)
        {
            bool on;
            return !m.IsPlaceholder && General.ModuleEnabled.TryGetValue(m.Id, out on) && on;
        }

        /// <summary>Active / desactive tout de suite (demarre ou arrete threads et ports). Renvoie un message pour l'ecran.</summary>
        public string SetModuleEnabled(ModuleHost h, bool enabled)
        {
            if (h.Module.IsPlaceholder) return h.Module.Title + " n'est pas encore disponible.";
            General.ModuleEnabled[h.Module.Id] = enabled;
            SaveGeneral();
            if (!enabled) { h.Stop(); return h.Module.Title + " désactivé (port et thread arrêtés)."; }
            if (h.State == ModuleState.BlockedByLegacy) return h.Module.Title + " reste en pause : l'ancien plugin est encore installé.";
            bool ok = h.Start(new AvixModuleContext(this, h.Module, false));
            return ok ? h.Module.Title + " activé." : h.Module.Title + " : " + h.StatusText;
        }

        public string SetIgnoreLegacy(bool ignore)
        {
            General.IgnoreLegacyPlugins = ignore;
            SaveGeneral();
            if (!ignore) return "Redémarre SimHub pour remettre la protection en place.";
            var msg = new List<string>();
            foreach (var h in Hosts)
            {
                if (h.State != ModuleState.BlockedByLegacy) continue;
                h.Unblock();
                if (IsEnabled(h.Module)) { h.Start(new AvixModuleContext(this, h.Module, false)); msg.Add(h.Module.Title); }
            }
            return msg.Count == 0 ? "Protection désactivée." : "Démarré malgré l'ancien plugin : " + string.Join(", ", msg) + ".";
        }

        public void SetNaming(PropertyNaming naming)
        {
            General.Naming = naming;
            SaveGeneral();
        }

        /// <summary>Relit les anciens reglages des modules en marche (bouton de l'onglet General). Renvoie un compte rendu.</summary>
        public string ReimportLegacySettings()
        {
            var done = new List<string>();
            foreach (var h in Hosts)
            {
                if (h.State != ModuleState.Running) continue;
                lock (_settingsLock) General.MigrationsDone.RemoveAll(k => k.StartsWith(h.Module.Id + "_", StringComparison.Ordinal));
                int before = General.MigrationLog.Count;
                h.Stop();
                h.Start(new AvixModuleContext(this, h.Module, true));
                if (General.MigrationLog.Count > before) done.Add(h.Module.Title);
            }
            SaveGeneral();
            return done.Count == 0 ? "Aucun ancien fichier de réglages trouvé pour les modules en marche." : "Anciens réglages repris pour : " + string.Join(", ", done) + ".";
        }

        // ------------------------------------------------------------------ reglages des modules (+ reprise des anciens)
        internal static string NewKey(IAvixModule m, string key) { return m.Id + "_" + key; }

        internal T ReadModuleSettings<T>(IAvixModule m, string key, Func<T> defaultValue, bool force) where T : class
        {
            string newKey = NewKey(m, key);
            bool pending;
            lock (_settingsLock) pending = !General.MigrationsDone.Contains(newKey);
            if ((pending || force) && m.LegacyType != null)
            {
                string folder = LegacySupport.CommonFolder;
                if (force || !File.Exists(LegacySupport.NewSettingsFile(folder, newKey)))
                {
                    string path = LegacySupport.FindLegacyFile(folder, m.LegacyType.Name, key);
                    if (path != null)
                    {
                        string err;
                        T old = LegacySupport.TryLoad<T>(path, out err);
                        if (old != null)
                        {
                            try { this.SaveCommonSettings(newKey, old); } catch (Exception ex) { SuiteLog.Error("sauvegarde " + newKey + " : " + ex.Message); }
                            Note(newKey, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " : " + m.Title + " : réglages repris de " + path);
                            return old;
                        }
                        SuiteLog.Error(m.Title + " : ancien fichier illisible " + path + " : " + err + " (reglages par defaut ; nouvel essai au prochain demarrage)");
                        return Read(newKey, defaultValue);
                    }
                }
                Note(newKey, null);
            }
            return Read(newKey, defaultValue);
        }

        T Read<T>(string newKey, Func<T> defaultValue) where T : class
        {
            try { return this.ReadCommonSettings<T>(newKey, defaultValue) ?? defaultValue(); }
            catch (Exception ex) { SuiteLog.Error("lecture " + newKey + " : " + ex.Message + " (reglages par defaut)"); return defaultValue(); }
        }

        void Note(string newKey, string log)
        {
            lock (_settingsLock)
            {
                if (!General.MigrationsDone.Contains(newKey)) General.MigrationsDone.Add(newKey);
                if (log != null) { General.MigrationLog.Add(log); SuiteLog.Info(log); }
            }
            SaveGeneral();
        }

        internal void SaveModuleSettings<T>(IAvixModule m, string key, T value)
        {
            try { this.SaveCommonSettings(NewKey(m, key), value); }
            catch (Exception ex) { SuiteLog.Error(m.Title + " : sauvegarde des reglages impossible : " + ex.Message); }
        }

        public void SaveGeneral()
        {
            try { lock (_settingsLock) { General.Sanitize(); this.SaveCommonSettings(GeneralKey, General); } }
            catch (Exception ex) { SuiteLog.Error("sauvegarde General : " + ex.Message); }
        }

        internal static BitmapImage LoadImage(string resource)
        {
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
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
            catch (Exception) { return null; }
        }
    }
}
