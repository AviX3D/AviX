// Liaison serie avec la box AVIX Drink : port a l'identique du BoxLink de l'appli Windows (avix_drink.py v4.0.0).
//  - candidats : ports USB-serie (puces des Nano et clones en premier), jamais le Bluetooth ; un port muet n'est pas rouvert
//    en boucle (5 s pour le dernier port connu, 30 s pour une puce connue, 90 s sinon : ca redemarre les Arduino de SimHub) ;
//  - on n'ecrit QUE sur un port qui s'est presente comme une box AVIX Drink (banniere dans les 3,2 s), ou sur le port impose ;
//  - PING -> PONG = firmware V2 (battement toutes les 2 s, perdue apres 6,5 s de silence) ; sinon V1 (on verifie que le port existe) ;
//  - televersement du firmware (Flash) : fait par ce meme thread, le seul a toucher au port ; la box se reconnecte ensuite toute seule ;
//  - '0' (pompe arretee) a la connexion et a la fermeture ; ports reserves via PortRegistry (pas de conflit avec Wind / LightBox).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Management;
using System.Text;
using System.Threading;
using Avix.Suite;
using Avix.Drink.Core;

namespace Avix.Drink
{
    internal sealed class DrinkLink
    {
        public const string Owner = "Drink";
        public const int Baud = 115200;
        const double BannerS = 3.2, PingTimeoutS = 1.2, HeartbeatS = 2.0, SilenceLostS = 6.5;
        static readonly string[] KnownUsb = { "VID_1A86&PID_7523", "VID_1A86&PID_5523", "VID_1A86&PID_55D4", "VID_0403&PID_6001",
            "VID_10C4&PID_EA60", "VID_2341&PID_0043", "VID_2341&PID_0001", "VID_2A03&PID_0043", "VID_2341&PID_0058" };

        readonly Func<string> _preferred, _forced;
        public Action<string, string> Connected = (port, fw) => { };   // appeles depuis le thread de la liaison
        public Action<string> Lost = why => { };
        public Action<string> Rx = line => { };
        public Func<string> NextCommand = () => null;                  // commande a envoyer ('1', '0', '2', "SPD:x\n"), null = rien

        Thread _thread;
        volatile bool _run, _retarget;
        SerialPort _ser;
        volatile string _port = "", _fw = "", _status = "Arrêt";
        volatile Version _version;                                     // lue dans la banniere, null si inconnue

        // ---- televersement du firmware
        sealed class FlashJob { public string Port; public FirmwareImage Image; }
        volatile FlashJob _job;
        volatile bool _flashing;
        double _flashProgress;
        public Action<bool, string> FlashDone = (ok, message) => { };  // appele depuis le thread de la liaison
        public Action<string> FlashLog = m => { };
        readonly Dictionary<string, double> _failed = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly StringBuilder _buf = new StringBuilder();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        double _lastRx, _lastPing, _lastList;
        string _logged = "", _justFlashed = "";

        public DrinkLink(Func<string> preferred, Func<string> forced) { _preferred = preferred; _forced = forced; }

        public string Port { get { return _port; } }
        public string Firmware { get { return _fw; } }
        public Version Version { get { return _version; } }
        public bool Flashing { get { return _flashing || _job != null; } }
        /// <summary>Avancement du televersement (0..1).</summary>
        public double FlashProgress { get { return Interlocked.CompareExchange(ref _flashProgress, 0, 0); } }
        public bool IsConnected { get { return _ser != null && _port != ""; } }
        public string Status { get { return _status; } }
        double Now { get { return _clock.Elapsed.TotalSeconds; } }

        void SetStatus(string s)
        {
            _status = s;
            if (s != _logged) { _logged = s; SuiteLog.Info("Drink : " + s); }
        }

        public void Start()
        {
            if (_run) return;
            _run = true; _retarget = false; _job = null;
            SetStatus("Recherche de la box...");
            _thread = new Thread(Loop) { IsBackground = true, Name = "AvixDrink-serial" };
            _thread.Start();
        }

        public void Stop()
        {
            _run = false;
            // envoi du firmware en cours : on le laisse finir (une dizaine de secondes), sinon la box resterait sans programme
            try { if (_thread != null) _thread.Join(_flashing ? 40000 : 3000); } catch (Exception) { }
            _thread = null;
            SetStatus("Arrêt");
        }

        /// <summary>Port impose change (ou « Reconnecter ») : on lache le port actuel et on recherche.</summary>
        public void Retarget() { _retarget = true; }

        /// <summary>Envoie le firmware sur ce port (thread de la liaison). Resultat : FlashDone.</summary>
        public void Flash(string port, FirmwareImage image)
        {
            if (Flashing || !_run) return;
            Interlocked.Exchange(ref _flashProgress, 0);
            _job = new FlashJob { Port = port, Image = image };
        }

        void DoFlash()
        {
            var job = _job;
            _flashing = true; _job = null;
            // deja identifiee comme une drink box (PONG ou banniere) ; un port impose muet ne suffit pas
            bool known = _ser != null && string.Equals(_port, job.Port, StringComparison.OrdinalIgnoreCase) && (_fw == "v2" || _version != null);
            string error = null, owner = null; bool claimed = false;
            try
            {
                Drop("mise à jour du firmware");
                SetStatus("Mise à jour de la box sur " + job.Port + "... Ne la débranche pas.");
                claimed = PortRegistry.TryClaim(job.Port, Owner, out owner);
                if (!claimed) throw new FlashException("Le port " + job.Port + " est utilisé par le module " + owner + " d'AviX : ce n'est pas la drink box.");
                var f = new NanoFlasher((dev, baud) => new NanoSerialPort(dev, baud)) { Log = m => { SuiteLog.Info("Drink firmware : " + m); FlashLog("Firmware : " + m); } };
                f.Progress = (stage, p) => Interlocked.Exchange(ref _flashProgress,
                    stage == FlashStage.Check ? 0.03 : stage == FlashStage.Connect ? 0.06 : stage == FlashStage.Write ? 0.06 + 0.54 * p : 0.6 + 0.4 * p);
                f.Flash(job.Port, job.Image, !known);
                _justFlashed = job.Port;
            }
            catch (FlashException ex) { error = ex.Message; }
            catch (Exception ex) { error = "Erreur inattendue : " + ex.Message; SuiteLog.Error("Drink firmware : " + ex); }
            if (claimed) PortRegistry.Release(job.Port, Owner);
            _failed.Remove(job.Port);                                   // on la recherche tout de suite
            SetStatus(error == null ? "Firmware installé : la box redémarre..." : "Recherche de la box...");
            _flashing = false;
            FlashDone(error == null, error ?? "Firmware " + FirmwareImage.Text(job.Image.Version) + " installé et vérifié.");
        }

        /// <summary>Ports ou le firmware peut etre installe quand la box n'est pas reconnue : (port, nom), puces de Nano connues en premier.</summary>
        public static List<KeyValuePair<string, string>> BoardPorts(out int knownCount)
        {
            var known = new List<KeyValuePair<string, string>>(); var others = new List<KeyValuePair<string, string>>();
            foreach (var c in ListPorts())
            {
                string owner = PortRegistry.OwnerOf(c.Name);
                if (owner != null && owner != Owner) continue;            // Wind, LightBox, Button Box... : jamais propose
                (c.Known ? known : others).Add(new KeyValuePair<string, string>(c.Name, c.Label));
            }
            knownCount = known.Count;
            known.AddRange(others);
            return known;
        }

        void Loop()
        {
            while (_run)
            {
                try
                {
                    if (_job != null) DoFlash();
                    else if (_ser == null) { if (!Search()) Wait(1500); }
                    else Service();
                }
                catch (Exception ex) { Drop("erreur : " + ex.Message); }
            }
            Close(true);
            if (_port != "") { PortRegistry.Release(_port, Owner); _port = ""; }
        }

        void Wait(int ms) { for (int t = 0; t < ms && _run && !_retarget && _job == null; t += 50) Thread.Sleep(50); }

        // ---------------------------------------------------------------- recherche
        sealed class Cand { public string Name, Label; public bool Known; }

        static List<Cand> ListPorts()
        {
            var all = new List<Cand>();
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'"))
                    foreach (ManagementObject o in q.Get())
                    {
                        string id = (o["PNPDeviceID"] as string ?? "").ToUpperInvariant();
                        string nom = o["Name"] as string ?? "";
                        if (id.Contains("BTHENUM") || nom.ToUpperInvariant().Contains("BLUETOOTH")) continue;
                        int a = nom.LastIndexOf("(COM"), b = nom.LastIndexOf(')');
                        if (a < 0 || b <= a) continue;
                        bool known = false;
                        foreach (var k in KnownUsb) if (id.Contains(k)) known = true;
                        all.Add(new Cand { Name = nom.Substring(a + 1, b - a - 1), Label = nom, Known = known });
                    }
            }
            catch (Exception)
            {
                try { foreach (var n in SerialPort.GetPortNames()) all.Add(new Cand { Name = n, Label = n }); } catch (Exception) { }
            }
            return all;
        }

        List<Cand> Candidates()
        {
            var all = ListPorts();
            string pref = _justFlashed != "" ? _justFlashed : _preferred() ?? "";
            double now = Now;
            var keep = new List<Cand>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in all)
            {
                seen.Add(c.Name);
                bool isPref = string.Equals(c.Name, pref, StringComparison.OrdinalIgnoreCase);
                double backoff = isPref ? 5 : (c.Known ? 30 : 90), failedAt;
                bool isNew = !_seen.Contains(c.Name);
                if (!isNew && _failed.TryGetValue(c.Name, out failedAt) && now - failedAt < backoff) continue;
                string owner = PortRegistry.OwnerOf(c.Name);
                if (owner != null && owner != Owner) continue;            // port d'un autre module AviX (Wind, LightBox, Button Box...)
                keep.Add(c);
            }
            _seen = seen;
            keep.Sort((x, y) => Score(x, pref).CompareTo(Score(y, pref)));
            return keep;
        }

        static int Score(Cand c, string pref)
        {
            int s = 0;
            if (string.Equals(c.Name, pref, StringComparison.OrdinalIgnoreCase)) s -= 100;
            if (c.Known) s -= 50;
            return s;
        }

        bool Search()
        {
            _retarget = false;
            string forced = (_forced() ?? "").Trim();
            if (forced != "") { bool ok = TryPort(forced, true); if (!ok) SetStatus("Port imposé " + forced + " : pas de réponse (box débranchée ou port pris par un autre programme)."); return ok; }
            var cands = Candidates();
            if (cands.Count == 0) { SetStatus("Box introuvable : branche-la en USB (aucun port libre à tester)."); return false; }
            foreach (var c in cands)
            {
                if (!_run || _retarget || _job != null) break;
                SetStatus("Recherche de la box... (essai de " + c.Name + ")");
                if (TryPort(c.Name, false)) return true;
            }
            if (_run) SetStatus("Box introuvable : branche-la en USB. Les ports muets sont retestés toutes les 30 à 90 s.");
            return false;
        }

        string ReadLine(SerialPort ser)
        {
            string s = _buf.ToString();
            int nl = s.IndexOf('\n');
            if (nl < 0)
            {
                int n = ser.BytesToRead;
                if (n > 0)
                {
                    var b = new byte[n];
                    int r = ser.Read(b, 0, n);
                    _buf.Append(Encoding.UTF8.GetString(b, 0, r));
                    s = _buf.ToString(); nl = s.IndexOf('\n');
                }
                else { Thread.Sleep(20); return ""; }
            }
            if (nl >= 0)
            {
                _buf.Remove(0, nl + 1);
                return s.Substring(0, nl).Trim();
            }
            if (_buf.Length > 512) _buf.Clear();
            return "";
        }

        static bool IsOtherAvix(string upper)
        {   // les autres produits AVIX se presentent aussi en « AVIX... » : ce ne sont pas des box Drink
            return upper.StartsWith("AVIXWIND") || upper.StartsWith("AVIXLIGHTBOX") || upper.Contains("TRACKMAP") || upper.Contains("BUTTON");
        }

        bool TryPort(string dev, bool forced)
        {
            string owner;
            if (!PortRegistry.TryClaim(dev, Owner, out owner)) { _failed[dev] = Now; return false; }
            SerialPort ser = null;
            string fw = null; Version version = null;
            try
            {
                ser = new SerialPort(dev, Baud) { DtrEnable = true, RtsEnable = false, ReadTimeout = 50, WriteTimeout = 1000 };
                ser.Open();
            }
            catch (Exception)
            {
                _failed[dev] = Now;
                try { if (ser != null) ser.Dispose(); } catch (Exception) { }
                PortRegistry.Release(dev, Owner);
                return false;
            }
            try
            {
                _buf.Clear();
                bool isPref = string.Equals(dev, _preferred() ?? "", StringComparison.OrdinalIgnoreCase);
                double t0 = Now; bool banner = false, other = false;
                while (Now - t0 < BannerS && _run && _job == null)
                {
                    string u = ReadLine(ser).ToUpperInvariant();
                    if (u.Contains("AVIX")) { if (IsOtherAvix(u)) other = true; else { banner = true; version = FirmwareImage.BannerVersion(u); } break; }
                }
                if (_job != null) other = true;                       // envoi du firmware demande : on lache ce port tout de suite
                if (!other && (banner || forced || isPref))
                {
                    ser.DiscardInBuffer(); _buf.Clear();
                    ser.Write("PING\n");
                    double t1 = Now;
                    while (Now - t1 < PingTimeoutS && _run)
                        if (ReadLine(ser).ToUpperInvariant() == "PONG") { fw = "v2"; break; }
                    if (fw == null && banner) fw = "v1";
                }
                if (fw == null && forced && !other) fw = "v1";
            }
            catch (Exception) { fw = null; }
            if (fw == null)
            {
                try { ser.Close(); } catch (Exception) { }
                _failed[dev] = Now;
                PortRegistry.Release(dev, Owner);
                return false;
            }
            _ser = ser; _port = dev; _fw = fw; _version = version; _justFlashed = "";
            _lastRx = Now; _lastPing = 0; _lastList = Now;
            while (NextCommand() != null) { }                             // pas de vieille commande au branchement
            try { ser.Write("0"); } catch (Exception) { }                 // pompe arretee par securite
            SetStatus("Box connectée sur " + dev + (fw == "v2" ? " (firmware " + (version != null ? FirmwareImage.Text(version) : "V2") + ")" : " (ancien firmware V1 : débit réglable indisponible)"));
            Connected(dev, fw);
            return true;
        }

        // ---------------------------------------------------------------- liaison etablie
        void Service()
        {
            if (_retarget) { _retarget = false; Drop("changement de port"); return; }
            var ser = _ser;
            string line = ReadLine(ser);
            double now = Now;
            if (line != "")
            {
                _lastRx = now;
                if (line.ToUpperInvariant() != "PONG") Rx(line);
            }
            string cmd;
            while ((cmd = NextCommand()) != null) ser.Write(cmd);
            if (_fw == "v2")
            {
                if (now - _lastPing > HeartbeatS) { ser.Write("PING\n"); _lastPing = now; }
                if (now - _lastRx > SilenceLostS) Drop("la box ne répond plus");
            }
            else if (now - _lastList > 2.0)
            {
                _lastList = now;                                          // firmware V1 : on verifie que le port existe encore
                try { if (Array.IndexOf(SerialPort.GetPortNames(), _port) < 0) Drop("débranchée"); } catch (Exception) { }
            }
        }

        void Close(bool sendOff)
        {
            var ser = _ser;
            if (ser != null)
            {
                if (sendOff) { try { ser.Write("0"); ser.BaseStream.Flush(); } catch (Exception) { } }
                try { ser.Close(); } catch (Exception) { }
            }
            _ser = null;
        }

        void Drop(string why)
        {
            bool was = _ser != null;
            string port = _port;
            Close(true);
            if (port != "") PortRegistry.Release(port, Owner);
            _port = ""; _fw = ""; _version = null;
            if (was)
            {
                SetStatus("Box perdue (" + why + "), nouvelle recherche...");
                Lost(why);
            }
        }
    }
}
