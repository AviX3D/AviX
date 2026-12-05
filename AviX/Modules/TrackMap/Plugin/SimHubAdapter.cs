// =====================================================================================================
//  SimHubAdapter : SEUL endroit qui lit les structures de donnees SimHub (GameData / StatusDataBase / Opponent).
//  Si une mise a jour de SimHub change un nom ou un type, c'est ICI (et seulement ici) qu'il faut corriger.
//
//  Les membres dont le TYPE n'est pas sur est lu via object (ToInt / ToBool / ToDouble) : la compilation ne casse donc pas
//  si SimHub utilise int, uint, double ou un type "nullable".
//
//  Statut de chaque membre  (CONFIRME = vu dans le code source public d'un plugin SimHub reel ;
//  A VERIFIER = non confirme par une source : a controler apres compilation / en jeu) :
//
//  --- repris du plugin AvixBrakeCoach (deja confirmes) ---
//  GameData.GameRunning / NewData / OldData ........................ CONFIRME
//     https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
//  GameData.GameName (string) ...................................... CONFIRME
//     https://github.com/viper4gh/SimHub-Plugin-CalcLngWheelSlip/blob/1bd71877641fd6e60ce7448a4fadd1899132fa02/PluginCalcLngWheelSlip.cs
//  GameData.GameInMenu / GamePaused / GameReplay (bool) ............ CONFIRME
//     https://github.com/gaboroneSzabo/DeltaReferencePlugin/blob/fdc7555b6cb864e395b1d2dd7fe1f6917d25b0b4/DeltaReferencePlugin.cs
//  StatusDataBase.TrackPositionPercent (double, 0..1) .............. CONFIRME
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackMaps.cs (status.TrackPositionPercent)
//  StatusDataBase.TrackLength (double, metres) ..................... CONFIRME (unite deduite : metres)
//     https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//  StatusDataBase.SpeedKmh (double) ................................ CONFIRME
//  StatusDataBase.IsLapValid (bool) ................................ CONFIRME
//     https://github.com/jtexp/SimhubPluginMiniSectors/blob/88fe846734653f2888eb9b97152d7982c364fe01/DataPluginMiniSectors.cs
//  StatusDataBase.IsInPit / IsInPitLane (int, > 0 = vrai) .......... CONFIRME
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackMaps.cs (status.IsInPitLane > 0, status.IsInPit > 0)
//  StatusDataBase.TrackId / TrackCode / TrackName (string) ......... CONFIRME
//     https://github.com/echang15/simhub-mqtt/blob/1bc6928c7774e3c508f112a119d29b96070e77ea/LapTimeTrackerPlugin.cs
//
//  --- NOUVEAUX pour AVIX Track Map ---
//  StatusDataBase.CarCoordinates (double[] : [0]=x, [1]=y hauteur, [2]=z) ... CONFIRME (type et indices)
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackMaps.cs
//        (Position(double[] world) => world.Length >= 3 ? track.MapPoint(world[0], world[2]) ; appele avec status.CarCoordinates)
//     Le tableau peut etre null ou de longueur < 3 selon le jeu (=> message "jeu sans coordonnees").
//  StatusDataBase.Opponents (List<Opponent>, peut etre null) ....... CONFIRME
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackCars.cs  ((status.Opponents ?? new List<Opponent>()))
//  Opponent.TrackPositionPercent (double? ; ECHELLE 0..1) ........... CONFIRME (type) ; echelle CONFIRMEE indirectement :
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackCars.cs (Fraction(car.TrackPositionPercent.Value, 2048) = fraction de tour)
//     https://github.com/teknologika/APR-Simhub-DashSupport/blob/HEAD/SimhubPlugin/ExtendedOpponent.cs (TrackPositionPercent * TrackLength = metres)
//     => par prudence, si une valeur > 1.5 est vue (jeu en pourcentage 0..100) on divise tout par 100 : A VERIFIER en jeu.
//  Opponent.IsPlayer / IsConnected / IsCarInPit / IsCarInPitLane (bool) ... CONFIRME
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackCars.cs et TrackMaps.cs
//  Opponent.IsCarInGarage (bool?) ................................... CONFIRME ; une voiture au garage n'est pas affichee (A VERIFIER : choix d'affichage)
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackCars.cs (car.IsCarInGarage != true)
//  Opponent.CarClass (string) / Position (int) / PositionInClass (int) ... CONFIRME
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackCars.cs (Role() : PositionInClass, CarClass)
//     https://github.com/teknologika/APR-Simhub-DashSupport/blob/HEAD/SimhubPlugin/ExtendedOpponent.cs (Position, PositionInClass)
//  Opponent.CarNumber (string) / Id / Name ......................... CONFIRME
//     https://github.com/teknologika/APR-Simhub-DashSupport/blob/HEAD/SimhubPlugin/ExtendedOpponent.cs ; Id : Pitrig TrackCars.cs (car.Id)
//  Opponent.Coordinates (double[]) .................................. CONFIRME mais NON UTILISE (le trace s'apprend avec le pilote seul)
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TrackMaps.cs
//  StatusDataBase.Flag_Yellow / Flag_Blue (int, 1 = drapeau) ........ CONFIRME
//     https://github.com/SHWotever/SimHub-MQTT-Publisher/blob/master/Payload/FlagInformation.cs (public int Flag_Yellow / Flag_Blue)
//     https://github.com/fixfactory/bo2-official-overlays/blob/HEAD/Plugin/benofficial2.Plugin/Modules/Driver.cs (Flag_Yellow == 1)
//     Drapeau jaune PAR SECTEUR : aucune propriete SimHub generique n'a ete trouvee => repli de la spec (secteur du pilote).
//     Certains jeux (LMU/rF2) ne donnent que le jaune local : https://www.simhubdash.com/community-2/simhub-support/yellow-flags-local-sector-only-in-lmu/
//  StatusDataBase.CarClass (string) ................................. CONFIRME
//     https://github.com/SHWotever/SimHub-MQTT-Publisher/blob/master/Payload/Car.cs (CarClass = data.NewData.CarClass)
//  StatusDataBase.PlayerName (string) ............................... CONFIRME (informatif, non utilise pour le calcul)
//     https://github.com/icq4ever/accTimingSimhubPlugin/blob/bcd9f65573e1f0bbf44518b30c725802ea2277f7/AccTimingPlugin.cs
//  StatusDataBase.TrackConfig (string) .............................. NOM CONFIRME (propriete "NewData.TrackConfig"), type string deduit
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TelemetryCatalog.g.cs
//  StatusDataBase.CurrentLap (int) .................................. CONFIRME
//     https://github.com/sjdawson/GentlemanDriverPlugin/blob/HEAD/Sections/Laps.cs (data.NewData.CurrentLap)
//  StatusDataBase.CurrentSectorIndex (1 = premier secteur) / SectorsCount ... CONFIRME
//     https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//        (CurrentSector = data.NewData.CurrentSectorIndex - 1 ; NumberOfSectors = (int)data.NewData.SectorsCount)
//     Jeux dont l'index commence a 0 : detectes (le secteur 3 n'est jamais vu) => repli en 3 tiers egaux.
//  StatusDataBase.PlayerLeaderboardPosition (int) / OpponentsCount (int) ... NOMS CONFIRMES (liste de proprietes), type int deduit
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TelemetryCatalog.g.cs
//     https://github.com/ducng99/SimHub-SF1000-UDP/blob/HEAD/SimHubSF1000UDP/Packets_F123/ParticipantDataPacket.cs (OpponentsCount)
//     A VERIFIER : OpponentsCount inclut-il le pilote ? (le total affiche vient d'abord de la liste Opponents)
//  Dossier de donnees "PluginsData" : AppDomain.CurrentDomain.BaseDirectory + "PluginsData" ... A VERIFIER
//     (SimHub range ses fichiers dans <dossier SimHub>\PluginsData\ ; non documente dans le SDK public).
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using GameReaderCommon;
using Avix.TrackMap.Core;

namespace Avix.TrackMap
{
    internal static class SimHubAdapter
    {
        // ---------------- conversions tolerantes (le type exact peut varier : int / uint / double / nullable)
        static double ToDouble(object o)
        {
            if (o == null) return double.NaN;
            try { return Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { return double.NaN; }
        }
        static int ToInt(object o)
        {
            double d = ToDouble(o);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            if (d > int.MaxValue) return int.MaxValue; if (d < int.MinValue) return int.MinValue;
            return (int)d;
        }
        static bool ToBool(object o)
        {
            if (o == null) return false;
            if (o is bool) return (bool)o;
            return ToInt(o) != 0;
        }
        static double LapMs(object o)
        {   // StatusDataBase.LastLapTime / BestLapTime : TimeSpan (0 = pas encore de tour)
            try { if (o is TimeSpan) return ((TimeSpan)o).TotalMilliseconds; } catch (Exception) { }
            return 0;
        }
        static string Str(object o) { return o == null ? "" : (o.ToString() ?? "").Trim(); }

        static double[] ToArray(object o)
        {
            var a = o as System.Collections.IEnumerable;
            if (a == null || o is string) return null;
            var l = new List<double>(3);
            foreach (var x in a) { l.Add(ToDouble(x)); if (l.Count >= 3) break; }
            return l.ToArray();
        }

        static string FirstNonEmpty(params string[] s)
        {
            foreach (var x in s) if (!string.IsNullOrWhiteSpace(x)) return x.Trim();
            return "";
        }

        /// <summary>Convertit les donnees SimHub en RaceSnapshot. Ne jette jamais d'exception.</summary>
        public static RaceSnapshot Read(GameData data, double nowMs)
        {
            var s = new RaceSnapshot { TimeMs = nowMs, Valid = false };
            try
            {
                if (data == null || !data.GameRunning || data.NewData == null) return s;
                var d = data.NewData;
                s.Game = Str(data.GameName);
                s.Paused = data.GamePaused;
                s.Suspended = data.GameInMenu || data.GameReplay;
                s.TrackDisplay = Str(d.TrackName);
                s.Circuit = FirstNonEmpty(d.TrackId, d.TrackCode, d.TrackName);
                s.Layout = Str(d.TrackConfig);
                s.TrackLengthM = ToDouble(d.TrackLength);
                if (s.Circuit.Length == 0 && s.TrackLengthM > 0 && !double.IsNaN(s.TrackLengthM)) s.Circuit = "len" + (int)Math.Round(s.TrackLengthM);
                s.Valid = true;

                s.Frac = ToDouble(d.TrackPositionPercent);           // 0..1 (confirme)
                s.SpeedKmh = ToDouble(d.SpeedKmh);
                s.LapValid = ToBool(d.IsLapValid);
                s.InPit = ToInt(d.IsInPit) > 0 || ToInt(d.IsInPitLane) > 0;
                s.Lap = ToInt(d.CurrentLap);
                s.PlayerClass = Str(d.CarClass);
                s.PlayerName = Str(d.PlayerName);
                s.YellowFlag = ToInt(d.Flag_Yellow) > 0;
                s.BlueFlag = ToInt(d.Flag_Blue) > 0;
                s.LastLapMs = LapMs(d.LastLapTime);
                s.BestLapMs = LapMs(d.BestLapTime);
                s.Sector = ToInt(d.CurrentSectorIndex);
                s.SectorsCount = ToInt(d.SectorsCount);
                s.OpponentsCount = ToInt(d.OpponentsCount);

                double[] cc = ToArray(d.CarCoordinates);
                if (cc != null && cc.Length >= 3 && !double.IsNaN(cc[0]) && !double.IsNaN(cc[2]) && !(cc[0] == 0 && cc[2] == 0))
                { s.HasCoords = true; s.X = cc[0]; s.Z = cc[2]; }

                ReadOpponents(d, s);
                if (s.Position <= 0) s.Position = ToInt(d.PlayerLeaderboardPosition);
            }
            catch (Exception) { s.Valid = false; }
            return s;
        }

        static void ReadOpponents(StatusDataBase d, RaceSnapshot s)
        {
            var list = d.Opponents;
            if (list == null) return;
            double max = 0;
            foreach (var o in list)
            {
                if (o == null) continue;
                var c = new CarInfo();
                c.Id = Str(o.Id);
                c.Number = Str(o.CarNumber);
                c.Class = Str(o.CarClass);
                c.Frac = ToDouble(o.TrackPositionPercent);
                c.Position = ToInt(o.Position);
                c.PositionInClass = ToInt(o.PositionInClass);
                c.IsPlayer = ToBool(o.IsPlayer);
                c.InPit = ToBool(o.IsCarInPit) || ToBool(o.IsCarInPitLane);
                bool garage = ToBool(o.IsCarInGarage);
                c.Connected = ToBool(o.IsConnected) && !garage;
                if (!double.IsNaN(c.Frac) && c.Frac > max && c.Frac < 1000) max = c.Frac;
                if (c.IsPlayer)
                {
                    if (c.Position > 0) s.Position = c.Position;
                    if (c.PositionInClass > 0) s.PositionInClass = c.PositionInClass;
                    if (s.PlayerClass.Length == 0) s.PlayerClass = c.Class;
                }
                s.Cars.Add(c);
            }
            // A VERIFIER : si le jeu donne un pourcentage 0..100 au lieu de 0..1, on remet a l'echelle.
            if (max > 1.5 && max <= 100.5) foreach (var c in s.Cars) if (!double.IsNaN(c.Frac)) c.Frac /= 100.0;
        }

        /// <summary>A VERIFIER : dossier ou stocker les traces JSON (par defaut PluginsData\AvixTrackMap de SimHub).</summary>
        public static string GetDataFolder()
        {
            try
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "AvixTrackMap");
                Directory.CreateDirectory(p);
                string probe = Path.Combine(p, ".w");
                File.WriteAllText(probe, "x"); File.Delete(probe);
                return p;
            }
            catch (Exception)
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvixTrackMap");
                Directory.CreateDirectory(p);
                return p;
            }
        }
    }
}
