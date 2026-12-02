// Module "Lap Timer" (AviX Lap Timer, ecran tactile VoCore 4") : installe automatiquement les dashboards AVIX du Lap Timer.
//  Les dashboards (.simhubdash) et leurs polices sont livres dans donnees\AvixLapTimer ; "Installer dans SimHub.bat" les copie dans
//  SimHub\AvixLapTimer. Au demarrage de SimHub :
//    - chaque dashboard absent de SimHub\DashTemplates est installe ;
//    - apres une mise a jour d'AviX (nouvelle version), les dashboards du pack sont remis a jour (l'ancienne version est sauvegardee
//      dans SimHub\AvixLapTimer\Sauvegardes) si l'option est cochee ;
//    - les polices sont copiees dans SimHub\DashFonts et installees dans Windows pour le compte de l'utilisateur.
//  L'ecran lui-meme reste un appareil SimHub (VoCore) : on choisit le dashboard dans SimHub, comme avant.
// Proprietes (prefixe AviX.LapTimer.) : DashboardsInstalles, DashboardsDuPack.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;
using AvixLmuDash;

namespace Avix.LapTimer
{
    public class LapTimerSettings
    {
        public int Version = 1;
        public bool AutoInstall = true;            // installer ce qui manque au demarrage
        public bool UpdateOnNewVersion = true;     // remettre a jour le pack apres une mise a jour d'AviX
        public bool InstallFontsInWindows = true;
        public string LastPackVersion = "";        // version d'AviX qui a installe le pack la derniere fois
    }

    public class DashInfo
    {
        public string File = "";       // chemin du .simhubdash
        public string Name = "";       // dossier dans DashTemplates
        public bool Installed;
    }

    public class AvixLapTimer : AvixModuleBase
    {
        const string SettingsKey = "Settings";
        public LapTimerSettings Settings;
        public volatile string LastReport = "";
        volatile int _installed, _bundled;

        public override string Id { get { return "LapTimer"; } }
        public override string Title { get { return "Lap Timer"; } }
        public override string Description { get { return "AviX Lap Timer (écran VoCore 4\") : installe automatiquement ses dashboards dans SimHub."; } }
        public override Type LegacyType { get { return null; } }
        public override string LegacyAssemblyName { get { return null; } }

        public static string SimHubDir { get { return Path.GetDirectoryName(typeof(AvixLapTimer).Assembly.Location); } }
        public static string AssetsDir { get { return Path.Combine(SimHubDir, "AvixLapTimer"); } }
        public static string PackDir { get { return Path.Combine(AssetsDir, "Dashboards"); } }
        public static string FontsDir { get { return Path.Combine(AssetsDir, "Fonts"); } }
        public static string BackupDir { get { return Path.Combine(AssetsDir, "Sauvegardes"); } }
        public static string TemplatesDir { get { return Path.Combine(SimHubDir, "DashTemplates"); } }

        public override System.Windows.Controls.Control CreateSettingsView() { return new LapTimerSettingsView(this); }

        public override void Init(PluginManager pluginManager)
        {
            Settings = this.ReadCommonSettings<LapTimerSettings>(SettingsKey, () => new LapTimerSettings()) ?? new LapTimerSettings();
            if (Settings.LastPackVersion == null) Settings.LastPackVersion = "";
            this.AttachDelegate("DashboardsInstalles", () => _installed);
            this.AttachDelegate("DashboardsDuPack", () => _bundled);
            // en arriere-plan : ne ralentit pas le demarrage de SimHub
            new Thread(() =>
            {
                try
                {
                    bool update = Settings.UpdateOnNewVersion && Settings.LastPackVersion != Avix.Suite.AviX.Version && Settings.LastPackVersion != "";
                    if (Settings.AutoInstall || update) Install(update, true);
                    else Count();
                }
                catch (Exception ex) { SuiteLog.Error("Lap Timer : installation des dashboards : " + ex.Message); }
            }) { IsBackground = true, Name = "AviX LapTimer install" }.Start();
        }

        /// <summary>Dashboards du pack et leur etat (installe ou non).</summary>
        public static List<DashInfo> Pack()
        {
            var res = new List<DashInfo>();
            if (!Directory.Exists(PackDir)) return res;
            foreach (var file in Directory.GetFiles(PackDir, "*.simhubdash").OrderBy(f => Path.GetFileName(f)))
            {
                try
                {
                    using (var zip = ZipFile.OpenRead(file))
                    {
                        string root = DashInstaller.GetRootFolder(zip);
                        if (string.IsNullOrEmpty(root) || res.Any(r => string.Equals(r.Name, root, StringComparison.OrdinalIgnoreCase))) continue;
                        res.Add(new DashInfo { File = file, Name = root, Installed = Directory.Exists(Path.Combine(TemplatesDir, root)) });
                    }
                }
                catch (Exception) { }
            }
            return res;
        }

        void Count()
        {
            var p = Pack();
            _bundled = p.Count; _installed = p.Count(d => d.Installed);
        }

        /// <summary>Installe les polices et les dashboards du pack. overwrite = remplace ceux deja installes (sauvegarde avant).</summary>
        public string Install(bool overwrite, bool silent)
        {
            var report = new InstallReport();
            try
            {
                FontInstaller.Install(FontsDir, Path.Combine(SimHubDir, "DashFonts"), Settings.InstallFontsInWindows, report);
                if (overwrite) Backup(report);
                DashInstaller.Install(PackDir, TemplatesDir, overwrite, report);
                if (report.DashboardsInstalled > 0) AvixLmuDashPlugin.RunOnUi(DashApplier.RefreshDashboardList);
                Settings.LastPackVersion = Avix.Suite.AviX.Version;
                Save();
            }
            catch (Exception ex) { report.Errors.Add(ex.Message); }
            Count();
            string s = _bundled == 0
                ? "Aucun dashboard dans le pack (" + PackDir + "). Lance « Installer dans SimHub.bat » de la dernière version d'AviX."
                : report.Summary().Replace("Dashboards :", "Dashboards Lap Timer :");
            LastReport = s;
            if (!silent || report.DashboardsInstalled > 0 || report.Errors.Count > 0) SuiteLog.Info("Lap Timer : " + s.Replace(Environment.NewLine, " "));
            return s;
        }

        static void Backup(InstallReport report)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            foreach (var d in Pack().Where(x => x.Installed))
            {
                try
                {
                    string src = Path.Combine(TemplatesDir, d.Name), dst = Path.Combine(BackupDir, d.Name + "_" + stamp);
                    CopyDir(src, dst);
                }
                catch (Exception ex) { report.Errors.Add("sauvegarde " + d.Name + " : " + ex.Message); }
            }
        }

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data) { }

        public void Save() { try { this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SuiteLog.Error("Lap Timer reglages : " + ex.Message); } }

        public override void End(PluginManager pluginManager) { Save(); }
    }
}
