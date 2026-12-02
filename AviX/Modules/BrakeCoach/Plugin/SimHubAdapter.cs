// =====================================================================================================
//  SimHubAdapter : SEUL endroit qui lit les structures de donnees SimHub (GameData / StatusDataBase).
//  Si une mise a jour de SimHub change un nom, c'est ICI (et seulement ici) qu'il faut corriger.
//
//  Statut de chaque membre utilise  (CONFIRME = vu dans le code source public d'un plugin SimHub reel ;
//  A VERIFIER = non confirme par une source, a controler apres compilation / en jeu) :
//
//  GameData.GameRunning, GameData.NewData, GameData.OldData ........ CONFIRME
//     https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
//  GameData.GameName (string) ...................................... CONFIRME
//     https://github.com/viper4gh/SimHub-Plugin-CalcLngWheelSlip/blob/1bd71877641fd6e60ce7448a4fadd1899132fa02/PluginCalcLngWheelSlip.cs
//  GameData.GameInMenu / GamePaused / GameReplay (bool) ............ CONFIRME
//     https://github.com/gaboroneSzabo/DeltaReferencePlugin/blob/fdc7555b6cb864e395b1d2dd7fe1f6917d25b0b4/DeltaReferencePlugin.cs
//     https://github.com/tembob64/Redadeg.lmuDataPlugin/blob/e2b46654345ccb999d2aa593a30a3a9987eb60b7/PluginGetLmuData.cs
//  StatusDataBase.TrackPositionPercent (double, echelle 0..1) ....... CONFIRME
//     https://github.com/Pitrig/pitrig/blob/052e296ce400da9e64810cf8ffab84f73c939592/simhub/plugin/Pitrig.SimHub/TimingComputations.cs
//        (length * (1 - clamp(position, 0, 1)) => 0..1)  et  .../endurance_telemetry/.../TelemetryMapper.cs (TrackPos)
//  StatusDataBase.TrackLength (double) ............................. CONFIRME ; unite = metres DEDUITE (a verifier par jeu)
//     https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//        (TrackPositionMeters + TrackLength) ; meme source que Pitrig ci-dessus
//  StatusDataBase.SpeedKmh (double) ................................ CONFIRME
//     https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
//  StatusDataBase.Brake (double, echelle 0..100) ................... CONFIRME
//     https://github.com/romanoBeer/endurance_telemetry/blob/97a86f4dadac7d8a9aea803e46165a1b22ef1793/plugin/TelemetryMapper.cs
//        (t.Brake = d.Brake / 100.0)
//  StatusDataBase.IsLapValid (bool) ................................ CONFIRME
//     https://github.com/jtexp/SimhubPluginMiniSectors/blob/88fe846734653f2888eb9b97152d7982c364fe01/DataPluginMiniSectors.cs
//     https://github.com/icq4ever/accTimingSimhubPlugin/blob/bcd9f65573e1f0bbf44518b30c725802ea2277f7/AccTimingPlugin.cs
//  StatusDataBase.IsInPit / IsInPitLane (int, > 0 = vrai) .......... CONFIRME
//     https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//  StatusDataBase.TrackId / CarId / TrackCode / TrackName / CarModel (string) ... CONFIRME
//     https://github.com/echang15/simhub-mqtt/blob/1bc6928c7774e3c508f112a119d29b96070e77ea/LapTimeTrackerPlugin.cs
//     https://github.com/jtexp/SimhubPluginMiniSectors/blob/88fe846734653f2888eb9b97152d7982c364fe01/DataPluginMiniSectors.cs
//  StatusDataBase.LapInvalidated ................................... NON UTILISE (vu seulement en commentaire) -> on s'appuie sur IsLapValid.
//  Dossier de donnees "PluginsData" : AppDomain.CurrentDomain.BaseDirectory + "PluginsData" ... A VERIFIER
//     (SimHub range ses fichiers dans <dossier SimHub>\PluginsData\ ; non documente dans le SDK public).
//  Extension IPlugin.ToIcon(System.Drawing.Bitmap) ................. CONFIRME (usage avec une ressource Bitmap)
//     https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
// =====================================================================================================
using System;
using System.IO;
using GameReaderCommon;
using Avix.BrakeCoach.Core;

namespace Avix.BrakeCoach
{
    internal static class SimHubAdapter
    {
        public sealed class Context
        {
            public string Game = "", Track = "", Car = "";
            public string Key { get { return Game + "|" + Track + "|" + Car; } }
        }

        /// <summary>Convertit les donnees SimHub en Frame normalisee. Ne jette jamais d'exception.</summary>
        public static Frame ReadFrame(GameData data, double nowSeconds, out Context ctx)
        {
            ctx = new Context();
            var f = new Frame { Time = nowSeconds, Valid = false };
            try
            {
                if (data == null || !data.GameRunning || data.NewData == null) return f;
                var d = data.NewData;
                ctx.Game = data.GameName ?? "";
                ctx.Track = FirstNonEmpty(d.TrackId, d.TrackCode, d.TrackName);
                ctx.Car = FirstNonEmpty(d.CarId, d.CarModel);

                f.Valid = true;
                f.Paused = data.GamePaused;
                f.Suspended = data.GameInMenu || data.GameReplay;
                f.Position = d.TrackPositionPercent;          // 0..1 (confirme)
                f.TrackLengthM = NormalizeLength(d.TrackLength);
                f.SpeedKmh = d.SpeedKmh;
                f.BrakePct = d.Brake;                          // 0..100 (confirme)
                f.LapValid = d.IsLapValid;
                f.InPit = d.IsInPit > 0 || d.IsInPitLane > 0;
            }
            catch (Exception) { f.Valid = false; }
            return f;
        }

        /// <summary>
        /// A VERIFIER : certains jeux pourraient renvoyer la longueur en km. Aucune piste reelle ne fait moins de 100 m
        /// (le plus petit circuit karting depasse 200 m), donc une valeur 0 < x < 100 est interpretee comme des km.
        /// </summary>
        public static double NormalizeLength(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return 0;
            return v < 100 ? v * 1000.0 : v;
        }

        static string FirstNonEmpty(params string[] s)
        {
            foreach (var x in s) if (!string.IsNullOrWhiteSpace(x)) return x.Trim();
            return "";
        }

        /// <summary>A VERIFIER : dossier ou stocker les references JSON (par defaut PluginsData\AvixBrakeCoach de SimHub).</summary>
        public static string GetDataFolder()
        {
            try
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "AvixBrakeCoach");
                Directory.CreateDirectory(p);
                string probe = Path.Combine(p, ".w");
                File.WriteAllText(probe, "x"); File.Delete(probe);
                return p;
            }
            catch (Exception)
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvixBrakeCoach");
                Directory.CreateDirectory(p);
                return p;
            }
        }
    }
}
