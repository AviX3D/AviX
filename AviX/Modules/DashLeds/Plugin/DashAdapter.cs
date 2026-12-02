// =====================================================================================================
//  DashAdapter : SEUL endroit qui lit GameData / proprietes SimHub pour AVIX LED Dash.
//  Tous les membres ci-dessous sont lus par REFLEXION (aucune erreur de compilation si SimHub change un type ; valeur absente = defaut).
//  CONFIRME (noms, catalogue de proprietes SimHub : https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TelemetryCatalog.g.cs) :
//     NewData.Rpms, NewData.MaxRpm, NewData.Gear (texte), NewData.PitLimiterOn, NewData.FuelPercent, NewData.SessionTimeLeft (duree),
//     Computed.Fuel_RemainingLaps (propriete "DataCorePlugin.Computed.Fuel_RemainingLaps").
//  CONFIRME (code public) : NewData.Flag_Yellow / Flag_Blue / Flag_Green / Flag_Checkered / Flag_White / Flag_Black / Flag_Orange (int), Flag_Name :
//     https://github.com/SHWotever/SimHub-MQTT-Publisher/blob/master/Payload/FlagInformation.cs
//  NON CONFIRME : NewData.Flag_Red (drapeau rouge) et NewData.CarSettings_RPMRedLimit (ligne rouge) -> absents = ignores
//     (le drapeau rouge se reconnait aussi si Flag_Name contient "red").
//  Gear : "R" -> -1, "N" -> 0, "1".."9" -> rapport ; autre = inconnu.
// =====================================================================================================
using System;
using System.Globalization;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.DashLeds.Core;

namespace Avix.DashLeds
{
    internal static class DashAdapter
    {
        public static DashFrame Read(GameData data, PluginManager pm, double now)
        {
            var f = new DashFrame { Time = now, Gear = int.MinValue };
            try
            {
                if (data == null || !data.GameRunning || data.NewData == null) return f;
                var d = data.NewData;
                f.InGame = !data.GameInMenu && !data.GamePaused;
                f.Rpm = Num(d, "Rpms") ?? 0;
                f.MaxRpm = Num(d, "MaxRpm") ?? 0;
                f.RedlineRpm = Num(d, "CarSettings_RPMRedLimit") ?? 0;
                f.Gear = ParseGear(Str(d, "Gear"));
                f.PitLimiter = (Num(d, "PitLimiterOn") ?? 0) > 0;
                f.FlagYellow = (Num(d, "Flag_Yellow") ?? 0) > 0;
                f.FlagBlue = (Num(d, "Flag_Blue") ?? 0) > 0;
                f.FlagGreen = (Num(d, "Flag_Green") ?? 0) > 0;
                f.FlagCheckered = (Num(d, "Flag_Checkered") ?? 0) > 0;
                f.FlagWhite = (Num(d, "Flag_White") ?? 0) > 0;
                string fn = Str(d, "Flag_Name") ?? "";
                f.FlagRed = (Num(d, "Flag_Red") ?? 0) > 0 || fn.IndexOf("red", StringComparison.OrdinalIgnoreCase) >= 0;
                f.FuelPercent = Num(d, "FuelPercent");
                f.SessionTimeLeft = Num(d, "SessionTimeLeft");
                f.FuelLaps = Prop(pm, "DataCorePlugin.Computed.Fuel_RemainingLaps");
            }
            catch (Exception) { f.InGame = false; }
            return f;
        }

        public static int ParseGear(string g)
        {
            if (string.IsNullOrWhiteSpace(g)) return int.MinValue;
            g = g.Trim().ToUpperInvariant();
            if (g == "R") return -1;
            if (g == "N") return 0;
            int v; return int.TryParse(g, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : int.MinValue;
        }

        static double? Prop(PluginManager pm, string name)
        {
            try { return ToDouble(pm == null ? null : pm.GetPropertyValue(name)); } catch (Exception) { return null; }
        }

        static object Member(object o, string name)
        {
            var t = o.GetType();
            var p = t.GetProperty(name); if (p != null) return p.GetValue(o, null);
            var fi = t.GetField(name); return fi != null ? fi.GetValue(o) : null;
        }

        static double? ToDouble(object v)
        {
            try
            {
                if (v == null) return null;
                if (v is TimeSpan) return ((TimeSpan)v).TotalSeconds;
                if (v is bool) return (bool)v ? 1 : 0;
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                return double.IsNaN(d) || double.IsInfinity(d) ? (double?)null : d;
            }
            catch (Exception) { return null; }
        }

        static double? Num(object o, string name) { try { return ToDouble(Member(o, name)); } catch (Exception) { return null; } }
        static string Str(object o, string name) { try { var v = Member(o, name); return v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture); } catch (Exception) { return null; } }
    }
}
