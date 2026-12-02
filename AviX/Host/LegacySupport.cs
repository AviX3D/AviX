// =====================================================================================================
//  Compatibilite avec les anciens plugins separes (Avix.ButtonBox.dll, AvixBrakeCoach.dll, AvixTrackMap.dll).
//
//  Reprise des reglages : les anciens plugins enregistraient avec this.SaveCommonSettings(cle, ...).
//  SimHub range ces fichiers dans <SimHub>\PluginsData\Common\<NomDeLaClasse>.<cle>.json
//  (A VERIFIER : deduit de fichiers reels du type "PluginsData\Common\IRacingExtraProperties.pitExitTrkPct.json",
//   https://www.simhubdash.com/community-2/simhub-support/iracing-extra-properties-not-populating-in-simhub).
//  Par prudence on cherche d'abord ce nom exact, puis tout .json du dossier dont le nom contient la classe ET la cle.
//  Les anciens fichiers ne sont JAMAIS modifies ni supprimes (retour arriere possible).
// =====================================================================================================
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Avix.Suite
{
    public static class LegacySupport
    {
        public static string SimHubFolder { get { return AppDomain.CurrentDomain.BaseDirectory; } }

        public static string CommonFolder { get { return Path.Combine(SimHubFolder, "PluginsData", "Common"); } }

        /// <summary>Nom de classe de la 1re version de la suite (plugin "AVIX Suite"), avant le renommage en AviX.</summary>
        public const string OldSuiteType = "AvixSuite" + "Plugin";

        /// <summary>
        /// Copie chaque "AvixSuitePlugin.&lt;cle&gt;.json" en "AviX.&lt;cle&gt;.json" s'il n'existe pas encore (renommage du plugin).
        /// Les anciens fichiers restent en place. Renvoie le nombre de fichiers copies.
        /// </summary>
        public static int MigrateOldSuiteFiles(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 0;
            int n = 0;
            foreach (var f in Directory.GetFiles(folder, OldSuiteType + ".*.json"))
            {
                string name = Path.GetFileName(f);
                if (!name.StartsWith(OldSuiteType + ".", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(folder, PropertyRegistry.NewPrefixType + name.Substring(OldSuiteType.Length));
                if (File.Exists(target)) continue;
                File.Copy(f, target);
                n++;
            }
            return n;
        }

        /// <summary>Fichier de reglages de la suite pour une cle (meme hypothese d'emplacement que ci-dessus).</summary>
        public static string NewSettingsFile(string folder, string newKey)
        {
            return Path.Combine(folder, PropertyRegistry.NewPrefixType + "." + newKey + ".json");
        }

        /// <summary>Ancien fichier de reglages, ou null. Pur (testable) : ne lit que les noms de fichiers.</summary>
        public static string FindLegacyFile(string folder, string legacyTypeName, string key)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(legacyTypeName) || !Directory.Exists(folder)) return null;
            string exact = Path.Combine(folder, legacyTypeName + "." + key + ".json");
            if (File.Exists(exact)) return exact;
            try
            {
                return new DirectoryInfo(folder).GetFiles("*.json")
                    .Where(f => !f.Name.StartsWith(PropertyRegistry.NewPrefixType + ".", StringComparison.Ordinal)   // casse exacte : "AviX." ne doit pas exclure "Avix.ButtonBox..."
                             && f.Name.IndexOf(legacyTypeName, StringComparison.OrdinalIgnoreCase) >= 0
                             && f.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Select(f => f.FullName)
                    .FirstOrDefault();
            }
            catch (Exception) { return null; }
        }

        /// <summary>Lit un ancien fichier de reglages (Newtonsoft, comme SimHub). null + message si illisible.</summary>
        public static T TryLoad<T>(string path, out string error) where T : class
        {
            error = null;
            try
            {
                var s = new JsonSerializerSettings
                {
                    ObjectCreationHandling = ObjectCreationHandling.Replace,   // listes par defaut remplacees, pas completees
                    MissingMemberHandling = MissingMemberHandling.Ignore,
                };
                var v = JsonConvert.DeserializeObject<T>(File.ReadAllText(path), s);
                if (v == null) error = "fichier vide";
                return v;
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        /// <summary>L'ancien plugin separe est-il encore la ? (assembly chargee dans SimHub, ou DLL dans le dossier SimHub)</summary>
        public static bool DetectLegacyPlugin(string assemblyName, out string detail)
        {
            detail = null;
            if (string.IsNullOrEmpty(assemblyName)) return false;
            try
            {
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string n; try { n = a.GetName().Name; } catch (Exception) { continue; }
                    if (string.Equals(n, assemblyName, StringComparison.OrdinalIgnoreCase))
                    {
                        detail = assemblyName + ".dll est chargé par SimHub";
                        return true;
                    }
                }
                string file = Path.Combine(SimHubFolder, assemblyName + ".dll");
                if (File.Exists(file)) { detail = file + " est présent"; return true; }
            }
            catch (Exception) { }
            return false;
        }
    }
}
