// =====================================================================================================
//  Mises a jour : au demarrage de SimHub (et sur le bouton "Verifier maintenant"), le plugin lit la derniere version
//  publiee sur GitHub (https://github.com/AviX3D/AviX/releases/latest) et l'affiche dans l'onglet General.
//  Lecture seule : rien n'est telecharge ni installe automatiquement (le DLL est verrouille tant que SimHub tourne).
//  API publique GitHub, sans compte : GET https://api.github.com/repos/AviX3D/AviX/releases/latest (User-Agent obligatoire).
// =====================================================================================================
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace Avix.Suite
{
    public sealed class UpdateInfo
    {
        public bool Checked;           // une reponse (bonne ou mauvaise) est arrivee
        public bool Available;         // version publiee plus recente que celle installee
        public string Latest = "";     // ex. "1.2.0"
        public string Url = "";        // page de la version sur GitHub
        public string DownloadUrl = "";// fichier joint (AviX.zip ou AviX.dll), sinon vide
        public string Notes = "";      // texte de la version (nouveautes)
        public string Error = "";      // vide si OK
        public DateTime When;
    }

    public static class UpdateChecker
    {
        public const string Repo = "AviX3D/AviX";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
        const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";

        static UpdateInfo _last = new UpdateInfo();
        static int _running;

        /// <summary>Dernier resultat connu (jamais null).</summary>
        public static UpdateInfo Last { get { return _last; } }

        /// <summary>Appele (sur un thread de fond) quand un resultat arrive.</summary>
        public static event Action<UpdateInfo> Changed;

        /// <summary>Lance la verification en arriere-plan (ignore si une verification est deja en cours).</summary>
        public static void CheckAsync(string currentVersion)
        {
            if (Interlocked.Exchange(ref _running, 1) == 1) return;
            var t = new Thread(() =>
            {
                UpdateInfo r;
                try { r = Parse(Download(), currentVersion); }
                catch (Exception ex) { r = new UpdateInfo { Checked = true, Error = Short(ex) }; }
                r.When = DateTime.Now;
                _last = r;
                Interlocked.Exchange(ref _running, 0);
                if (r.Error != "") SuiteLog.Info("mise a jour : verification impossible (" + r.Error + ")");
                else if (r.Available) SuiteLog.Info("mise a jour disponible : v" + r.Latest + " (installee : v" + currentVersion + ")");
                var h = Changed; if (h != null) try { h(r); } catch (Exception) { }
            }) { IsBackground = true, Name = "AviX update check" };
            t.Start();
        }

        static string Download()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception) { }
            var req = (HttpWebRequest)WebRequest.Create(Api);
            req.UserAgent = "AviX-SimHub-plugin";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 8000; req.ReadWriteTimeout = 8000;
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException ex)
            {
                var resp = ex.Response as HttpWebResponse;
                if (resp != null && resp.StatusCode == HttpStatusCode.NotFound) throw new Exception("aucune version publiée pour l'instant");
                throw;
            }
        }

        static string Short(Exception ex) { string m = ex.Message ?? ""; return m.Length > 120 ? m.Substring(0, 120) + "…" : m; }

        /// <summary>Lit la reponse JSON de GitHub (pur, teste).</summary>
        public static UpdateInfo Parse(string json, string currentVersion)
        {
            var r = new UpdateInfo { Checked = true };
            var o = JObject.Parse(json);
            string tag = (string)o["tag_name"] ?? "";
            r.Latest = CleanVersion(tag);
            r.Url = (string)o["html_url"] ?? ReleasesPage;
            r.Notes = ((string)o["body"] ?? "").Replace("\r\n", "\n").Trim();
            if (r.Notes.Length > 1500) r.Notes = r.Notes.Substring(0, 1500) + "…";
            var assets = o["assets"] as JArray;
            if (assets != null)
                foreach (var a in assets)
                {
                    string name = (string)a["name"] ?? "", url = (string)a["browser_download_url"] ?? "";
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    { if (r.DownloadUrl == "" || name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) r.DownloadUrl = url; }
                }
            if (r.Latest == "") r.Error = "version publiée sans numéro";
            else r.Available = IsNewer(r.Latest, currentVersion);
            return r;
        }

        /// <summary>"v1.2" -> "1.2" ; garde seulement chiffres et points.</summary>
        public static string CleanVersion(string tag)
        {
            var sb = new StringBuilder();
            foreach (char c in (tag ?? "").Trim().TrimStart('v', 'V'))
            {
                if (char.IsDigit(c) || c == '.') sb.Append(c);
                else break;   // "1.2.0-beta" -> "1.2.0"
            }
            return sb.ToString().Trim('.');
        }

        /// <summary>true si "latest" est strictement plus recent que "current" (1.10 &gt; 1.9, 1.1 == 1.1.0).</summary>
        public static bool IsNewer(string latest, string current)
        {
            Version a, b;
            if (!TryVersion(CleanVersion(latest), out a) || !TryVersion(CleanVersion(current), out b)) return false;
            return a > b;
        }

        static bool TryVersion(string s, out Version v)
        {
            v = null;
            if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split('.');
            int[] n = new int[4];
            for (int i = 0; i < parts.Length && i < 4; i++) if (!int.TryParse(parts[i], out n[i])) return false;
            v = new Version(n[0], n[1], n[2], n[3]);
            return true;
        }
    }
}
