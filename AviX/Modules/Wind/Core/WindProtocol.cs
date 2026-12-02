using System;
using System.Globalization;

namespace Avix.Wind.Core
{
    /// <summary>
    /// Protocole serie AVIX Wind v2 (115200 bauds, lignes texte terminees par \n) :
    ///   PC -> carte : "?"                                  -> "AVIXWIND,2"
    ///                 "W,&lt;gauche 0-255&gt;,&lt;centre 0-255&gt;,&lt;droite 0-255&gt;[*HH]"   consigne, appliquee TELLE QUELLE (pas de rampe, pas de plancher)
    ///                                                       *HH = XOR hexa des caracteres avant '*' (facultatif)
    ///                 "S"                                  -> "S,&lt;g&gt;,&lt;c&gt;,&lt;d&gt;,&lt;ageMs&gt;"   (diagnostic)
    ///   La carte met les 3 sorties a 0 si aucune consigne valide depuis 2 s.
    /// </summary>
    public static class WindProtocol
    {
        public const string HelloPrefix = "AVIXWIND";
        public const int ProtocolVersion = 2;
        public const int Baud = 115200;
        public const int FirmwareTimeoutMs = 2000;
        /// <summary>Renvoi au moins toutes les 30 ms (&gt;= 30 Hz) et a chaque changement.</summary>
        public const int KeepAliveMs = 30;

        public static byte PercentToByte(double pct)
        {
            if (double.IsNaN(pct) || double.IsInfinity(pct) || pct <= 0) return 0;
            if (pct >= 100) return 255;
            return (byte)Math.Round(pct * 255.0 / 100.0, MidpointRounding.AwayFromZero);
        }

        public static string Checksum(string payload)
        {
            int x = 0;
            foreach (char c in payload) x ^= (byte)c;
            return x.ToString("X2", CultureInfo.InvariantCulture);
        }

        public static string EncodeSetpoint(double leftPct, double centerPct, double rightPct)
        {
            string p = "W," + PercentToByte(leftPct).ToString(CultureInfo.InvariantCulture) + "," + PercentToByte(centerPct).ToString(CultureInfo.InvariantCulture) + "," + PercentToByte(rightPct).ToString(CultureInfo.InvariantCulture);
            return p + "*" + Checksum(p) + "\n";
        }

        public static bool TryParseHello(string line, out string version)
        {
            version = "";
            if (line == null) return false;
            line = line.Trim();
            if (!line.StartsWith(HelloPrefix, StringComparison.Ordinal)) return false;
            if (line.Length > HelloPrefix.Length && line[HelloPrefix.Length] != ',') return false;
            version = line.Length > HelloPrefix.Length + 1 ? line.Substring(HelloPrefix.Length + 1) : "";
            return true;
        }

        public static bool IsCompatible(string version)
        {
            int v; return int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v >= ProtocolVersion;
        }

        /// <summary>Memes regles que le firmware (pour les tests) : checksum verifie s'il est present.</summary>
        public static bool TryParseSetpoint(string line, out int left, out int center, out int right)
        {
            left = center = right = 0;
            if (line == null) return false;
            line = line.Trim();
            int star = line.IndexOf('*');
            if (star >= 0)
            {
                string cs = line.Substring(star + 1);
                line = line.Substring(0, star);
                if (!string.Equals(cs, Checksum(line), StringComparison.OrdinalIgnoreCase)) return false;
            }
            var p = line.Split(',');
            if (p.Length != 4 || p[0] != "W") return false;
            if (!int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out left)) return false;
            if (!int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out center)) return false;
            if (!int.TryParse(p[3], NumberStyles.None, CultureInfo.InvariantCulture, out right)) return false;
            return left <= 255 && center <= 255 && right <= 255;
        }
    }

    /// <summary>Decide quand renvoyer la consigne : a chaque changement et au moins toutes les KeepAliveMs.</summary>
    public sealed class WindSender
    {
        string _last; long _lastMs = long.MinValue / 2;
        public bool ShouldSend(long nowMs, string line)
        {
            if (line != _last || nowMs - _lastMs >= WindProtocol.KeepAliveMs || nowMs < _lastMs) { _last = line; _lastMs = nowMs; return true; }
            return false;
        }
        public void Reset() { _last = null; _lastMs = long.MinValue / 2; }
    }
}
