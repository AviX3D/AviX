using System;
using System.Collections.Generic;

namespace Avix.TrackMap.Core
{
    public enum LearnState { Idle, WaitingForLine, Recording, Done, Failed }

    public sealed class LearnInput
    {
        public bool Valid = true;            // jeu actif
        public bool Paused, Suspended;       // pause : on ignore l'echantillon ; menu/replay : on abandonne le tour
        public double TimeMs, Frac, X, Z, SpeedKmh;
        public bool HasCoords = true, LapValid = true, InPit;
        public int Sector, SectorsCount;     // secteur courant (1 = premier) si le jeu le donne
    }

    public sealed class LearnedLap
    {
        public List<Sample> Samples = new List<Sample>();
        public int S1End = 21845, S2End = 43690;
        public bool SectorsFromGame;
    }

    /// <summary>
    /// Apprentissage du trace sur UN tour propre : demarre au passage de la ligne (hors stands, tour valide), echantillonne
    /// (x, z, frac), abandonne si le tour devient invalide / entree aux stands / saut de position / sens inverse / menu,
    /// et valide le tour au passage de ligne suivant (couverture, fermeture de la boucle, etendue).
    /// </summary>
    public sealed class TrackLearner
    {
        // Seuils (voir les tests)
        public const double MinFracStep = 0.0004;      // un echantillon garde tous les 0.04 % de tour
        public const double MaxFracGap = 0.02;         // trou maximal toleré entre deux echantillons gardes
        public const double MaxForwardJump = 0.05;     // avance maximale entre deux mises a jour
        public const double MaxBackJump = 0.002;       // recul tolere (gigue)
        public const double MaxStepMeters = 150;       // saut de position entre deux mises a jour
        public const int MinSamples = 100;
        public const int NoCoordSamples = 120;

        volatile LearnState _state = LearnState.Idle;
        volatile string _message = "";
        volatile bool _noCoords;
        double _progress;
        public LearnState State { get { return _state; } }
        public string Message { get { return _message; } }
        public bool NoCoordinates { get { return _noCoords; } }
        public double Progress { get { return _progress; } }
        public LearnedLap Result { get; private set; }

        bool _havePrev; Sample _prev; bool _prevInPit;
        List<Sample> _rec = new List<Sample>();
        double _lastKeptF;
        int _curSector, _maxSector; double _b1 = -1, _b2 = -1; bool _sectorOk;
        int _noCoordRun;

        readonly object _l = new object();

        public void Start()
        {
            lock (_l) StartLocked();
        }

        void StartLocked()
        {
            Reset();
            Result = null; _noCoords = false;
            _state = LearnState.WaitingForLine;
            _message = "En attente du passage de la ligne d'arrivee (hors stands, tour valide)...";
        }

        public void Cancel() { lock (_l) { Reset(); _state = LearnState.Idle; _message = ""; } }

        void Reset()
        {
            _havePrev = false; _rec = new List<Sample>(); _progress = 0; _noCoordRun = 0; _curSector = 0; _maxSector = 0;
            _b1 = _b2 = -1; _sectorOk = true; _lastKeptF = 0;
        }

        void Abort(string why)
        {
            _rec = new List<Sample>(); _progress = 0;
            _state = LearnState.WaitingForLine;
            _message = why + " Prochain depart : au passage de la ligne.";
        }

        static bool Bad(double v) { return double.IsNaN(v) || double.IsInfinity(v); }

        /// <summary>Renvoie true quand un tour complet vient d'etre valide (Result renseigne, State = Done).</summary>
        public bool Feed(LearnInput i)
        {
            lock (_l) return FeedLocked(i);
        }

        bool FeedLocked(LearnInput i)
        {
            if (_state == LearnState.Idle || _state == LearnState.Done || (_state == LearnState.Failed && _noCoords)) return false;
            if (_state == LearnState.Failed) _state = LearnState.WaitingForLine;

            if (!i.Valid || i.Suspended)
            {
                if (_state == LearnState.Recording) Abort("Jeu en menu / replay : tour abandonne.");
                _havePrev = false;
                return false;
            }
            if (i.Paused) return false;

            if (!i.HasCoords || Bad(i.X) || Bad(i.Z))
            {
                if (_state == LearnState.Recording) Abort("Coordonnees indisponibles : tour abandonne.");
                _havePrev = false;
                if (i.SpeedKmh > 15 && ++_noCoordRun >= NoCoordSamples)
                {
                    _noCoords = true; _state = LearnState.Failed;
                    _message = "Ce jeu ne fournit pas les coordonnees monde de la voiture (CarCoordinates) : impossible d'apprendre le trace. Importez un trace (fichier JSON) si vous en avez un.";
                }
                return false;
            }
            _noCoordRun = 0;
            if (Bad(i.Frac) || i.Frac < 0 || i.Frac > 1.0001) { _havePrev = false; return false; }
            double f = Math.Min(1.0, i.Frac);
            var cur = new Sample(i.X, i.Z, f);
            if (!_havePrev) { _prev = cur; _prevInPit = i.InPit; _havePrev = true; return false; }

            double d = f - _prev.F;
            bool fwd = _prev.F > 0.8 && f < 0.2 && d < -0.5;
            bool back = _prev.F < 0.2 && f > 0.8 && d > 0.5;
            bool done = false;

            if (_state == LearnState.Recording)
            {
                if (i.InPit) Abort("Entree aux stands : tour abandonne.");
                else if (!i.LapValid) Abort("Tour invalide : tour abandonne.");
                else if (back) Abort("Sens de roulage inverse : tour abandonne.");
                else if (fwd)
                {
                    string why;
                    if (FinishLap(cur, out why)) { _state = LearnState.Done; _message = "Trace appris (" + Result.Samples.Count + " echantillons)."; _progress = 1; done = true; }
                    else
                    {
                        Abort("Tour rejete (" + why + ").");
                        if (!i.InPit && i.LapValid) StartRecording(cur, i);   // ce passage de ligne ouvre deja le tour suivant
                    }
                }
                else
                {
                    double dx = cur.X - _prev.X, dz = cur.Z - _prev.Z;
                    if (d < -MaxBackJump || d > MaxForwardJump) Abort("Saut de position detecte (retour au stand / teleportation) : tour abandonne.");
                    else if (Math.Sqrt(dx * dx + dz * dz) > MaxStepMeters) Abort("Saut de coordonnees detecte : tour abandonne.");
                    else
                    {
                        if (f - _lastKeptF >= MinFracStep) { _rec.Add(cur); _lastKeptF = f; }
                        TrackSector(i, f);
                        _progress = f;
                        _message = "Apprentissage du trace : " + (int)(f * 100) + " %";
                    }
                }
            }
            else if (_state == LearnState.WaitingForLine)
            {
                if (fwd && !i.InPit && i.LapValid && !_prevInPit) StartRecording(cur, i);
                else if (fwd) _message = "Passage de ligne ignore (" + (i.InPit || _prevInPit ? "aux stands" : "tour invalide") + ") : on attend le prochain.";
            }
            _prev = cur; _prevInPit = i.InPit;
            return done;
        }

        static Sample AtLine(Sample prev, Sample cur)
        {
            // position interpolee au moment ou frac vaut exactement 1.0 (= 0.0 du tour suivant)
            double span = (1.0 - prev.F) + cur.F;
            double t = span > 1e-9 ? (1.0 - prev.F) / span : 0;
            return new Sample(prev.X + (cur.X - prev.X) * t, prev.Z + (cur.Z - prev.Z) * t, 0);
        }

        void StartRecording(Sample cur, LearnInput i)
        {
            var s0 = AtLine(_prev, cur);
            _rec = new List<Sample> { s0 };
            _lastKeptF = 0; _progress = 0;
            _curSector = (i.SectorsCount == 3 && i.Sector >= 1 && i.Sector <= 3) ? i.Sector : 0;
            _maxSector = _curSector; _b1 = _b2 = -1; _sectorOk = i.SectorsCount == 3;
            if (cur.F >= MinFracStep) { _rec.Add(cur); _lastKeptF = cur.F; }
            _state = LearnState.Recording;
            _message = "Apprentissage du trace : 0 %";
        }

        void TrackSector(LearnInput i, double f)
        {
            if (!_sectorOk || i.SectorsCount != 3 || i.Sector < 1 || i.Sector > 3) return;
            if (_curSector == 0) { _curSector = i.Sector; _maxSector = Math.Max(_maxSector, i.Sector); return; }
            if (i.Sector == _curSector) return;
            if (i.Sector == _curSector + 1)
            {
                if (_curSector == 1) _b1 = f; else if (_curSector == 2) _b2 = f;
            }
            else if (!(i.Sector == 1 && _curSector == 3)) _sectorOk = false;   // 3 -> 1 juste apres la ligne est normal
            _curSector = i.Sector; _maxSector = Math.Max(_maxSector, i.Sector);
        }

        bool FinishLap(Sample cur, out string why)
        {
            why = null;
            var rec = new List<Sample>(_rec);
            var end = AtLine(_prev, cur); end.F = 1.0;
            rec.Add(end);
            if (rec.Count < MinSamples) { why = "pas assez d'echantillons : " + rec.Count; return false; }
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue, len = 0, maxGap = 0;
            for (int k = 0; k < rec.Count; k++)
            {
                var s = rec[k];
                minX = Math.Min(minX, s.X); maxX = Math.Max(maxX, s.X); minZ = Math.Min(minZ, s.Z); maxZ = Math.Max(maxZ, s.Z);
                if (k > 0)
                {
                    double dx = s.X - rec[k - 1].X, dz = s.Z - rec[k - 1].Z; len += Math.Sqrt(dx * dx + dz * dz);
                    maxGap = Math.Max(maxGap, s.F - rec[k - 1].F);
                }
            }
            if (maxGap > MaxFracGap) { why = "trous dans l'echantillonnage : " + Fmt.Inv(maxGap * 100) + " % du tour"; return false; }
            double diag = Math.Sqrt((maxX - minX) * (maxX - minX) + (maxZ - minZ) * (maxZ - minZ));
            if (diag < 40 || len < 100) { why = "coordonnees quasi constantes : le jeu ne donne probablement pas de coordonnees"; return false; }
            double cx = rec[rec.Count - 1].X - rec[0].X, cz = rec[rec.Count - 1].Z - rec[0].Z;
            double closure = Math.Sqrt(cx * cx + cz * cz);
            if (closure > Math.Max(15.0, 0.01 * len)) { why = "boucle non fermee (ecart " + (int)closure + " m) : circuit point a point ?"; return false; }

            var r = new LearnedLap { Samples = rec };
            if (_sectorOk && _maxSector == 3 && _b1 > 0.05 && _b2 > _b1 + 0.05 && _b2 < 0.95)
            {
                r.S1End = (int)Math.Round(_b1 * 65535); r.S2End = (int)Math.Round(_b2 * 65535); r.SectorsFromGame = true;
            }
            Result = r;
            return true;
        }
    }
}
