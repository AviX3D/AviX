using System;
using System.Collections.Generic;

namespace Avix.BrakeCoach.Core
{
    /// <summary>
    /// Coeur du Brake Coach (pur, sans SimHub) : enregistre les points de freinage du tour,
    /// garde le meilleur tour valide comme reference, et calcule en roulage ce qu'il faut afficher.
    /// Toutes les methodes publiques sont thread-safe (verrou unique).
    /// </summary>
    public sealed class CoachEngine
    {
        readonly object _sync = new object();
        public CoachSettings Settings { get; private set; }

        /// <summary>Declenche quand la reference change (nouveau meilleur tour, import). null = supprimee.</summary>
        public event Action<ReferenceLap> ReferenceChanged;

        string _game = "", _track = "", _car = "";
        ReferenceLap _ref;
        double[] _consumedAt = new double[0];

        bool _hasPrev; double _prevTime, _prevPos, _travel;
        bool _lapActive, _lapClean, _lapValid; double _lapTimer, _lapDistM;
        readonly List<BrakePoint> _lapPoints = new List<BrakePoint>();
        bool _hasLastStart; double _lastStartTravel;
        double _estLengthM;
        readonly BrakeDetector _det = new BrakeDetector();

        double _flashFrom = -1, _flashUntil = -1, _holdRedUntil = -1; Phase _flashPhase;
        int _crossIdx = -1; double _crossTime;
        int? _lastResult; double? _lastError;
        CoachOutput _out;

        public CoachEngine(CoachSettings settings)
        {
            Settings = settings ?? new CoachSettings();
            _out = BuildOutput(Phase.Off, 0, null, null, 0, "En attente du jeu");
        }

        public CoachOutput Output { get { return _out; } }
        public ReferenceLap Reference { get { lock (_sync) { return _ref == null ? null : _ref.Clone(); } } }
        public string Game { get { return _game; } }
        public string Track { get { return _track; } }
        public string Car { get { return _car; } }

        // ------------------------------------------------------------------ contexte / reference

        /// <summary>Nouveau jeu / circuit / voiture : on repart de zero et on charge la reference associee (peut etre null).</summary>
        public void SetContext(string game, string track, string car, ReferenceLap loaded)
        {
            lock (_sync)
            {
                _game = game ?? ""; _track = track ?? ""; _car = car ?? "";
                _ref = loaded; ResetConsumed();
                ResetRuntime();
                _estLengthM = 0; _lastResult = null; _lastError = null;
                _out = BuildOutput(Phase.Off, 0, null, null, 0, StatusText(false, 0));
            }
        }

        /// <summary>Remplace la reference (import). Ne declenche PAS ReferenceChanged (l'appelant sauvegarde).</summary>
        public void SetReference(ReferenceLap r)
        {
            lock (_sync) { _ref = r; ResetConsumed(); _lastResult = null; _lastError = null; _flashUntil = -1; _holdRedUntil = -1; }
        }

        /// <summary>Efface la reference : le prochain tour valide en creera une nouvelle.</summary>
        public void ResetReference()
        {
            Action<ReferenceLap> h;
            lock (_sync)
            {
                _ref = null; ResetConsumed(); _lastResult = null; _lastError = null; _flashUntil = -1; _holdRedUntil = -1;
                _lapPoints.Clear(); _lapClean = false; // le tour en cours est incomplet
                h = ReferenceChanged;
            }
            if (h != null) h(null);
        }

        void ResetConsumed()
        {
            int n = _ref == null ? 0 : _ref.Points.Count;
            _consumedAt = new double[n];
            for (int i = 0; i < n; i++) _consumedAt[i] = double.NaN;
            _crossIdx = -1;
        }

        void ResetRuntime()
        {
            _hasPrev = false; _travel = 0; _lapActive = false; _lapClean = false; _lapValid = true;
            _lapTimer = 0; _lapDistM = 0; _lapPoints.Clear(); _hasLastStart = false;
            _flashUntil = -1; _holdRedUntil = -1; _crossIdx = -1;
        }

        // ------------------------------------------------------------------ boucle principale

        public CoachOutput Update(Frame f)
        {
            Action<ReferenceLap> notify = null; ReferenceLap changed = null;
            CoachOutput o;
            lock (_sync)
            {
                o = UpdateLocked(f, out changed);
                notify = ReferenceChanged;
            }
            if (changed != null && notify != null) notify(changed);
            return o;
        }

        CoachOutput UpdateLocked(Frame f, out ReferenceLap changed)
        {
            changed = null;
            Settings.Sanitize();

            if (f == null || !f.Valid || double.IsNaN(f.Position) || double.IsNaN(f.Time) || double.IsInfinity(f.Position))
            {   // jeu arrete / pas de donnees
                _hasPrev = false; _lapClean = false; _hasLastStart = false;
                return _out = BuildOutput(Phase.Off, 0, null, null, 0, "Jeu non demarre");
            }
            if (f.Paused)
            {   // pause : on garde tout tel quel, on decale juste l'horloge
                _prevTime = f.Time;
                return _out = BuildOutput(Phase.Off, 0, null, null, 0, StatusText(false, ResolveLength(f)));
            }
            if (f.Suspended)
            {   // menu / replay : le tour en cours n'est plus fiable
                _hasPrev = false; _lapClean = false; _hasLastStart = false; _flashUntil = -1; _holdRedUntil = -1;
                return _out = BuildOutput(Phase.Off, 0, null, null, 0, "Replay / menu");
            }

            double pos = TrackMath.Clamp01(f.Position);
            double speedMs = Math.Max(0, double.IsNaN(f.SpeedKmh) ? 0 : f.SpeedKmh) / 3.6;
            bool hadPrev = _hasPrev;
            double dt = hadPrev ? f.Time - _prevTime : 0;
            if (hadPrev && (dt < 0 || dt > 1.0)) { _lapClean = false; dt = 0; }

            bool wrapped = false;
            if (hadPrev)
            {
                double dp = pos - _prevPos;
                if (_prevPos > 0.8 && pos < 0.2 && dp < -0.5) wrapped = true;       // passage de la ligne
                else if (dp < -0.02 || dp > 0.1) _lapClean = false;                 // saut / marche arriere / teleportation
                else if (dp > 0) _travel += dp;
            }

            if (wrapped)
            {
                double toLine = 1.0 - _prevPos, past = pos;
                double frac = (toLine + past) > 1e-9 ? toLine / (toLine + past) : 1.0;
                double dtOld = dt * frac, dtNew = dt - dtOld;
                _travel += toLine + past;
                if (_lapActive) { _lapTimer += dtOld; _lapDistM += speedMs * dtOld; }
                changed = CompleteLap(f);
                // nouveau tour
                _lapActive = true; _lapClean = !f.InPit; _lapValid = true;
                _lapTimer = dtNew; _lapDistM = speedMs * dtNew; _lapPoints.Clear();
            }
            else if (_lapActive)
            {
                _lapTimer += dt; _lapDistM += speedMs * dt;
                if (!f.LapValid) _lapValid = false;
            }
            if (_lapActive && f.InPit) _lapClean = false;

            double L = ResolveLength(f);
            bool ready = Settings.Enabled && _ref != null && _ref.Points.Count > 0 && L > 0 && !f.InPit;

            // detection du debut de freinage
            _det.ThresholdPct = Settings.BrakeThresholdPct;
            bool start = false;
            if (!hadPrev) _det.Prime(f.BrakePct); else start = _det.Update(f.BrakePct);
            if (start) OnBrakeStart(pos, f, L, ready);

            // liberer les points consommes depuis plus d'un demi-tour
            for (int i = 0; i < _consumedAt.Length; i++)
                if (!double.IsNaN(_consumedAt[i]) && _travel - _consumedAt[i] >= 0.5) _consumedAt[i] = double.NaN;

            _hasPrev = true; _prevTime = f.Time; _prevPos = pos;

            // ------------------------------------------------ ce qu'on affiche
            if (!ready) return _out = BuildOutput(Phase.Off, 0, null, null, 0, StatusText(f.InPit, L));

            if (f.Time < _holdRedUntil) return _out = BuildOutput(Phase.BrakeNow, 1, 0, 0, NextIndexFor(pos, L, speedMs), "Freine !");
            if (f.Time >= _flashFrom && f.Time < _flashUntil) return _out = BuildOutput(_flashPhase, 1, null, null, 0, "Retour de freinage");

            double marginM = Math.Max(Math.Max(Settings.ToleranceMeters, 5), speedMs * (Settings.BrakeNowSeconds + 0.1));
            double ahead;
            int idx = TrackMath.FindNext(_ref.Points, pos, Math.Min(0.4, marginM / L), _consumedAt, out ahead);
            if (idx < 0) return _out = BuildOutput(Phase.Off, 0, null, null, 0, "Pret");
            double dist = ahead * L;
            double? ttb = TrackMath.TimeToPoint(dist, f.SpeedKmh, Settings.MinSpeedKmh);

            if (dist > 0)
            {
                if (ttb.HasValue && ttb.Value <= Settings.WindowSeconds && !_det.Active)
                {
                    double prog = 1.0 - ttb.Value / Settings.WindowSeconds;
                    prog = Math.Max(0, Math.Min(1, prog));
                    return _out = BuildOutput(Phase.Approach, prog, ttb.Value, dist, idx + 1, "Approche du freinage");
                }
                return _out = BuildOutput(Phase.Off, 0, ttb, dist, idx + 1, "Pret");
            }

            // zone "freine maintenant"
            if (_crossIdx != idx) { _crossIdx = idx; _crossTime = f.Time; }
            if (f.Time - _crossTime <= Settings.BrakeNowSeconds && !_det.Active)
                return _out = BuildOutput(Phase.BrakeNow, 1, 0, 0, idx + 1, "Freine !");
            _consumedAt[idx] = _travel; // depasse sans freiner
            _crossIdx = -1;
            return _out = BuildOutput(Phase.Off, 0, null, null, 0, "Pret");
        }

        int NextIndexFor(double pos, double L, double speedMs)
        {
            return _crossIdx >= 0 ? _crossIdx + 1 : 0;
        }

        void OnBrakeStart(double pos, Frame f, double L, bool ready)
        {
            if (f.InPit) return;
            double minGapTravel = (L > 0 ? Settings.MinGapMeters / L : 0.005);
            if (_hasLastStart && (_travel - _lastStartTravel) < minGapTravel) return; // rebond / double appui
            _hasLastStart = true; _lastStartTravel = _travel;

            if (_lapActive)
                _lapPoints.Add(new BrakePoint { Position = pos, DistanceM = L > 0 ? pos * L : 0, SpeedKmh = f.SpeedKmh });

            if (!ready) return;
            int best = -1; double bestAbs = double.MaxValue, bestErr = 0;
            for (int i = 0; i < _ref.Points.Count; i++)
            {
                double err = TrackMath.WrapDelta(pos, _ref.Points[i].Position) * L;
                if (Math.Abs(err) < bestAbs) { bestAbs = Math.Abs(err); bestErr = err; best = i; }
            }
            if (best < 0 || bestAbs > Settings.MatchRadiusMeters) return; // freinage hors reference : on ignore
            int res = TrackMath.Classify(bestErr, Settings.ToleranceMeters);
            _lastResult = res; _lastError = bestErr;
            _flashPhase = res < 0 ? Phase.FlashEarly : (res > 0 ? Phase.FlashLate : Phase.FlashGood);
            _flashFrom = f.Time;
            if (_crossIdx == best && f.Time - _crossTime < Settings.BrakeNowSeconds)
            {   // on laisse finir le rouge du point de freinage, puis le flash
                _holdRedUntil = _crossTime + Settings.BrakeNowSeconds;
                _flashFrom = _holdRedUntil;
            }
            _flashUntil = _flashFrom + Settings.FlashSeconds;
            _consumedAt[best] = _travel;
            if (_crossIdx == best) _crossIdx = -1;
        }

        ReferenceLap CompleteLap(Frame f)
        {
            if (!_lapActive) return null;
            // longueur de piste estimee (circuit sans TrackLength) : integrale de la vitesse sur un tour propre
            if (f.TrackLengthM <= 0 && _lapClean && _lapDistM > 200) _estLengthM = _lapDistM;

            bool ok = _lapClean && (!Settings.RequireValidLap || _lapValid) && _lapTimer >= 10 && _lapPoints.Count > 0;
            if (!ok) return null;
            double L = ResolveLength(f);
            var cand = new ReferenceLap
            {
                Game = _game, Track = _track, Car = _car, TrackLengthM = L,
                LapTimeSeconds = Math.Round(_lapTimer, 3),
                RecordedUtc = DateTime.UtcNow.ToString("o")
            };
            foreach (var p in _lapPoints)
                cand.Points.Add(new BrakePoint { Position = p.Position, SpeedKmh = Math.Round(p.SpeedKmh, 1), DistanceM = L > 0 ? Math.Round(p.Position * L, 1) : 0 });
            string err;
            if (!cand.Validate(out err)) return null;
            if (_ref == null || cand.LapTimeSeconds < _ref.LapTimeSeconds - 0.001)
            {
                _ref = cand; ResetConsumed();
                return cand.Clone();
            }
            return null;
        }

        double ResolveLength(Frame f)
        {
            if (f != null && f.TrackLengthM > 0) return f.TrackLengthM;
            if (_ref != null && _ref.TrackLengthM > 0) return _ref.TrackLengthM;
            return _estLengthM;
        }

        // ------------------------------------------------------------------ sortie

        string StatusText(bool inPit, double L)
        {
            if (!Settings.Enabled) return "Desactive";
            if (_ref == null) return "Pas de reference : fais un tour propre";
            if (L <= 0) return "Longueur de piste inconnue : un tour propre est necessaire";
            if (inPit) return "Aux stands";
            return "Pret";
        }

        CoachOutput BuildOutput(Phase phase, double progress, double? ttb, double? dist, int nextIndex, string status)
        {
            var o = new CoachOutput();
            o.Phase = phase;
            o.Active = phase != Phase.Off;
            o.Progress = Math.Max(0, Math.Min(1, progress));
            o.TimeToBrake = ttb.HasValue ? Math.Round(Math.Max(0, ttb.Value), 3) : 99;
            o.DistanceToBrake = dist.HasValue ? Math.Round(Math.Max(0, dist.Value), 1) : 9999;
            o.NextBrakeIndex = nextIndex;
            o.ReferenceLoaded = _ref != null;
            o.PointCount = _ref == null ? 0 : _ref.Points.Count;
            o.ReferenceLapTime = _ref == null ? 0 : _ref.LapTimeSeconds;
            o.LastResult = _lastResult; o.LastErrorMeters = _lastError.HasValue ? (double?)Math.Round(_lastError.Value, 1) : null;
            o.Status = status;
            o.Leds = LedMapper.Compute(phase, o.Progress, Settings);
            return o;
        }
    }
}
