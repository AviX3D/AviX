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
                f.AbsActive = (WindAdapter.Num(d, "ABSActive") ?? 0) > 0;      // memes noms que la Button Box (confirmes)
                f.TcActive = (WindAdapter.Num(d, "TCActive") ?? 0) > 0;
                f.YellowInMySector = RfSectorYellow(d);
            }
            catch (Exception) { f.GameRunning = false; }
            return f;
        }

        // ---------------------------------------------------------------- jaune par secteur (LMU / rFactor 2, NON CONFIRME)
        // Donnees brutes rF2 : Scoring.mScoringInfo.mSectorFlag[3] (1 = jaune local dans le secteur) et, pour la voiture du joueur
        // (mVehicles[i].mIsPlayer), mSector (0 = secteur 3, 1 = secteur 1, 2 = secteur 2). Les deux tableaux utilisent la meme
        // numerotation, donc on compare mSectorFlag[mSector]. Introuvable (autre jeu) => null : on garde Flag_Yellow de SimHub.
        static bool? RfSectorYellow(object d)
        {
            try
            {
                var m = d.GetType().GetMethod("GetRawDataObject", Type.EmptyTypes);
                object raw = m != null ? m.Invoke(d, null) : null;
                if (raw == null) return null;
                object scoring = Get(raw, "Scoring") ?? Get(raw, "mScoring") ?? Get(raw, "scoring");
                if (scoring == null) return null;
                object info = Get(scoring, "mScoringInfo");
                var flags = Get(info, "mSectorFlag") as Array;
                var vehicles = Get(scoring, "mVehicles") as Array;
                if (flags == null || vehicles == null || flags.Length < 3) return null;
                foreach (var v in vehicles)
                {
                    if (v == null) continue;
                    object isPlayer = Get(v, "mIsPlayer");
                    if (isPlayer == null || Convert.ToInt32(isPlayer) == 0) continue;
                    int sector = Convert.ToInt32(Get(v, "mSector"));
                    if (sector < 0 || sector > 2) return null;
                    return Convert.ToInt32(flags.GetValue(sector)) == 1;
                }
            }
            catch (Exception) { }
            return null;
        }

        static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType();
            var p = t.GetProperty(name);
            if (p != null) return p.GetValue(o, null);
            var f = t.GetField(name);
            return f != null ? f.GetValue(o) : null;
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
