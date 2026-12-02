// =====================================================================================================
//  LightBoxAdapter : SEUL endroit qui lit GameData pour la LightBox.
//  CONFIRME (voir Modules/DashLeds/Plugin/DashAdapter.cs) : NewData.Rpms, MaxRpm, Gear, PitLimiterOn, IsInPitLane,
//     Flag_Yellow / Flag_Blue / Flag_Green / Flag_Checkered / Flag_White / Flag_Black / Flag_Orange (int, 1 = drapeau).
//  NON CONFIRME : NewData.SpotterCarLeft / SpotterCarRight (voiture a gauche / a droite, nombre > 0 = oui).
//     Lu par reflexion ; absent = pas de spotter (la scene ne s'affiche jamais).
// =====================================================================================================
using System;
using GameReaderCommon;
using Avix.LightBox.Core;
using Avix.Wind;

namespace Avix.LightBox
{
    internal static class LightBoxAdapter
    {
        public static LightBoxInput Read(GameData data, double now)
        {
            var f = new LightBoxInput { Time = now };
            try
            {
                if (data == null || !data.GameRunning || data.NewData == null) return f;
                var d = data.NewData;
                f.GameRunning = true;
                f.Paused = data.GamePaused || data.GameInMenu;
                f.Gear = Str(d, "Gear");
                double rpm = WindAdapter.Num(d, "Rpms") ?? 0, max = WindAdapter.Num(d, "MaxRpm") ?? 0;
                f.RpmPct = max > 0 ? Math.Max(0, Math.Min(110, rpm * 100.0 / max)) : 0;
                f.PitLimiter = (WindAdapter.Num(d, "PitLimiterOn") ?? 0) > 0;
                f.InPitLane = (WindAdapter.Num(d, "IsInPitLane") ?? 0) > 0;
                f.Yellow = (WindAdapter.Num(d, "Flag_Yellow") ?? 0) > 0;
                f.Blue = (WindAdapter.Num(d, "Flag_Blue") ?? 0) > 0;
                f.White = (WindAdapter.Num(d, "Flag_White") ?? 0) > 0;
                f.Black = (WindAdapter.Num(d, "Flag_Black") ?? 0) > 0;
                f.Green = (WindAdapter.Num(d, "Flag_Green") ?? 0) > 0;
                f.Checkered = (WindAdapter.Num(d, "Flag_Checkered") ?? 0) > 0;
                f.Orange = (WindAdapter.Num(d, "Flag_Orange") ?? 0) > 0;
                f.SpotterLeft = (WindAdapter.Num(d, "SpotterCarLeft") ?? 0) > 0;
                f.SpotterRight = (WindAdapter.Num(d, "SpotterCarRight") ?? 0) > 0;
            }
            catch (Exception) { f.GameRunning = false; }
            return f;
        }

        static string Str(object o, string name)
        {
            try
            {
                var p = o.GetType().GetProperty(name);
                object v = p != null ? p.GetValue(o, null) : null;
                return v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception) { return ""; }
        }
    }
}
