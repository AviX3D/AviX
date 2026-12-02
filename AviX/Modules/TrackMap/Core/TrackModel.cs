using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Avix.TrackMap.Core
{
    /// <summary>Un trace appris : echantillons bruts (pour pivoter / miroiter) + pixels prets a envoyer. Format JSON = fichier d'import/export.</summary>
    public sealed class TrackModel
    {
        public const string FormatName = "avix-trackmap";

        public string Format = FormatName;
        public int Version = 1;
        public string Game = "", Circuit = "", Layout = "", Name = "";
        public string Created = "";
        public int QuarterTurns;           // rotation manuelle (x 90 deg)
        public bool Mirror;
        public double AutoAngleDeg;
        public int S1End = 21845, S2End = 43690;
        public bool SectorsFromGame;
        public int Breaks;
        public double[][] Raw;             // [x, z, frac]  (peut etre null pour un trace importe sans brut)
        public int[][] Points;             // [x, y, frac]
        public int PointsCrc;

        [JsonIgnore] public uint TrackId { get { return Wire.TrackId(Game, Circuit, Layout); } }
        [JsonIgnore] public string TrackIdHex { get { return Fmt.Hex32(TrackId); } }
        [JsonIgnore] public bool CanReorient { get { return Raw != null && Raw.Length >= 8; } }
        [JsonIgnore] public int PointCount { get { return Points == null ? 0 : Points.Length; } }

        public TrackModel Clone() { return (TrackModel)MemberwiseClone(); }   // les tableaux ne sont jamais modifies sur place (SetPoints en recree)

        public TrackPoint[] GetPoints()
        {
            var p = new TrackPoint[Points == null ? 0 : Points.Length];
            for (int i = 0; i < p.Length; i++) p[i] = new TrackPoint(Points[i][0], Points[i][1], Points[i][2]);
            return p;
        }

        public void SetPoints(TrackPoint[] pts)
        {
            Points = new int[pts.Length][];
            for (int i = 0; i < pts.Length; i++) Points[i] = new[] { (int)pts[i].X, (int)pts[i].Y, (int)pts[i].Frac };
            PointsCrc = Wire.PointsCrc(pts);
        }

        public string DisplayName()
        {
            string n = !string.IsNullOrWhiteSpace(Name) ? Name : (Circuit + (string.IsNullOrWhiteSpace(Layout) ? "" : " " + Layout));
            string a = Ascii.Fold(n).Trim();
            return a.Length > 23 ? a.Substring(0, 23) : a;
        }

        public static IList<Sample> ToSamples(double[][] raw)
        {
            var l = new List<Sample>(raw.Length);
            foreach (var r in raw) l.Add(new Sample(r[0], r[1], r[2]));
            return l;
        }

        public static double[][] FromSamples(IList<Sample> s)
        {
            var r = new double[s.Count][];
            for (int i = 0; i < r.Length; i++) r[i] = new[] { Math.Round(s[i].X, 2), Math.Round(s[i].Z, 2), Math.Round(s[i].F, 6) };
            return r;
        }

        /// <summary>Cree un TrackModel a partir d'un tour appris.</summary>
        public static TrackModel Create(string game, string circuit, string layout, string name, IList<Sample> samples, int s1End, int s2End,
            bool sectorsFromGame, int quarterTurns, bool mirror, out string error)
        {
            error = null;
            var m = new TrackModel
            {
                Game = game ?? "", Circuit = circuit ?? "", Layout = layout ?? "", Name = name ?? "",
                Created = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture),
                QuarterTurns = ((quarterTurns % 4) + 4) % 4, Mirror = mirror,
                S1End = s1End, S2End = s2End, SectorsFromGame = sectorsFromGame,
                Raw = FromSamples(samples)
            };
            return m.Rebuild(out error) ? m : null;
        }

        /// <summary>Recalcule les pixels a partir des echantillons bruts avec la rotation / le miroir courants.</summary>
        public bool Rebuild(out string error)
        {
            error = null;
            if (!CanReorient) { error = "Ce trace a ete importe sans donnees brutes : rotation et miroir indisponibles (reapprenez-le)."; return false; }
            var r = TrackBuilder.Build(ToSamples(Raw), QuarterTurns, Mirror);
            if (!r.Ok) { error = r.Failure; return false; }
            SetPoints(r.Points);
            AutoAngleDeg = r.AutoAngleDeg; Breaks = r.Breaks;
            return true;
        }

        /// <summary>Controle complet d'un modele lu depuis un fichier (import) : jamais de crash sur un JSON hostile.</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (Format != FormatName) { error = "Ce fichier n'est pas un trace AVIX Track Map."; return false; }
            if (Version != 1) { error = "Version de fichier non prise en charge (" + Version + ")."; return false; }
            if (string.IsNullOrWhiteSpace(Game) && string.IsNullOrWhiteSpace(Circuit)) { error = "Jeu et circuit manquants."; return false; }
            if (Points == null) { error = "Points manquants."; return false; }
            foreach (var p in Points) if (p == null || p.Length != 3 || p[0] < 0 || p[0] > 255 || p[1] < 0 || p[1] > 255 || p[2] < 0 || p[2] > 65535) { error = "Point mal forme."; return false; }
            string e;
            if (!TrackBuilder.ValidatePoints(GetPoints(), out e)) { error = "Points invalides : " + e; return false; }
            if (S1End <= 0 || S2End <= S1End || S2End >= 65535) { error = "Limites de secteurs invalides."; return false; }
            if (Raw != null)
            {
                if (Raw.Length > 20000) { error = "Trop d'echantillons bruts."; return false; }
                foreach (var r in Raw) if (r == null || r.Length != 3 || double.IsNaN(r[0]) || double.IsNaN(r[1]) || double.IsNaN(r[2])) { error = "Echantillon brut mal forme."; return false; }
            }
            PointsCrc = Wire.PointsCrc(GetPoints());
            QuarterTurns = ((QuarterTurns % 4) + 4) % 4;
            return true;
        }
    }

    /// <summary>Fichiers JSON : un par jeu + circuit + trace, dans le dossier de donnees du plugin.</summary>
    public sealed class TrackStore
    {
        public string Folder { get; private set; }
        public TrackStore(string folder) { Folder = folder; }

        public static string Sanitize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "inconnu";
            var sb = new StringBuilder();
            foreach (char c in s.Trim()) sb.Append(c < 128 && (char.IsLetterOrDigit(c) || c == '-') ? c : '_');
            string r = sb.ToString().Trim('_');
            if (r.Length == 0) r = "inconnu";
            return r.Length > 40 ? r.Substring(0, 40) : r;
        }

        public static string FileName(string game, string circuit, string layout)
        {
            return Sanitize(game) + "__" + Sanitize(circuit) + "__" + Sanitize(layout) + "__" + Fmt.Hex32(Wire.TrackId(game, circuit, layout)) + ".json";
        }

        public string PathFor(string game, string circuit, string layout) { return Path.Combine(Folder, FileName(game, circuit, layout)); }

        public void Save(TrackModel m) { Directory.CreateDirectory(Folder); WriteFile(PathFor(m.Game, m.Circuit, m.Layout), m); }

        public static string ToJson(TrackModel m) { return JsonConvert.SerializeObject(m, Formatting.None); }

        public static void WriteFile(string path, TrackModel m)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, ToJson(m), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public bool TryLoad(string game, string circuit, string layout, out TrackModel m)
        {
            string err;
            return TryReadFile(PathFor(game, circuit, layout), out m, out err);
        }

        public static bool TryReadFile(string path, out TrackModel m, out string error)
        {
            m = null; error = null;
            try
            {
                if (!File.Exists(path)) { error = "Fichier introuvable."; return false; }
                var fi = new FileInfo(path);
                if (fi.Length > 8 * 1024 * 1024) { error = "Fichier trop gros."; return false; }
                return TryParse(File.ReadAllText(path, Encoding.UTF8), out m, out error);
            }
            catch (Exception ex) { error = "Fichier illisible : " + ex.Message; return false; }
        }

        public static bool TryParse(string json, out TrackModel m, out string error)
        {
            m = null; error = null;
            try
            {
                var x = JsonConvert.DeserializeObject<TrackModel>(json);
                if (x == null) { error = "Fichier vide."; return false; }
                if (!x.Validate(out error)) return false;
                m = x; return true;
            }
            catch (Exception ex) { error = "Fichier illisible : " + ex.Message; return false; }
        }

        public List<string> ListFiles()
        {
            var l = new List<string>();
            try { if (Directory.Exists(Folder)) l.AddRange(Directory.GetFiles(Folder, "*.json")); } catch { }
            return l;
        }
    }
}
