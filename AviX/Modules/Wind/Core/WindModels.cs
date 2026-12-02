// Logique pure : AUCUNE dependance SimHub / WPF. Compilable et testable partout.
// AVIX Wind v2 : reproduit les reglages de SimHub ShakeIt Wind (vent au repos, vent base sur la vitesse, courbure, aspiration,
// vent force, courbe de correction), 3 canaux Gauche / Centre / Droite.
using System;
using System.Collections.Generic;

namespace Avix.Wind.Core
{
    public enum WindOutputMode { Serial = 0, SimHubStandard = 1 }
    public enum LateralSource { Auto = 0, LateralG = 1, YawRate = 2 }
    public enum LateralUnit { G = 0, MetersPerSecond2 = 1 }

    public sealed class CurvePoint
    {
        public double X, Y;
        public CurvePoint() { }
        public CurvePoint(double x, double y) { X = x; Y = y; }
    }

    public sealed class WindSettings
    {
        public const int CurrentVersion = 2;
        /// <summary>0 / absent = reglages v1 (courbe vitesse + gamma) : les reglages de vent repartent des valeurs par defaut v2.</summary>
        public int Version = 0;

        public bool Enabled = true;
        public WindOutputMode Mode = WindOutputMode.Serial;
        public string Port = "";                       // "" = detection automatique

        // ---- canaux (comme ShakeIt : L / C / R)
        public bool ChanLeft = true, ChanCenter = true, ChanRight = true;
        /// <summary>Pas de 3e ventilo : le canal Centre est aussi envoye sur Gauche et Droite (au plus fort des deux).</summary>
        public bool CenterOnSides = false;
        /// <summary>Montage a 2 ventilos (Gauche D9 / Droite D10) : le canal Centre est toujours a 0 et n'est plus propose dans l'interface.</summary>
        public bool TwoFans = true;
        /// <summary>Lissage leger cote plugin (secondes pour 0 -> 100 %). 0 = aucun (comme ShakeIt).</summary>
        public double SmoothSeconds = 0;

        // ---- vent au repos (hors course : jeu arrete, menu, pause, replay)
        public bool IdleEnabled = true;
        public double IdlePct = 0;
        public bool IdleL = true, IdleC = true, IdleR = true;

        // ---- vent base sur la vitesse (en course)
        public bool SpeedEnabled = true;
        public double MinPct = 0, MaxPct = 68;
        public bool MaxSpeedAuto = true;
        public double MaxSpeedStart = 264;             // km/h : valeur de depart du mode automatique (plancher)
        public double MaxSpeedManual = 264;            // km/h : mode manuel
        public bool CockpitMode = false;               // puissance mini des que moteur / contact allumes (inutile si min = 0)
        public bool SpeedL = true, SpeedC = true, SpeedR = true;
        public bool CutInPits = false;                 // option AVIX : pas de vent base sur la vitesse aux stands

        // ---- courbure gauche / droite
        public bool BendEnabled = true;
        public double BendPct = 100;
        public LateralSource BalanceSource = LateralSource.Auto;
        public LateralUnit LateralUnit = LateralUnit.G;
        public double LateralFullG = 1.5;
        public double YawFullDegPerSec = 40;
        public double LateralDeadzone = 0.08;
        public bool InvertSides = false;

        // ---- aspiration : aucune donnee exploitable dans SimHub n'est confirmee -> reglages conserves, aucun effet
        public bool SuctionEnabled = false;
        public double SuctionPct = 100;

        // ---- vent force : ces canaux ignorent la vitesse
        public bool ForcedEnabled = false;
        public bool ForcedL = false, ForcedC = false, ForcedR = false;
        public double ForcedPct = 50;

        // ---- correction de vitesse du ventilateur
        public bool CorrEnabled = true;
        public bool CorrSpeed = true;
        public bool CorrIdle = true;
        /// <summary>Vide au depart : Newtonsoft AJOUTE aux listes deja remplies (un defaut non vide serait double a chaque lecture) ; rempli par Sanitize.</summary>
        public List<CurvePoint> CorrPoints = new List<CurvePoint>();

        /// <summary>Vitesse max mesuree par jeu|voiture (mode automatique).</summary>
        public Dictionary<string, double> MeasuredMax = new Dictionary<string, double>();

        public static List<CurvePoint> DefaultCorrection()
        {
            return new List<CurvePoint> { new CurvePoint(0, 0), new CurvePoint(20, 35), new CurvePoint(40, 47), new CurvePoint(60, 55), new CurvePoint(80, 72), new CurvePoint(100, 100) };
        }

        static double Clamp(double v, double lo, double hi, double dflt)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return dflt;
            return v < lo ? lo : (v > hi ? hi : v);
        }

        /// <summary>Cockpit reellement actif : indisponible si la puissance mini est 0.</summary>
        public bool CockpitEffective { get { return CockpitMode && MinPct > 0; } }

        public void Sanitize()
        {
            if (Version < CurrentVersion)
            {   // migration v1 -> v2 : on garde Enabled, Mode, Port, parametres de virage ; le reste repart du profil par defaut
                MinPct = 0; MaxPct = 68; Version = CurrentVersion;
            }
            if (!Enum.IsDefined(typeof(WindOutputMode), Mode)) Mode = WindOutputMode.Serial;
            if (!Enum.IsDefined(typeof(LateralSource), BalanceSource)) BalanceSource = LateralSource.Auto;
            if (!Enum.IsDefined(typeof(LateralUnit), LateralUnit)) LateralUnit = LateralUnit.G;
            Port = (Port ?? "").Trim();
            SmoothSeconds = Clamp(SmoothSeconds, 0, 10, 0);
            IdlePct = Clamp(IdlePct, 0, 100, 0);
            MinPct = Clamp(MinPct, 0, 100, 0);
            MaxPct = Clamp(MaxPct, 0, 100, 68);
            if (MaxPct < MinPct) MaxPct = MinPct;
            MaxSpeedStart = Clamp(MaxSpeedStart, 20, 600, 264);
            MaxSpeedManual = Clamp(MaxSpeedManual, 20, 600, 264);
            BendPct = Clamp(BendPct, 0, 100, 100);
            LateralFullG = Clamp(LateralFullG, 0.1, 10, 1.5);
            YawFullDegPerSec = Clamp(YawFullDegPerSec, 1, 360, 40);
            LateralDeadzone = Clamp(LateralDeadzone, 0, 0.9, 0.08);
            SuctionPct = Clamp(SuctionPct, 0, 100, 100);
            ForcedPct = Clamp(ForcedPct, 0, 100, 50);
            CorrPoints = ResponseCurve.Normalize(CorrPoints);
            if (MeasuredMax == null) MeasuredMax = new Dictionary<string, double>();
            foreach (var k in new List<string>(MeasuredMax.Keys))
                if (double.IsNaN(MeasuredMax[k]) || double.IsInfinity(MeasuredMax[k]) || MeasuredMax[k] < 0 || MeasuredMax[k] > 1000) MeasuredMax.Remove(k);
            while (MeasuredMax.Count > 200) { var e = MeasuredMax.GetEnumerator(); e.MoveNext(); MeasuredMax.Remove(e.Current.Key); }
        }
    }

    /// <summary>Donnees d'une trame de jeu, normalisees (rempli par WindAdapter).</summary>
    public struct WindFrame
    {
        public double Time;            // secondes (horloge monotone)
        public bool GameRunning, Paused, InMenu, Replay, InPit, EngineOn;
        public double SpeedKmh;
        public double? LateralRaw;     // AccelerationSway tel que SimHub le donne
        public double? YawRateDegPerSec;
        public string Game, Car;
    }

    public sealed class WindOutput
    {
        public double Left, Center, Right;   // % 0..100 envoyes aux ventilos
        public double Target;                // vent base sur la vitesse avant courbure et correction (%)
        public double Lateral;               // -1..1 (+ = virage a droite, apres inversion eventuelle)
        public bool InRace;
        public string Reason = "";           // "" = vent actif ; sinon : Desactive, Hors course (repos), Stands
        public double MeasuredMax, UsedMax;  // km/h
    }
}
