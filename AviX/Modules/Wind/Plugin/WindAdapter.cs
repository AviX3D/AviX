// =====================================================================================================
//  WindAdapter : SEUL endroit qui lit GameData pour AVIX Wind.
//  CONFIRME (code public) : GameRunning, GamePaused, GameInMenu, GameReplay, GameName, SpeedKmh, IsInPit, IsInPitLane, CarId, CarModel
//     (voir Modules/BrakeCoach/Plugin/SimHubAdapter.cs pour les URL).
//  CONFIRME comme NOM de propriete SimHub : DataCorePlugin.GameData.NewData.AccelerationSway (G lateral ; "motion.acceleration_lateral")
//     https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TelemetryCatalog.g.cs
//     -> lu par REFLEXION (type et unite non confirmes : double, G ou m/s2 selon le jeu -> reglage "unite" ; signe selon le jeu -> case "inverser").
//  CONFIRME (code public, SimHub MQTT Publisher Payload/Car.cs) : NewData.EngineIgnitionOn, NewData.EngineStarted (int, 1 = vrai) -> mode cockpit
//     https://github.com/SHWotever/SimHub-MQTT-Publisher/blob/master/Payload/Car.cs
//  ASPIRATION (slipstream) : aucune propriete SimHub exploitable confirmee -> non lue, l'option est grisee dans l'onglet.
//  NON CONFIRME : NewData.OrientationYawVelocity (vitesse de lacet, deg/s). Lu par reflexion : absent = repartition par G lateral seulement.
// =====================================================================================================
using System;
using System.Reflection;
using GameReaderCommon;
using Avix.Wind.Core;

namespace Avix.Wind
{
    internal static class WindAdapter
    {
        public static WindFrame Read(GameData data, double now)
        {
            var f = new WindFrame { Time = now };
            try
            {
                if (data == null || !data.GameRunning || data.NewData == null) return f;
                var d = data.NewData;
                f.GameRunning = true;
                f.Paused = data.GamePaused;
                f.InMenu = data.GameInMenu;
                f.Replay = data.GameReplay;
                f.InPit = d.IsInPit > 0 || d.IsInPitLane > 0;
                f.SpeedKmh = d.SpeedKmh;
                f.Game = data.GameName ?? "";
                f.Car = !string.IsNullOrWhiteSpace(d.CarId) ? d.CarId : (d.CarModel ?? "");
                double? ign = Num(d, "EngineIgnitionOn"), started = Num(d, "EngineStarted");
                if (ign.HasValue || started.HasValue) f.EngineOn = (ign ?? 0) > 0 || (started ?? 0) > 0;
                else f.EngineOn = (Num(d, "Rpms") ?? 0) > 0;     // jeu sans etat moteur : on deduit du regime
                f.LateralRaw = Num(d, "AccelerationSway");
                f.YawRateDegPerSec = Num(d, "OrientationYawVelocity");
            }
            catch (Exception) { f.GameRunning = false; }
            return f;
        }

        internal static double? Num(object o, string name)
        {
            try
            {
                if (o == null) return null;
                var t = o.GetType();
                object v = null;
                var p = t.GetProperty(name); if (p != null) v = p.GetValue(o, null);
                else { var fi = t.GetField(name); if (fi != null) v = fi.GetValue(o); }
                if (v == null) return null;
                double d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                return double.IsNaN(d) || double.IsInfinity(d) ? (double?)null : d;
            }
            catch (Exception) { return null; }
        }
    }
}
