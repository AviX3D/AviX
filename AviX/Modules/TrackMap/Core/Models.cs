using System;
using System.Collections.Generic;
using System.Globalization;

namespace Avix.TrackMap.Core
{
    public struct Rgb
    {
        public byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public string ToHex() { return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); }
        public static Rgb Parse(string s, Rgb dflt) { Rgb r; return TryParse(s, out r) ? r : dflt; }
        public static bool TryParse(string s, out Rgb c)
        {
            c = new Rgb();
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;
            c = new Rgb((byte)((v >> 16) & 255), (byte)((v >> 8) & 255), (byte)(v & 255));
            return true;
        }
    }

    public static class Fmt
    {
        public static string Inv(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        public static string Inv(double v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }
        public static string Hex32(uint v) { return v.ToString("X8", CultureInfo.InvariantCulture); }
    }

    public enum ConnMode { Auto = 0, ManualIp = 1, SerialPort = 2 }
    public enum PosMode { General = 0, Category = 1, Alternate = 2 }
    public enum YellowMode { Zone = 0, Sector = 1, WholeMap = 2 }
    public enum RivalMode { AheadInClass = 0, BehindInClass = 1, ByNumber = 2, None = 3 }

    public sealed class ClassEntry
    {
        public string Match = "";     // sous-chaine (insensible a la casse) cherchee dans le nom de classe du jeu
        public int Index;             // 0..7 : index de palette
        public string Label = "";     // libelle court (<= 4 car.) affiche dans le badge
        public ClassEntry() { }
        public ClassEntry(string match, int index, string label) { Match = match; Index = index; Label = label; }
    }

    /// <summary>Reglages de l'utilisateur (serialises en JSON par SimHub via SaveCommonSettings).</summary>
    public sealed class PluginSettings
    {
        public int ConnectionMode = (int)ConnMode.Auto;
        public string ManualIp = "";
        public string ComPort = "";
        public int BrightnessPercent = 60;                 // 0..100 -> SETTINGS.brightness 0..255
        public int IdleMode = 0;                           // 0 horloge, 1 logo, 2 eteint
        public bool ShowLap = true;
        public int PosMode = (int)Core.PosMode.General;
        public int RivalMode = (int)Core.RivalMode.AheadInClass;
        public string RivalNumber = "";
        public bool AutoLearn = true;
        public bool YellowAllSectors = false;              // ANCIEN reglage (remplace par YellowMode), lu une fois pour la migration
        public int YellowMode = -1;                        // 0 zone de l'incident, 1 secteur, 2 toute la carte (-1 = pas encore choisi)
        public bool ShowLapTime = true;                    // temps du tour affiche quelques secondes apres la ligne
        public int PosAltSeconds = 5;                      // classement alterne : duree de chaque affichage
        public string[] ClassColors = { "#78C8FF", "#3C6EFF", "#FF8214", "#FFD000", "#30D070", "#A0A0A0", "#C060FF", "#FFFFFF" };
        public string PlayerColor = "#C1C107";
        public string RivalColor = "#FF00C8";
        public string TrackColor = "#464A5A";
        public List<ClassEntry> ClassTable = ClassMapper.DefaultTable();
        /// <summary>Memoire des tracés deja envoyes : "deviceId:trackId" -> pointsCrc.</summary>
        public Dictionary<string, int> UploadedCrc = new Dictionary<string, int>();

        public static readonly string[] DefaultClassColors = { "#78C8FF", "#3C6EFF", "#FF8214", "#FFD000", "#30D070", "#A0A0A0", "#C060FF", "#FFFFFF" };

        public void Sanitize()
        {
            if (ConnectionMode < 0 || ConnectionMode > 2) ConnectionMode = 0;
            if (ManualIp == null) ManualIp = "";
            if (ComPort == null) ComPort = "";
            BrightnessPercent = Math.Max(0, Math.Min(100, BrightnessPercent));
            if (IdleMode < 0 || IdleMode > 2) IdleMode = 0;
            if (PosMode < 0 || PosMode > 2) PosMode = 0;
            if (YellowMode < 0 || YellowMode > 2) YellowMode = YellowAllSectors ? (int)Core.YellowMode.WholeMap : (int)Core.YellowMode.Zone;
            PosAltSeconds = Math.Max(2, Math.Min(30, PosAltSeconds));
            if (RivalMode < 0 || RivalMode > 3) RivalMode = 0;
            if (RivalNumber == null) RivalNumber = "";
            var cc = new string[8];
            for (int i = 0; i < 8; i++)
            {
                string v = (ClassColors != null && i < ClassColors.Length) ? ClassColors[i] : null;
                Rgb c; cc[i] = Rgb.TryParse(v, out c) ? c.ToHex() : DefaultClassColors[i];
            }
            ClassColors = cc;
            PlayerColor = Rgb.Parse(PlayerColor, new Rgb(0xC1, 0xC1, 0x07)).ToHex();
            RivalColor = Rgb.Parse(RivalColor, new Rgb(0xFF, 0x00, 0xC8)).ToHex();
            TrackColor = Rgb.Parse(TrackColor, new Rgb(0x46, 0x4A, 0x5A)).ToHex();
            if (ClassTable == null || ClassTable.Count == 0) ClassTable = ClassMapper.DefaultTable();
            var t = new List<ClassEntry>();
            var seenMatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Newtonsoft ajoute la liste lue a la table par defaut : on retire les doublons
            foreach (var e in ClassTable)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.Match)) continue;
                if (!seenMatch.Add(e.Match.Trim())) continue;
                t.Add(new ClassEntry(e.Match.Trim(), Math.Max(0, Math.Min(7, e.Index)), ClassMapper.CleanLabel(e.Label)));
                if (t.Count >= 40) break;
            }
            ClassTable = t.Count > 0 ? t : ClassMapper.DefaultTable();
            if (UploadedCrc == null) UploadedCrc = new Dictionary<string, int>();
        }

        public DeviceSettings ToDeviceSettings()
        {
            var d = new DeviceSettings();
            d.Brightness = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(BrightnessPercent * 2.55)));
            d.IdleMode = (byte)IdleMode;
            d.ShowLap = ShowLap ? (byte)1 : (byte)0;
            for (int i = 0; i < 8; i++) d.ClassColors[i] = Rgb.Parse(ClassColors[i], new Rgb(160, 160, 160));
            d.Player = Rgb.Parse(PlayerColor, new Rgb(0xC1, 0xC1, 0x07));
            d.Rival = Rgb.Parse(RivalColor, new Rgb(0xFF, 0x00, 0xC8));
            d.Track = Rgb.Parse(TrackColor, new Rgb(0x46, 0x4A, 0x5A));
            return d;
        }
    }

    /// <summary>Une voiture vue par le plugin (valeurs deja normalisees par l'adaptateur SimHub).</summary>
    public sealed class CarInfo
    {
        public string Id = "";
        public string Number = "";
        public string Class = "";
        public double Frac;              // position sur le tour 0..1 (peut etre hors bornes / NaN : FrameBuilder s'en charge)
        public int Position;             // classement general (0 = inconnu)
        public int PositionInClass;      // classement dans la classe (0 = inconnu)
        public bool IsPlayer;
        public bool InPit;
        public bool Connected = true;
    }

    /// <summary>Instantane des donnees de jeu, independant de SimHub (cree par SimHubAdapter, lu par le moteur).</summary>
    public sealed class RaceSnapshot
    {
        public bool Valid;               // jeu en cours + donnees presentes
        public bool Paused;
        public bool Suspended;           // menu ou replay : pas d'envoi, apprentissage interrompu
        public double TimeMs;            // horloge monotone (ms)
        public string Game = "", Circuit = "", Layout = "", TrackDisplay = "";
        public double TrackLengthM;
        public double Frac;              // position du pilote 0..1
        public bool HasCoords;
        public double X, Z;              // coordonnees monde du pilote (plan sol)
        public double SpeedKmh;
        public bool LapValid = true;
        public bool InPit;
        public int Lap;                  // tour en cours (0 = inconnu)
        public int Position;             // classement general du pilote (0 = inconnu)
        public int PositionInClass;
        public string PlayerClass = "";
        public string PlayerName = "";
        public bool YellowFlag, BlueFlag;
        public int YellowSectorMask;     // bit0 S1, bit1 S2, bit2 S3 : si le jeu le donne (0 sinon)
        public double LastLapMs, BestLapMs; // dernier tour / meilleur tour du pilote dans la session (0 = inconnu)
        public int Sector;               // secteur courant, 1 = premier (0 = inconnu)
        public int SectorsCount;
        public int OpponentsCount;
        public List<CarInfo> Cars = new List<CarInfo>();

        public string ContextKey { get { return Game + "|" + Circuit + "|" + Layout; } }
    }
}
