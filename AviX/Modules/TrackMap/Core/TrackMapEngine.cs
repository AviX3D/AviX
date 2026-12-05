using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Avix.TrackMap.Core
{
    public sealed class Preview
    {
        public TrackPoint[] Points = new TrackPoint[0];
        public FrameData Frame;
    }

    /// <summary>
    /// Moteur (sans dependance SimHub) : contexte jeu/circuit, apprentissage, stockage, trace courant, construction des FRAME.
    /// Update() est appele par DataUpdate (rapide) ; GetFrame() est appele par le thread d'envoi (IFrameSource).
    /// </summary>
    public sealed class TrackMapEngine : IFrameSource
    {
        public const double FreshMs = 1500;

        readonly object _gate = new object();
        public readonly PluginSettings Settings;
        public readonly TrackStore Store;
        public readonly DeviceLink Link;
        public readonly TrackLearner Learner = new TrackLearner();
        public Action<string> Log = s => { };
        public Func<double> NowMs = () => 0;

        volatile ClassMapper _mapper;
        readonly YellowDetector _yellow = new YellowDetector();   // drapeaux jaunes locaux (voitures arretees en piste)
        volatile RaceSnapshot _snap;
        TrackModel _track;
        string _ctxKey = "\u0001";
        string _ctxGame = "", _ctxCircuit = "", _ctxLayout = "", _ctxName = "";
        int _ctxSeq;
        string _info = "En attente du jeu...";

        public TrackMapEngine(PluginSettings settings, TrackStore store, DeviceLink link)
        {
            Settings = settings; Store = store; Link = link;
            Settings.Sanitize();
            _mapper = new ClassMapper(Settings.ClassTable);
            Link.SetFrameSource(this);
            Link.GetUploadedCrc = k => { lock (Settings) { int v; return Settings.UploadedCrc.TryGetValue(k, out v) ? (int?)v : null; } };
            Link.SetUploadedCrc = (k, v) => { lock (Settings) { Settings.UploadedCrc[k] = v; } try { SettingsDirty?.Invoke(); } catch (Exception) { } };
            ApplySettings();
        }

        /// <summary>Notifie le plugin qu'il faut sauvegarder les reglages (appele depuis n'importe quel thread).</summary>
        public Action SettingsDirty;

        /// <summary>Appeler apres toute modification de PluginSettings (UI) : reapplique classes, SETTINGS et connexion.</summary>
        public void ApplySettings()
        {
            lock (Settings) { Settings.Sanitize(); }
            _mapper = new ClassMapper(Settings.ClassTable);
            Link.SetSettings(Settings.ToDeviceSettings());
            Link.SetConfig(new LinkConfig { Mode = (ConnMode)Settings.ConnectionMode, Ip = Settings.ManualIp, Com = Settings.ComPort });
        }

        // ------------------------------------------------------------------ proprietes pour l'UI

        public TrackModel CurrentTrack { get { lock (_gate) { return _track; } } }
        public string ContextText { get { lock (_gate) { return _ctxKey == "\u0001" ? "(aucun jeu)" : (_ctxGame + " / " + _ctxCircuit + (string.IsNullOrEmpty(_ctxLayout) ? "" : " / " + _ctxLayout)); } } }

        public string StatusText
        {
            get
            {
                var ls = Learner.State;
                if (ls == LearnState.Recording || ls == LearnState.WaitingForLine || (ls == LearnState.Failed)) return Learner.Message;
                lock (_gate) { return _info; }
            }
        }

        public string TrackSummary
        {
            get
            {
                var t = CurrentTrack;
                if (t == null) return "Aucun trace pour ce circuit.";
                string s = t.PointCount + " points ; secteurs " + (t.SectorsFromGame ? "du jeu" : "en 3 tiers egaux")
                    + " ; rotation auto " + (int)t.AutoAngleDeg + " deg + " + (t.QuarterTurns * 90) + " deg ; miroir " + (t.Mirror ? "oui" : "non");
                if (t.Breaks > 0) s += " ; " + t.Breaks + " rupture(s) de continuite (trace tres serre)";
                if (!t.CanReorient) s += " ; importe sans donnees brutes (rotation/miroir indisponibles)";
                return s;
            }
        }

        public Preview GetPreview()
        {
            var p = new Preview();
            var t = CurrentTrack; var s = _snap;
            if (t != null) p.Points = t.GetPoints();
            if (t != null && s != null && s.Valid) { try { p.Frame = FrameBuilder.Build(s, Settings, _mapper, t.S1End, t.S2End, _yellow); } catch (Exception) { } }
            return p;
        }


        // ------------------------------------------------------------------ DataUpdate

        public void Update(RaceSnapshot s)
        {
            if (s == null) return;
            _snap = s;
            if (!s.Valid)
            {
                if (Learner.State == LearnState.Recording) Learner.Feed(new LearnInput { Valid = false });
                lock (_gate) { if (_ctxKey != "\u0001") _info = "Jeu arrete ou en menu."; }
                return;
            }
            string key = s.ContextKey;
            bool known = !string.IsNullOrEmpty(s.Circuit) || !string.IsNullOrEmpty(s.Game);
            if (known && key != _ctxKey) ChangeContext(s);

            var st = Learner.State;
            if (st == LearnState.WaitingForLine || st == LearnState.Recording)
            {
                var li = new LearnInput
                {
                    Valid = true, Paused = s.Paused, Suspended = s.Suspended, TimeMs = s.TimeMs, Frac = s.Frac, X = s.X, Z = s.Z, SpeedKmh = s.SpeedKmh,
                    HasCoords = s.HasCoords, LapValid = s.LapValid, InPit = s.InPit, Sector = s.Sector, SectorsCount = s.SectorsCount
                };
                if (Learner.Feed(li)) OnLearned();
            }
        }

        void ChangeContext(RaceSnapshot s)
        {
            TrackModel loaded = null; string msg;
            lock (_gate)
            {
                _ctxKey = s.ContextKey; _ctxGame = s.Game; _ctxCircuit = s.Circuit; _ctxLayout = s.Layout;
                _ctxName = !string.IsNullOrWhiteSpace(s.TrackDisplay) ? s.TrackDisplay : (s.Circuit + (string.IsNullOrEmpty(s.Layout) ? "" : " " + s.Layout));
                _ctxSeq++;
                Learner.Cancel();
                _track = null;
            }
            try { Store.TryLoad(s.Game, s.Circuit, s.Layout, out loaded); } catch (Exception ex) { Log("Lecture du trace : " + ex.Message); }
            lock (_gate)
            {
                _track = loaded;
                if (loaded != null) msg = "Trace charge (" + loaded.PointCount + " points).";
                else if (Settings.AutoLearn) { Learner.Start(); msg = "Aucun trace pour ce circuit : apprentissage au prochain tour."; }
                else msg = "Aucun trace pour ce circuit (apprentissage automatique desactive).";
                _info = msg;
            }
            Log("Contexte " + s.ContextKey + " : " + msg);
            Link.SetTrack(loaded == null ? null : TrackUpload.From(loaded));
        }

        void OnLearned()
        {
            var lap = Learner.Result; int seq; string g, c, l, n; int qt = 0; bool mir = false;
            lock (_gate)
            {
                seq = _ctxSeq; g = _ctxGame; c = _ctxCircuit; l = _ctxLayout; n = _ctxName;
                if (_track != null) { qt = _track.QuarterTurns; mir = _track.Mirror; }   // reapprentissage : on garde l'orientation choisie
                _info = "Calcul du trace...";
            }
            Task.Run(() =>
            {
                string err = null; TrackModel m = null;
                try
                {
                    m = TrackModel.Create(g, c, l, n, lap.Samples, lap.S1End, lap.S2End, lap.SectorsFromGame, qt, mir, out err);
                    if (m != null) Store.Save(m);
                }
                catch (Exception ex) { err = ex.Message; m = null; }
                lock (_gate)
                {
                    if (seq != _ctxSeq) return;      // circuit change entre-temps
                    if (m == null)
                    {
                        _info = "Echec du calcul du trace : " + err;
                        if (Settings.AutoLearn) Learner.Start();
                        return;
                    }
                    _track = m;
                    _info = "Trace appris et enregistre (" + m.PointCount + " points).";
                }
                Log(_info);
                Link.SetTrack(TrackUpload.From(m));
            });
        }

        // ------------------------------------------------------------------ IFrameSource (thread d'envoi)

        public FrameData GetFrame()
        {
            var s = _snap; TrackModel t;
            lock (_gate) { t = _track; }
            if (s == null || t == null) return null;
            if (NowMs() - s.TimeMs > FreshMs) return null;
            return FrameBuilder.Build(s, Settings, _mapper, t.S1End, t.S2End, _yellow);
        }

        // ------------------------------------------------------------------ commandes

        public string Relearn()
        {
            if (_ctxKey == "\u0001") return "Lancez d'abord le jeu (circuit inconnu).";
            lock (_gate) { Learner.Start(); _info = "Reapprentissage demande."; }
            return "Reapprentissage : faites un tour propre (depart au passage de la ligne).";
        }

        public string CancelLearning() { Learner.Cancel(); return "Apprentissage annule."; }

        public string SetOrientation(int quarterTurns, bool mirror)
        {
            TrackModel cur;
            lock (_gate) { cur = _track; }
            if (cur == null) return "Aucun trace a orienter.";
            var m = cur.Clone();
            m.QuarterTurns = ((quarterTurns % 4) + 4) % 4; m.Mirror = mirror;
            string err;
            if (!m.Rebuild(out err)) return err;
            try { Store.Save(m); } catch (Exception ex) { return "Trace modifie mais non enregistre : " + ex.Message; }
            lock (_gate) { _track = m; _info = "Orientation modifiee."; }
            Link.SetTrack(TrackUpload.From(m));
            return "Orientation appliquee (rotation " + (m.QuarterTurns * 90) + " deg, miroir " + (m.Mirror ? "oui" : "non") + ").";
        }

        public string ExportTrack(string path)
        {
            var t = CurrentTrack;
            if (t == null) return "Aucun trace a exporter.";
            try { TrackStore.WriteFile(path, t); return "Exporte : " + path; }
            catch (Exception ex) { return "Echec de l'export : " + ex.Message; }
        }

        public string ImportTrack(string path)
        {
            TrackModel m; string err;
            if (!TrackStore.TryReadFile(path, out m, out err)) return "Import refuse : " + err;
            try { Store.Save(m); } catch (Exception ex) { return "Import : ecriture impossible : " + ex.Message; }
            bool same;
            lock (_gate) { same = _ctxKey != "\u0001" && m.Game == _ctxGame && m.Circuit == _ctxCircuit && m.Layout == _ctxLayout; if (same) { _track = m; _info = "Trace importe."; Learner.Cancel(); } }
            if (same) { Link.SetTrack(TrackUpload.From(m)); return "Trace importe et actif (" + m.PointCount + " points)."; }
            return "Trace importe pour " + m.Game + " / " + m.Circuit + (string.IsNullOrEmpty(m.Layout) ? "" : " / " + m.Layout) + " : il sera utilise quand ce circuit sera en piste.";
        }

        public string DeleteTrack()
        {
            string g, c, l; TrackModel old;
            lock (_gate) { g = _ctxGame; c = _ctxCircuit; l = _ctxLayout; old = _track; }
            if (old == null) return "Aucun trace a supprimer.";
            try { var p = Store.PathFor(g, c, l); if (System.IO.File.Exists(p)) System.IO.File.Delete(p); } catch (Exception ex) { return "Suppression impossible : " + ex.Message; }
            lock (_gate) { _track = null; _info = "Trace supprime."; if (Settings.AutoLearn) Learner.Start(); }
            Link.SetTrack(null);
            return "Trace supprime." + (Settings.AutoLearn ? " Un nouvel apprentissage va demarrer." : "");
        }
    }
}
