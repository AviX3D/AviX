// Logique pure : AUCUNE dependance SimHub / WPF. Compilable et testable partout.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Avix.BrakeCoach.Core
{
    public enum Phase { Off = 0, Approach = 1, BrakeNow = 2, FlashEarly = 3, FlashGood = 4, FlashLate = 5 }

    /// <summary>Un point de debut de freinage sur le circuit.</summary>
    public sealed class BrakePoint
    {
        /// <summary>Position sur le tour, 0..1 (TrackPositionPercent).</summary>
        public double Position;
        /// <summary>Distance depuis la ligne (m) = Position x longueur de piste. Informatif.</summary>
        public double DistanceM;
        /// <summary>Vitesse au debut du freinage (km/h).</summary>
        public double SpeedKmh;
    }

    /// <summary>Reference = jeu de points du meilleur tour valide. Format JSON d'echange entre pilotes.</summary>
    public sealed class ReferenceLap
    {
        public int Version = 1;
        public string Game = "";
        public string Track = "";
        public string Car = "";
        public double TrackLengthM;
        public double LapTimeSeconds;
        public string RecordedUtc = "";
        public List<BrakePoint> Points = new List<BrakePoint>();

        public const int MaxPoints = 200;

        /// <summary>Verifie et normalise (tri, bornes). Renvoie false + message si inexploitable.</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (Points == null || Points.Count == 0) { error = "Aucun point de freinage."; return false; }
            if (Points.Count > MaxPoints) { error = "Trop de points (" + Points.Count + ")."; return false; }
            foreach (var p in Points)
            {
                if (p == null || double.IsNaN(p.Position) || double.IsInfinity(p.Position) || p.Position < 0 || p.Position >= 1.0000001)
                { error = "Position hors limites (0..1)."; return false; }
            }
            if (double.IsNaN(LapTimeSeconds) || LapTimeSeconds < 0) { error = "Temps au tour invalide."; return false; }
            if (double.IsNaN(TrackLengthM) || TrackLengthM < 0) { error = "Longueur de piste invalide."; return false; }
            Points.Sort((a, b) => a.Position.CompareTo(b.Position));
            if (Version > 1) { error = "Version de fichier plus recente que ce plugin."; return false; }
            Game = Game ?? ""; Track = Track ?? ""; Car = Car ?? "";
            return true;
        }

        public ReferenceLap Clone()
        {
            var r = new ReferenceLap { Version = Version, Game = Game, Track = Track, Car = Car, TrackLengthM = TrackLengthM, LapTimeSeconds = LapTimeSeconds, RecordedUtc = RecordedUtc };
            foreach (var p in Points) r.Points.Add(new BrakePoint { Position = p.Position, DistanceM = p.DistanceM, SpeedKmh = p.SpeedKmh });
            return r;
        }
    }

    /// <summary>Une image de telemetrie, deja normalisee par la couche plugin (voir SimHubAdapter).</summary>
    public sealed class Frame
    {
        /// <summary>Horloge monotone en secondes (pas l'heure de jeu).</summary>
        public double Time;
        /// <summary>false = jeu arrete / pas de donnees.</summary>
        public bool Valid = true;
        /// <summary>Pause : on ignore l'image sans invalider le tour.</summary>
        public bool Paused;
        /// <summary>Menu / replay : on ignore l'image et le tour en cours est invalide.</summary>
        public bool Suspended;
        /// <summary>0..1</summary>
        public double Position;
        /// <summary>Metres, 0 si inconnue.</summary>
        public double TrackLengthM;
        public double SpeedKmh;
        /// <summary>0..100</summary>
        public double BrakePct;
        public bool LapValid = true;
        public bool InPit;
    }

    public sealed class CoachSettings
    {
        public bool Enabled = true;
        public double BrakeThresholdPct = 10;
        public double WindowSeconds = 1.5;
        public double ToleranceMeters = 5;
        public double BrakeNowSeconds = 0.3;
        public double FlashSeconds = 0.4;
        public double MinGapMeters = 25;
        public double MatchRadiusMeters = 150;
        public double MinSpeedKmh = 10;
        public bool RequireValidLap = true;
        public string ColorApproachStart = "#00FF00";
        public string ColorApproachEnd = "#FF8000";
        public string ColorBrake = "#FF0000";
        public string ColorEarly = "#0000FF";
        public string ColorGood = "#00FF00";
        public string ColorLate = "#FF0000";
        public string ColorOff = "#000000";

        public void Sanitize()
        {
            BrakeThresholdPct = Clamp(BrakeThresholdPct, 1, 90, 10);
            WindowSeconds = Clamp(WindowSeconds, 0.3, 6, 1.5);
            ToleranceMeters = Clamp(ToleranceMeters, 1, 50, 5);
            BrakeNowSeconds = Clamp(BrakeNowSeconds, 0.05, 2, 0.3);
            FlashSeconds = Clamp(FlashSeconds, 0.1, 3, 0.4);
            MinGapMeters = Clamp(MinGapMeters, 5, 200, 25);
            MatchRadiusMeters = Clamp(MatchRadiusMeters, 20, 400, 150);
            MinSpeedKmh = Clamp(MinSpeedKmh, 1, 60, 10);
        }

        static double Clamp(double v, double lo, double hi, double dflt)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return dflt;
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }

    /// <summary>Photographie immutable de ce que le plugin expose a SimHub.</summary>
    public sealed class CoachOutput
    {
        public Phase Phase;
        public bool Active;
        public double TimeToBrake = 99;       // s ; 99 = indisponible
        public double DistanceToBrake = 9999; // m ; 9999 = indisponible
        public double Progress;               // 0..1
        public int NextBrakeIndex;            // 1-based, 0 = aucun
        public bool ReferenceLoaded;
        public int PointCount;
        public double ReferenceLapTime;       // s, 0 si aucune
        public int? LastResult;               // -1 tot / 0 bon / +1 tard / null
        public double? LastErrorMeters;
        public string Status = "";
        public string[] Leds = new string[10];
    }

    public static class Fmt
    {
        public static string Inv(double v, string f = "0.###") { return v.ToString(f, CultureInfo.InvariantCulture); }
    }
}
