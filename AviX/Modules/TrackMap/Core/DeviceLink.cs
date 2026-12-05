using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Threading;

namespace Avix.TrackMap.Core
{
    public enum LinkState { Stopped, Searching, Connected }

    public sealed class LinkConfig
    {
        public ConnMode Mode = ConnMode.Auto;
        public string Ip = "";
        public string Com = "";
        public bool SameAs(LinkConfig o) { return o != null && Mode == o.Mode && Ip == o.Ip && Com == o.Com; }
    }

    /// <summary>Un trace pret a envoyer (pixels + secteurs).</summary>
    public sealed class TrackUpload
    {
        public uint TrackId; public string Name = ""; public TrackPoint[] Points = new TrackPoint[0];
        public ushort S1End = 21845, S2End = 43690; public ushort Crc;
        public static TrackUpload From(TrackModel m)
        {
            var p = m.GetPoints();
            return new TrackUpload { TrackId = m.TrackId, Name = m.DisplayName(), Points = p, S1End = (ushort)m.S1End, S2End = (ushort)m.S2End, Crc = Wire.PointsCrc(p) };
        }
    }

    public sealed class LinkStatus
    {
        public LinkState State;
        public string Text = "";
        public string DeviceName = "";
        public uint DeviceId;
        public string Firmware = "";
        public string TransportName = "";
        public bool TrackReady;
        public string TrackText = "";
        public string TestResult = "";
        public long FramesSent;
        public int IgnoredPackets;
    }

    public interface IFrameSource { FrameData GetFrame(); }

    /// <summary>
    /// Lien avec l'ESP32 : un thread dedie (independant de DataUpdate) qui gere decouverte / connexion / reconnexion,
    /// SETTINGS, TIME (chaque minute), PING, envoi du trace (TRACK_SELECT / BEGIN / CHUNK / END avec ACK, renvoi 300 ms x 5)
    /// et FRAME a 20 Hz.
    /// </summary>
    public sealed class DeviceLink : IDisposable
    {
        // delais (ms) ; publics pour que les tests puissent les reduire
        public int FrameIntervalMs = 50;
        public int DiscoverIntervalMs = 1000;
        public int PingIntervalMs = 2000;
        public int DeadAfterMs = 6000;
        public int TimeIntervalMs = 60000;
        public int AckTimeoutMs = 300;
        public int AckRetries = 5;
        public int EndTimeoutMs = 1500;
        public int RetryTrackAfterMs = 4000;
        public int DevicePort = Proto.UdpDevicePort;

        public Func<LinkConfig, ITransport> TransportFactory;
        public Func<DateTime> Now = () => DateTime.Now;
        public Action<string> Log = s => { };
        public Func<string, int?> GetUploadedCrc = k => null;     // "deviceId:trackId" -> crc deja envoye
        public Action<string, int> SetUploadedCrc = (k, v) => { };

        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly object _lock = new object();
        readonly ConcurrentQueue<RxItem> _rx = new ConcurrentQueue<RxItem>();
        readonly AutoResetEvent _wake = new AutoResetEvent(false);
        Thread _thread;
        volatile bool _stop;

        // configuration (ecrite par l'UI / le moteur, lue par le thread)
        LinkConfig _cfg = new LinkConfig();
        DeviceSettings _settings; bool _settingsDirty;
        TrackUpload _track; int _trackVersion;
        IFrameSource _source;
        bool _testRequested;

        // etat
        ITransport _tr; LinkConfig _trCfg; long _trFailedAt = -100000; string _trFailReason;
        bool _connected; long _connectedAt, _lastRx; HelloInfo _hello;
        bool _needInit; bool _trackSynced; int _syncedVersion = -1; long _nextTrackTry;
        long _nextDiscover, _nextPing, _nextTime, _nextFrame, _nextSettingsTry;
        ushort _seq;
        TrackStatusInfo _devTrack;
        string _text = "Arret", _trackText = "", _testResult = "";
        long _framesSent; int _ignored;
        string _lastLogged = "";

        sealed class RxItem { public Packet P; public IPEndPoint From; }

        public DeviceLink(Func<LinkConfig, ITransport> factory) { TransportFactory = factory; }

        // ------------------------------------------------------------------ API (thread-safe)

        public void Start()
        {
            if (_thread != null) return;
            _stop = false;
            _thread = new Thread(Run) { IsBackground = true, Name = "AvixTrackMap-link" };
            _thread.Start();
        }

        public void Dispose()
        {
            _stop = true; _wake.Set();
            var t = _thread; _thread = null;
            if (t != null && !t.Join(2000)) { try { t.Interrupt(); } catch (Exception) { } }
            DisposeTransport();
        }

        public void SetConfig(LinkConfig c) { lock (_lock) { _cfg = c; } _wake.Set(); }
        public void SetSettings(DeviceSettings s) { lock (_lock) { _settings = s; _settingsDirty = true; } _wake.Set(); }
        public void SetFrameSource(IFrameSource s) { lock (_lock) { _source = s; } }
        public void SetTrack(TrackUpload t) { lock (_lock) { _track = t; _trackVersion++; _trackText = t == null ? "" : _trackText; } _wake.Set(); }
        public void RequestTest() { lock (_lock) { _testRequested = true; _testResult = "Test en cours..."; } _wake.Set(); }

        public LinkStatus GetStatus()
        {
            lock (_lock)
            {
                var s = new LinkStatus
                {
                    State = _stop && _thread == null ? LinkState.Stopped : (_connected ? LinkState.Connected : LinkState.Searching),
                    Text = _text, TrackText = _trackText, TestResult = _testResult, FramesSent = _framesSent, IgnoredPackets = _ignored,
                    TrackReady = _connected && _trackSynced && _track != null
                };
                if (_hello != null) { s.DeviceName = _hello.Name; s.DeviceId = _hello.DeviceId; s.Firmware = _hello.FwMajor + "." + _hello.FwMinor; }
                var tr = _tr; if (tr != null) s.TransportName = tr.Description;
                return s;
            }
        }

        void SetText(string t)
        {
            lock (_lock) { _text = t; }
            if (t != _lastLogged) { _lastLogged = t; try { Log(t); } catch (Exception) { } }
        }
        void SetTrackText(string t) { lock (_lock) { _trackText = t; } }

        // ------------------------------------------------------------------ boucle

        long Ms { get { return _clock.ElapsedMilliseconds; } }

        void Run()
        {
            try
            {
                while (!_stop)
                {
                    try { Tick(); }
                    catch (ThreadInterruptedException) { return; }
                    catch (Exception ex) { SetText("Erreur interne : " + ex.Message); Log("DeviceLink : " + ex); Thread.Sleep(200); }
                }
            }
            finally { DisposeTransport(); }
        }

        void DisposeTransport()
        {
            ITransport t;
            lock (_lock) { t = _tr; _tr = null; _trCfg = null; _connected = false; }
            if (t != null) { try { t.Dispose(); } catch (Exception) { } }
        }

        void Tick()
        {
            LinkConfig cfg; bool test;
            lock (_lock) { cfg = _cfg; test = _testRequested; }

            // ---- transport selon la configuration
            if (_tr != null && (!cfg.SameAs(_trCfg) || _trFailReason != null))
            {
                bool failed = _trFailReason != null;
                DisposeTransport(); Disconnect(failed ? "Liaison perdue (" + _trFailReason + ")" : "Configuration changee");
                _trFailedAt = failed ? Ms : -100000; _trFailReason = null;
            }
            if (_tr == null)
            {
                if (Ms - _trFailedAt < 2000) { _wake.WaitOne(100); return; }
                string why;
                var t = OpenTransport(cfg, out why);
                if (t == null) { SetText(why); _trFailedAt = Ms; _wake.WaitOne(200); return; }
                t.Received += OnReceived;
                t.Failed += r => { _trFailReason = r; _wake.Set(); };
                lock (_lock) { _tr = t; _trCfg = cfg; }
                _nextDiscover = 0;
                SetText("Recherche de l'ecran (" + t.Description + ")...");
            }

            DrainRx();
            long now = Ms;

            if (!_connected)
            {
                if (test) { lock (_lock) { _testRequested = false; _testResult = "Aucun ecran connecte : lancez la recherche (verifiez Wi-Fi / cable USB)."; } }
                if (now >= _nextDiscover)
                {
                    _nextDiscover = now + DiscoverIntervalMs;
                    try { _tr.SendDiscover(Wire.Build(Proto.Discover, NextSeq(), null)); } catch (Exception ex) { _trFailReason = ex.Message; }
                }
                _wake.WaitOne(20);
                return;
            }

            // ---- connecte
            if (now - _lastRx > DeadAfterMs)
            {
                Disconnect("Ecran injoignable (plus de reponse) : nouvelle recherche...");
                return;
            }
            if (_needInit)
            {
                _needInit = false; _trackSynced = false; _syncedVersion = -1;
                _nextTime = 0; _nextTrackTry = 0;
                lock (_lock) { _settingsDirty = true; }
                _nextSettingsTry = 0;
            }

            DeviceSettings sett = null; bool sdirty;
            lock (_lock) { sdirty = _settingsDirty; sett = _settings; }
            if (sdirty && sett != null && now >= _nextSettingsTry)
            {
                int st = SendWithAck(Proto.Settings, Wire.SettingsPayload(sett), 3, AckTimeoutMs, false);
                if (st == 0) { lock (_lock) { if (ReferenceEquals(_settings, sett)) _settingsDirty = false; } }
                else _nextSettingsTry = Ms + 2000;
            }
            else if (sdirty && sett == null) { lock (_lock) { _settingsDirty = false; } }

            if (!_connected) return;
            if (now >= _nextTime)
            {
                _nextTime = now + TimeIntervalMs;
                uint epoch = LocalEpoch(Now());
                SendWithAck(Proto.Time, Wire.TimePayload(epoch), 3, AckTimeoutMs, false);
            }

            if (test) DoTest();
            if (!_connected) return;

            // ---- trace
            TrackUpload tr; int ver;
            lock (_lock) { tr = _track; ver = _trackVersion; }
            if (tr != null && (!_trackSynced || _syncedVersion != ver) && Ms >= _nextTrackTry)
            {
                bool ok = SyncTrack(tr, ver);
                if (ok) { _trackSynced = true; _syncedVersion = ver; }
                else if (_connected) { _trackSynced = false; _nextTrackTry = Ms + RetryTrackAfterMs; }
            }
            if (tr == null) { _trackSynced = false; _syncedVersion = ver; }
            if (!_connected) return;

            now = Ms;
            if (now >= _nextPing)
            {
                _nextPing = now + PingIntervalMs;
                SendRaw(Proto.Ping, null);
            }

            // ---- FRAME 20 Hz
            if (now >= _nextFrame)
            {
                _nextFrame += FrameIntervalMs;
                if (_nextFrame < now) _nextFrame = now + FrameIntervalMs;
                IFrameSource src; lock (_lock) { src = _source; }
                if (src != null && _trackSynced)
                {
                    FrameData f = null;
                    try { f = src.GetFrame(); } catch (Exception ex) { Log("GetFrame : " + ex.Message); }
                    if (f != null) { SendRaw(Proto.Frame, Wire.FramePayload(f)); lock (_lock) { _framesSent++; } }
                }
            }
            long wait = Math.Max(1, Math.Min(_nextFrame - Ms, 20));
            _wake.WaitOne((int)wait);
        }

        static readonly DateTime Epoch1970 = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        /// <summary>Heure LOCALE du PC exprimee en secondes depuis 1970-01-01 00:00:00 (comme si l'heure locale etait UTC).</summary>
        public static uint LocalEpoch(DateTime local)
        {
            double s = (new DateTime(local.Ticks, DateTimeKind.Unspecified) - Epoch1970).TotalSeconds;
            return s < 0 ? 0u : (uint)s;
        }

        ITransport OpenTransport(LinkConfig cfg, out string why)
        {
            why = null;
            try
            {
                var t = TransportFactory(cfg);
                if (t == null) { why = "Transport indisponible."; return null; }
                return t;
            }
            catch (Exception ex) { why = (cfg.Mode == ConnMode.SerialPort ? "Port " + cfg.Com + " : " : "Reseau : ") + ex.Message; return null; }
        }

        void Disconnect(string text)
        {
            bool was = _connected;
            lock (_lock) { _connected = false; _hello = null; _devTrack = null; _trackSynced = false; _trackText = ""; }
            _trackSynced = false; _syncedVersion = -1;
            SetText(text);
            _nextDiscover = 0;
            if (was) Log("Deconnecte : " + text);
        }

        // ------------------------------------------------------------------ reception

        void OnReceived(RxPacket r)
        {
            Packet p;
            var res = Wire.TryParse(r.Data, 0, r.Data.Length, out p);
            if (res != ParseResult.Ok) { lock (_lock) { _ignored++; } return; }
            _rx.Enqueue(new RxItem { P = p, From = r.From });
            _wake.Set();
        }

        void DrainRx()
        {
            RxItem it;
            while (_rx.TryDequeue(out it)) HandleRx(it);
        }

        void HandleRx(RxItem it)
        {
            long now = Ms;
            var p = it.P;
            if (p.Type == Proto.Hello)
            {
                HelloInfo h;
                if (!Wire.TryParseHello(p.Payload, out h)) return;
                var tr = _tr;
                if (tr != null && !tr.IsSerial && it.From != null && _trCfg != null && _trCfg.Mode == ConnMode.Auto)
                    tr.SetTarget(new IPEndPoint(it.From.Address, DevicePort));
                bool restart = _connected && now - _connectedAt > 800;   // un HELLO tout de suite apres la connexion = doublon de reponse a DISCOVER
                lock (_lock) { _hello = h; }
                _lastRx = now;
                if (!_connected || restart)
                {
                    lock (_lock) { _connected = true; }
                    _connectedAt = now; _needInit = true; _nextPing = now + PingIntervalMs; _nextFrame = now;
                    SetText("Connecte a " + h.Name + " (fw " + h.FwMajor + "." + h.FwMinor + ", " + (h.Transport == 1 ? "USB" : "Wi-Fi") + ")");
                }
                return;
            }
            if (_connected || p.Type == Proto.Ack || p.Type == Proto.TrackStatus) _lastRx = now;
            if (p.Type == Proto.TrackStatus)
            {
                TrackStatusInfo s;
                if (Wire.TryParseTrackStatus(p.Payload, out s)) lock (_lock) { _devTrack = s; }
            }
            else if (p.Type == Proto.Ack && !_connected && _trCfg != null && _trCfg.Mode == ConnMode.ManualIp)
            {
                // reponse a un PING en IP manuelle sans HELLO : on attend le HELLO (DISCOVER) pour connaitre l'appareil
            }
        }

        // ------------------------------------------------------------------ envoi

        ushort NextSeq() { return unchecked(_seq++); }

        ushort SendRaw(byte type, byte[] payload)
        {
            ushort seq = NextSeq();
            try { _tr.Send(Wire.Build(type, seq, payload)); }
            catch (Exception ex) { _trFailReason = ex.Message; }
            return seq;
        }

        /// <summary>Attend un paquet qui verifie le predicat (les autres sont traites normalement). null si delai depasse.</summary>
        Packet WaitFor(Func<Packet, bool> pred, int timeoutMs)
        {
            long end = Ms + timeoutMs;
            while (true)
            {
                RxItem it;
                while (_rx.TryDequeue(out it)) { HandleRx(it); if (pred(it.P)) return it.P; }
                long left = end - Ms;
                if (left <= 0 || _stop || !_connected || _trFailReason != null) return null;
                _wake.WaitOne((int)Math.Min(left, 20));
            }
        }

        /// <summary>Envoie et attend l'ACK correspondant (type + seq). Renvoie le status (0..4) ou -1 si pas de reponse apres les essais.</summary>
        int SendWithAck(byte type, byte[] payload, int tries, int timeoutMs, bool optional)
        {
            if (_tr == null) return -1;
            ushort seq = NextSeq();
            byte[] pkt = Wire.Build(type, seq, payload);
            for (int a = 0; a < tries; a++)
            {
                try { _tr.Send(pkt); } catch (Exception ex) { _trFailReason = ex.Message; return -1; }
                Packet ack = WaitFor(p =>
                {
                    AckInfo ai;
                    return p.Type == Proto.Ack && Wire.TryParseAck(p.Payload, out ai) && ai.AckedType == type && ai.AckedSeq == seq;
                }, timeoutMs);
                if (ack != null)
                {
                    AckInfo info; Wire.TryParseAck(ack.Payload, out info);
                    if (info.Status == Proto.AckBusy) { Thread.Sleep(100); continue; }
                    return info.Status;
                }
                if (!_connected || _stop) return -1;
                if (optional) return 0;             // ACK facultatif (serie) : on poursuit
            }
            return -1;
        }

        void DoTest()
        {
            lock (_lock) { _testRequested = false; }
            long t0 = Ms;
            int st = -1;
            if (_tr != null)
            {
                ushort seq = NextSeq();
                byte[] pkt = Wire.Build(Proto.Ping, seq, new byte[] { 1 });   // 1 = flash blanc (le PING de maintien de liaison, lui, est vide)
                for (int a = 0; a < 3 && st < 0; a++)
                {
                    try { _tr.Send(pkt); } catch (Exception ex) { _trFailReason = ex.Message; break; }
                    var ack = WaitFor(p => { AckInfo ai; return p.Type == Proto.Ack && Wire.TryParseAck(p.Payload, out ai) && ai.AckedType == Proto.Ping && ai.AckedSeq == seq; }, 500);
                    if (ack != null) st = 0;
                }
            }
            string r = st == 0 ? "OK : l'ecran a repondu en " + (Ms - t0) + " ms (il doit clignoter)." : "Echec : pas de reponse au PING.";
            lock (_lock) { _testResult = r; }
        }

        // ------------------------------------------------------------------ trace

        bool SyncTrack(TrackUpload t, int ver)
        {
            string key = DeviceKey() + ":" + Fmt.Hex32(t.TrackId);
            SetTrackText("Verification du trace sur l'ecran...");
            TrackStatusInfo st = null;
            for (int a = 0; a < AckRetries && st == null; a++)
            {
                ushort seq = SendRaw(Proto.TrackSelect, Wire.TrackSelectPayload(t.TrackId));
                var p = WaitFor(x => { TrackStatusInfo s; return x.Type == Proto.TrackStatus && Wire.TryParseTrackStatus(x.Payload, out s) && s.TrackId == t.TrackId; }, AckTimeoutMs);
                if (p != null) Wire.TryParseTrackStatus(p.Payload, out st);
                if (!_connected) return false;
            }
            if (st == null) { SetTrackText("L'ecran ne repond pas a TRACK_SELECT."); return false; }
            int? known = GetUploadedCrc(key);
            if (st.Present && st.PointCount == t.Points.Length && known.HasValue && known.Value == t.Crc)
            {
                SetTrackText("Trace deja present sur l'ecran (" + t.Points.Length + " points).");
                return true;
            }
            bool ok = Upload(t, ver);
            if (ok) { SetUploadedCrc(key, t.Crc); SetTrackText("Trace envoye (" + t.Points.Length + " points)."); }
            return ok;
        }

        bool TrackChanged(int ver) { lock (_lock) { return _trackVersion != ver; } }

        bool Upload(TrackUpload t, int ver)
        {
            bool serial = _tr != null && _tr.IsSerial;
            // BEGIN : l'ACK n'est pas exige par la spec -> facultatif (on tente une fois, on poursuit sinon)
            SetTrackText("Envoi du trace : debut...");
            int s = SendWithAck(Proto.TrackBegin, Wire.TrackBeginPayload(t.TrackId, t.Points.Length, t.S1End, t.S2End, t.Name), 1, AckTimeoutMs, true);
            if (s > 0 && s != Proto.AckBusy) { SetTrackText("Ecran : TRACK_BEGIN refuse (status " + s + ")."); return false; }
            for (int off = 0; off < t.Points.Length; off += Proto.MaxChunkPoints)
            {
                if (TrackChanged(ver) || !_connected) return false;
                int n = Math.Min(Proto.MaxChunkPoints, t.Points.Length - off);
                SetTrackText("Envoi du trace : " + (100 * off / t.Points.Length) + " %");
                s = SendWithAck(Proto.TrackChunk, Wire.TrackChunkPayload(t.TrackId, off, t.Points, off, n), AckRetries, AckTimeoutMs, serial);
                if (s != 0) { SetTrackText(s < 0 ? "Envoi du trace : pas d'ACK (abandon)." : "Ecran : TRACK_CHUNK refuse (status " + s + ")."); return false; }
            }
            // END : reponse = TRACK_STATUS(present=1) ou ACK status 3
            byte[] endPl = Wire.TrackEndPayload(t.TrackId, t.Crc);
            for (int a = 0; a < 3; a++)
            {
                ushort seq = SendRaw(Proto.TrackEnd, endPl);
                bool fail = false; int failStatus = 0;
                var p = WaitFor(x =>
                {
                    TrackStatusInfo si; AckInfo ai;
                    if (x.Type == Proto.TrackStatus && Wire.TryParseTrackStatus(x.Payload, out si) && si.TrackId == t.TrackId) return si.Present;
                    if (x.Type == Proto.Ack && Wire.TryParseAck(x.Payload, out ai) && ai.AckedType == Proto.TrackEnd && ai.Status != 0 && ai.Status != Proto.AckBusy) { fail = true; failStatus = ai.Status; return true; }
                    return false;
                }, EndTimeoutMs);
                if (p != null)
                {
                    if (fail) { SetTrackText("Ecran : enregistrement du trace refuse (status " + failStatus + ")."); return false; }
                    return true;
                }
                if (!_connected) return false;
            }
            SetTrackText("Envoi du trace : l'ecran n'a pas confirme TRACK_END.");
            return false;
        }

        string DeviceKey() { lock (_lock) { return _hello == null ? "0" : _hello.DeviceKey; } }
    }
}
