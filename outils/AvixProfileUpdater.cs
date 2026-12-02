// =====================================================================================================
//  Mise a jour des profils SimHub (dashboards, profils LED, liaisons de boutons...) : remplace les anciens noms
//  de proprietes / actions AVIX par les nouveaux (ou l'inverse pour revenir en arriere).
//     AvixButtonBoxPlugin.X  <->  AviX.ButtonBox.X
//     AvixBrakeCoach.X       <->  AviX.BrakeCoach.X
//     AvixTrackMap.X         <->  AviX.TrackMap.X
//     AvixLmuDashPlugin.X    <->  AviX.LmuDashSwitcher.X
//     AvixSuitePlugin.X      ->   AviX.X   (1re version de la suite, sens unique)
//  Utilise par "Mettre a jour les profils SimHub.bat" (via MettreAJourProfils.ps1, Add-Type) et par les tests.
//  ECRIT EN C# 5 (PowerShell 5.1 de Windows le compile tel quel) : pas de ?. ni $"" ni =>-membres.
//  Chaque fichier modifie est d'abord copie dans <SimHub>\AVIX_sauvegarde_profils\<date>\ (meme arborescence).
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

public static class AvixProfileUpdater
{
    // pas precede d'une lettre, d'un chiffre, de _ . \ / (evite "Avix.ButtonBox.AvixButtonBoxPlugin" et les chemins)
    static readonly Regex ToNewRx = new Regex(@"(?<![A-Za-z0-9_.\\/])(AvixButtonBoxPlugin|AvixBrakeCoach|AvixTrackMap|AvixLmuDashPlugin)\.(?=[A-Za-z_])", RegexOptions.CultureInvariant);
    // noms de la 1re version de la suite (plugin "AVIX Suite", classe AvixSuitePlugin) -> AviX
    static readonly Regex SuiteRx = new Regex(@"(?<![A-Za-z0-9_.\\/])AvixSuitePlugin\.(?=[A-Za-z_])", RegexOptions.CultureInvariant);
    static readonly Regex ToOldRx = new Regex(@"(?<![A-Za-z0-9_.\\/])AviX\.(ButtonBox|BrakeCoach|TrackMap|LmuDashSwitcher)\.(?=[A-Za-z_])", RegexOptions.CultureInvariant);

    static readonly string[] SkipExt = { ".dll", ".exe", ".pdb", ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".zip", ".7z", ".rar",
        ".mp3", ".wav", ".ogg", ".ttf", ".otf", ".woff", ".db", ".sqlite", ".bin", ".dat", ".cache", ".msi", ".simhubdash", ".bak", ".log" };
    static readonly string[] SkipDirs = { "AVIX_anciens_plugins", "AVIX_sauvegarde_profils", "Logs", ".git" };

    static string NewPrefixOf(string old)
    {
        if (old == "AvixButtonBoxPlugin") return "AviX.ButtonBox.";
        if (old == "AvixBrakeCoach") return "AviX.BrakeCoach.";
        if (old == "AvixLmuDashPlugin") return "AviX.LmuDashSwitcher.";
        return "AviX.TrackMap.";
    }

    static string OldPrefixOf(string module)
    {
        if (module == "ButtonBox") return "AvixButtonBoxPlugin.";
        if (module == "BrakeCoach") return "AvixBrakeCoach.";
        if (module == "LmuDashSwitcher") return "AvixLmuDashPlugin.";
        return "AvixTrackMap.";
    }

    /// <summary>Convertit un texte. toNew = anciens -> nouveaux noms ; sinon l'inverse.</summary>
    public static string Convert(string text, bool toNew, out int count)
    {
        int n = 0;
        string r;
        if (toNew)
        {
            r = ToNewRx.Replace(text, delegate (Match m) { n++; return NewPrefixOf(m.Groups[1].Value); });
            r = SuiteRx.Replace(r, delegate (Match m) { n++; return "AviX."; });
        }
        else r = ToOldRx.Replace(text, delegate (Match m) { n++; return OldPrefixOf(m.Groups[1].Value); });
        count = n;
        return r;
    }

    static bool IsSettingsFile(string name)
    {
        // fichiers de reglages des plugins AVIX eux-memes : jamais modifies
        return name.StartsWith("AviX.", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AvixSuitePlugin.", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AvixButtonBoxPlugin.", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AvixBrakeCoach.", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AvixTrackMap.", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("AvixLmuDashPlugin.", StringComparison.OrdinalIgnoreCase);
    }

    static Encoding Detect(byte[] b, out int bomLength)
    {
        bomLength = 0;
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { bomLength = 3; return new UTF8Encoding(true); }
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { bomLength = 2; return new UnicodeEncoding(false, true); }
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) { bomLength = 2; return new UnicodeEncoding(true, true); }
        return new UTF8Encoding(false);
    }

    static bool LooksBinary(byte[] b, int bom)
    {
        if (bom == 2) return false;  // UTF-16 : contient des 0 normalement
        int max = Math.Min(b.Length, 8192);
        for (int i = 0; i < max; i++) if (b[i] == 0) return true;
        return false;
    }

    /// <summary>Lit un fichier texte ; null si binaire, trop gros ou illisible.</summary>
    static string ReadText(string path, out byte[] raw, out Encoding enc, out int bom)
    {
        raw = null; enc = null; bom = 0;
        try
        {
            var fi = new FileInfo(path);
            if (fi.Length > 50L * 1024 * 1024) return null;
            raw = File.ReadAllBytes(path);
            enc = Detect(raw, out bom);
            if (LooksBinary(raw, bom)) return null;
            return enc.GetString(raw, bom, raw.Length - bom);
        }
        catch (Exception) { return null; }
    }

    static void Walk(string dir, List<string> files)
    {
        string[] sub, fs;
        try { sub = Directory.GetDirectories(dir); fs = Directory.GetFiles(dir); }
        catch (Exception) { return; }
        foreach (var f in fs)
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            if (Array.IndexOf(SkipExt, ext) >= 0) continue;
            if (IsSettingsFile(Path.GetFileName(f))) continue;
            files.Add(f);
        }
        foreach (var d in sub)
        {
            string name = Path.GetFileName(d);
            bool skip = false;
            foreach (var s in SkipDirs) if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) skip = true;
            if (!skip) Walk(d, files);
        }
    }

    /// <summary>Fichiers sous root qui contiennent des noms a convertir, avec le nombre de remplacements.</summary>
    public static List<KeyValuePair<string, int>> FindFiles(string root, bool toNew)
    {
        var all = new List<string>();
        Walk(root, all);
        var res = new List<KeyValuePair<string, int>>();
        foreach (var f in all)
        {
            byte[] raw; Encoding enc; int bom;
            string t = ReadText(f, out raw, out enc, out bom);
            if (t == null) continue;
            int n;
            Convert(t, toNew, out n);
            if (n > 0) res.Add(new KeyValuePair<string, int>(f, n));
        }
        return res;
    }

    /// <summary>Convertit un fichier apres l'avoir sauvegarde sous backupRoot (chemin relatif a root conserve). Renvoie le nombre de remplacements.</summary>
    public static int UpdateFile(string path, bool toNew, string root, string backupRoot)
    {
        byte[] raw; Encoding enc; int bom;
        string t = ReadText(path, out raw, out enc, out bom);
        if (t == null) return 0;
        int n;
        string r = Convert(t, toNew, out n);
        if (n == 0) return 0;
        string rel = path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length).TrimStart('\\', '/') : Path.GetFileName(path);
        string bak = Path.Combine(backupRoot, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(bak));
        File.WriteAllBytes(bak, raw);
        byte[] body = enc.GetBytes(r);
        byte[] outb = new byte[bom + body.Length];
        Array.Copy(raw, 0, outb, 0, bom);
        Array.Copy(body, 0, outb, bom, body.Length);
        File.WriteAllBytes(path, outb);
        return n;
    }
}
