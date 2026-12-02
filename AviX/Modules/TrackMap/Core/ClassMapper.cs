using System;
using System.Collections.Generic;
using System.Text;

namespace Avix.TrackMap.Core
{
    /// <summary>Nom de classe du jeu -> index de palette (0..7) et libelle court. Table modifiable (PluginSettings.ClassTable).</summary>
    public sealed class ClassMapper
    {
        public const int OtherIndex = 5;
        readonly ClassEntry[] _table;

        public ClassMapper(IEnumerable<ClassEntry> table)
        {
            var l = new List<ClassEntry>();
            if (table != null) foreach (var e in table) if (e != null && !string.IsNullOrWhiteSpace(e.Match)) l.Add(new ClassEntry(e.Match.Trim(), Math.Max(0, Math.Min(7, e.Index)), CleanLabel(e.Label)));
            _table = l.ToArray();
        }

        /// <summary>
        /// Ordre important : "lmgt3" avant "gt3", "gte" et "gt4" distincts. Correspondance par sous-chaine, sans casse.
        /// Hypercar/LMH/LMDh -> 0, LMP2 -> 1, LMGT3/GT3 -> 2, GTE -> 3, GT4 -> 4, sinon 5 (spec 4).
        /// </summary>
        public static List<ClassEntry> DefaultTable()
        {
            return new List<ClassEntry>
            {
                new ClassEntry("hyper", 0, "HYP"),
                new ClassEntry("lmdh", 0, "HYP"),
                new ClassEntry("lmh", 0, "HYP"),
                new ClassEntry("lmp2", 1, "LMP2"),
                new ClassEntry("lmgt3", 2, "GT3"),
                new ClassEntry("gt3", 2, "GT3"),
                new ClassEntry("gte", 3, "GTE"),
                new ClassEntry("gt4", 4, "GT4"),
            };
        }

        public ClassEntry Find(string cls)
        {
            if (string.IsNullOrWhiteSpace(cls)) return null;
            string c = cls.Trim().ToLowerInvariant();
            foreach (var e in _table) if (c.IndexOf(e.Match.ToLowerInvariant(), StringComparison.Ordinal) >= 0) return e;
            return null;
        }

        public byte Index(string cls)
        {
            var e = Find(cls);
            return (byte)(e != null ? e.Index : OtherIndex);
        }

        /// <summary>Libelle court (<= 4 caracteres ASCII majuscules) : celui de la table, sinon les 4 premiers car. alphanumeriques de la classe.</summary>
        public string Label(string cls)
        {
            var e = Find(cls);
            if (e != null && !string.IsNullOrEmpty(e.Label)) return e.Label;
            return CleanLabel(cls);
        }

        public static string CleanLabel(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string f = Ascii.Fold(s);
            var sb = new StringBuilder();
            foreach (char c in f)
            {
                if (char.IsLetterOrDigit(c) && c < 128) sb.Append(char.ToUpperInvariant(c));
                if (sb.Length >= 4) break;
            }
            return sb.ToString();
        }
    }

    public static class Ascii
    {
        /// <summary>Retire les accents et remplace le reste du non-ASCII par '?'. Les polices de la matrice sont ASCII.</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in d)
            {
                var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (c < 32 || c == 127) continue;
                sb.Append(c < 128 ? c : '?');
            }
            return sb.ToString();
        }
    }
}
