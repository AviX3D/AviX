using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Avix.BrakeCoach.Core
{
    /// <summary>Lecture/ecriture JSON des references (un fichier par jeu + circuit + voiture).</summary>
    public sealed class ReferenceStore
    {
        public string Folder { get; private set; }
        public ReferenceStore(string folder) { Folder = folder; }

        public static string Sanitize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "inconnu";
            var sb = new StringBuilder();
            foreach (char c in s.Trim())
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '.' ? c : '_');
            string r = sb.ToString().Trim('.', '_');
            if (r.Length == 0) r = "inconnu";
            return r.Length > 60 ? r.Substring(0, 60) : r;
        }

        public static string FileName(string game, string track, string car)
        {
            return Sanitize(game) + "__" + Sanitize(track) + "__" + Sanitize(car) + ".json";
        }

        public string PathFor(string game, string track, string car) { return Path.Combine(Folder, FileName(game, track, car)); }

        public void Save(ReferenceLap r)
        {
            Directory.CreateDirectory(Folder);
            WriteFile(PathFor(r.Game, r.Track, r.Car), r);
        }

        public static void WriteFile(string path, ReferenceLap r)
        {
            string json = JsonConvert.SerializeObject(r, Formatting.Indented);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public bool TryLoad(string game, string track, string car, out ReferenceLap r)
        {
            string err;
            return TryReadFile(PathFor(game, track, car), out r, out err);
        }

        public static bool TryReadFile(string path, out ReferenceLap r, out string error)
        {
            r = null; error = null;
            try
            {
                if (!File.Exists(path)) { error = "Fichier introuvable."; return false; }
                var x = JsonConvert.DeserializeObject<ReferenceLap>(File.ReadAllText(path, Encoding.UTF8));
                if (x == null) { error = "Fichier vide."; return false; }
                if (!x.Validate(out error)) return false;
                r = x; return true;
            }
            catch (Exception ex) { error = "Fichier illisible : " + ex.Message; return false; }
        }

        public void Delete(string game, string track, string car)
        {
            try { string p = PathFor(game, track, car); if (File.Exists(p)) File.Delete(p); } catch { }
        }
    }
}
