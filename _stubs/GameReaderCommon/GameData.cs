// STUB (verification uniquement) : fusion des stubs AvixBrakeCoach + AvixTrackMap.
// Ne reproduit que les membres dont l'usage est confirme par des sources publiques
// (voir Modules/BrakeCoach/Plugin/SimHubAdapter.cs et Modules/TrackMap/Plugin/SimHubAdapter.cs : URL de chaque membre).
using System;
using System.Collections.Generic;
namespace GameReaderCommon
{
    public class Opponent
    {
        public string Id;
        public string Name;
        public string CarNumber;
        public string CarClass;
        public int Position;
        public int PositionInClass;
        public double? TrackPositionPercent;
        public bool IsPlayer;
        public bool IsConnected;
        public bool IsCarInPit;
        public bool IsCarInPitLane;
        public bool? IsCarInGarage;
        public double[] Coordinates;
    }

    public class StatusDataBase
    {
        public double TrackPositionPercent;   // 0..1
        public double TrackLength;            // metres (a verifier selon le jeu)
        public double SpeedKmh;
        public double Brake;                  // 0..100
        public bool IsLapValid;
        public int IsInPit;
        public int IsInPitLane;
        public string TrackId;
        public string TrackCode;
        public string TrackName;
        public string TrackConfig;
        public string CarId;
        public string CarModel;
        public string CarClass;
        public string PlayerName;
        public double[] CarCoordinates;       // x, y, z (Pitrig lit [0] et [2])
        public List<Opponent> Opponents;
        public int Flag_Yellow;
        public int Flag_Blue;
        public int CurrentLap;
        public int TotalLaps;
        public int CompletedLaps;
        public int OpponentsCount;
        public int PlayerLeaderboardPosition;
        public int PlayerClassOpponentsCount;
        public int CurrentSectorIndex;        // 1 = premier secteur
        public int SectorsCount;
        public TimeSpan LastLapTime;
        public TimeSpan BestLapTime;
        public TimeSpan CurrentLapTime;
        // AVIX LMU Dash Switcher : objet brut du jeu (LMU : PlayerNativeTelemetry / PlayerNativeScoring) et reglages voiture
        public object RawData;   // test
        public object GetRawDataObject() { return RawData; }
        public GameReaderCommon.GameSettings.Car.CarSettings CarSettings;
    }

    public class GameData
    {
        public StatusDataBase NewData;
        public StatusDataBase OldData;
        public bool GameRunning;
        public bool GameInMenu;
        public bool GamePaused;
        public bool GameReplay;
        public string GameName;
    }
}

namespace GameReaderCommon.GameSettings.Car
{
    public class CarSettings { }
}
