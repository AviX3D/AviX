using System;
using System.Collections.Generic;

namespace Avix.Suite
{
    /// <summary>Reglages de l'onglet General (fichier PluginsData\Common\AviX.General.json).</summary>
    public sealed class GeneralSettings
    {
        /// <summary>true tant que la suite n'a jamais enregistre ce fichier (premier lancement).</summary>
        public bool FirstRun = false;
        /// <summary>Module active ? (cle = IAvixModule.Id)</summary>
        public Dictionary<string, bool> ModuleEnabled = new Dictionary<string, bool>();
        public PropertyNaming Naming = PropertyNaming.Both;
        /// <summary>Demarrer les modules meme si l'ancien plugin separe est encore la (deconseille : doublons).</summary>
        public bool IgnoreLegacyPlugins = false;
        /// <summary>Verifier sur GitHub au demarrage s'il existe une version plus recente (AviX3D/AviX).</summary>
        public bool CheckUpdates = true;
        /// <summary>Reprises d'anciens reglages deja traitees (cle = "&lt;Id&gt;_&lt;cle&gt;").</summary>
        public List<string> MigrationsDone = new List<string>();
        /// <summary>Journal lisible des reprises (affiche dans l'onglet General).</summary>
        public List<string> MigrationLog = new List<string>();

        public void Sanitize()
        {
            if (ModuleEnabled == null) ModuleEnabled = new Dictionary<string, bool>();
            if (MigrationsDone == null) MigrationsDone = new List<string>();
            if (MigrationLog == null) MigrationLog = new List<string>();
            if (!Enum.IsDefined(typeof(PropertyNaming), Naming)) Naming = PropertyNaming.Both;
            while (MigrationLog.Count > 30) MigrationLog.RemoveAt(0);
        }
    }

    internal static class SuiteLog
    {
        public static void Info(string m) { try { SimHub.Logging.Current.Info("AviX : " + m); } catch (Exception) { } }
        public static void Error(string m) { try { SimHub.Logging.Current.Error("AviX : " + m); } catch (Exception) { } }
    }

    /// <summary>
    /// Evite que deux modules ouvrent le meme port COM (ex. Button Box reglee a la main sur le port de l'ecran Track Map).
    /// Dans un meme SimHub, un 2e Open() echouerait de toute facon : ceci donne juste un message clair.
    /// </summary>
    public static class PortRegistry
    {
        static readonly Dictionary<string, string> Owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static bool TryClaim(string port, string owner, out string currentOwner)
        {
            lock (Owners)
            {
                port = (port ?? "").Trim();
                if (Owners.TryGetValue(port, out currentOwner) && currentOwner != owner) return false;
                Owners[port] = owner; currentOwner = owner;
                return true;
            }
        }

        public static void Release(string port, string owner)
        {
            lock (Owners)
            {
                port = (port ?? "").Trim();
                string o;
                if (Owners.TryGetValue(port, out o) && o == owner) Owners.Remove(port);
            }
        }

        public static string OwnerOf(string port)
        {
            lock (Owners) { string o; return Owners.TryGetValue((port ?? "").Trim(), out o) ? o : null; }
        }
    }
}
