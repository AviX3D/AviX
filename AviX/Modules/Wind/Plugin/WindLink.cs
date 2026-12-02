// Liaison serie avec l'Arduino AVIX Wind. Meme methode que la Button Box (seul code teste dans un vrai SimHub) :
//  - candidats = port choisi, sinon cartes USB connues (Arduino 2341 / 2A03 / SparkFun 1B4F, + CH340 1A86 et FTDI 0403 des Nano) ;
//  - port reserve via PortRegistry (jamais celui de la Button Box ni du Track Map) ;
//  - poignee de main : "?" -> "AVIXWIND,2" (attente du reset du Nano a l'ouverture : "?" repete jusqu'a 4 s) ; une carte qui repond autre chose (AVIXBB...) est refermee ;
//  - boucle d'envoi dans un thread, reconnexion automatique.
// SECURITE : si les donnees SimHub sont perimees (> 1 s) ou la liaison perdue, on envoie 0 ; sans commande la carte coupe seule au bout de 2 s.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Management;
using System.Threading;
using Avix.Suite;
using Avix.Wind.Core;

namespace Avix.Wind
{
    internal sealed class WindLink
    {
        public const string Owner = "Wind";
        readonly Func<WindSettings> _settings;
        readonly Func<double[]> _output;
        readonly Func<double> _frameAgeSeconds;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly WindSender _sender = new WindSender();
        Thread _thread;
        volatile bool _run, _reconnect;
        SerialPort _port;
        volatile string _portName = "", _status = "Arret", _firmware = "";
        public string PortName { get { return _portName; } }
        public string Status { get { return _status; } }
        public string Firmware { get { return _firmware; } }
        public bool Connected { get { return _port != null && _portName != ""; } }
        public volatile float LastLeft, LastCenter, LastRight;

        public WindLink(Func<WindSettings> settings, Func<double[]> output, Func<double> frameAgeSeconds)
        { _settings = settings; _output = output; _frameAgeSeconds = frameAgeSeconds; }

        public void Start()
        {
            if (_run) return;
            _run = true; _reconnect = false; _status = "Recherche de la carte Wind...";
            _thread = new Thread(Loop) { IsBackground = true, Name = "AvixWind-serial" };
            _thread.Start();
        }

        public void Stop()
        {
            _run = false;
            try { if (_thread != null) _thread.Join(2500); } catch (Exception) { }
            _thread = null; _status = "Arret";
        }

        public void Reconnect() { _reconnect = true; }

        void Loop()
        {
            while (_run)
            {
                try
                {
                    if (_reconnect) { _reconnect = false; Close(true); }
                    if (_port == null)
                    {
                        _port = Find();
                        if (_port == null) { Wait(3000); continue; }
                        _sender.Reset();
                    }
                    var o = _output();   // { gauche, centre, droite } en %
                    double age = _frameAgeSeconds();
                    double g = WindSafety.Guard(o[0], age, true), c = WindSafety.Guard(o[1], age, true), d = WindSafety.Guard(o[2], age, true);
                    LastLeft = (float)g; LastCenter = (float)c; LastRight = (float)d;
                    string line = WindProtocol.EncodeSetpoint(g, c, d);
                    if (_sender.ShouldSend(_clock.ElapsedMilliseconds, line)) _port.Write(line);   // a chaque changement et au moins toutes les 30 ms
                    try { if (_port.BytesToRead > 0) _port.DiscardInBuffer(); } catch (Exception) { }
                    Thread.Sleep(10);
                }
                catch (Exception ex)
                {
                    _status = "Liaison perdue (" + ex.Message + "), nouvelle recherche...";
                    LastLeft = LastCenter = LastRight = 0;
                    Close(false);
                    Wait(1000);
                }
            }
            Close(true);   // arret propre : consigne 0 puis fermeture
        }

        void Wait(int ms) { for (int t = 0; t < ms && _run && !_reconnect; t += 100) Thread.Sleep(100); }

        void Close(bool sendZero)
        {
            var p = _port; string name = _portName;
            if (p != null)
            {
                if (sendZero) { try { p.Write(WindProtocol.EncodeSetpoint(0, 0, 0)); } catch (Exception) { } }
                try { p.Close(); } catch (Exception) { }
            }
            if (p != null || name != "") PortRegistry.Release(name, Owner);
            _port = null; _portName = ""; LastLeft = LastCenter = LastRight = 0;
        }

        static List<string> Candidates(string chosen)
        {
            var res = new List<string>();
            if (!string.IsNullOrWhiteSpace(chosen)) { res.Add(chosen.Trim()); return res; }
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'"))
                    foreach (ManagementObject o in q.Get())
                    {
                        string id = (o["PNPDeviceID"] as string ?? "").ToUpperInvariant();
                        string nom = o["Name"] as string ?? "";
                        if (!(id.Contains("VID_2341") || id.Contains("VID_1B4F") || id.Contains("VID_2A03") || id.Contains("VID_1A86") || id.Contains("VID_0403"))) continue;
                        int a = nom.LastIndexOf("(COM"), b = nom.LastIndexOf(')');
                        if (a >= 0 && b > a) res.Add(nom.Substring(a + 1, b - a - 1));
                    }
            }
            catch (Exception) { }
            return res;
        }

        SerialPort Find()
        {
            var names = Candidates(_settings().Port);
            if (names.Count == 0) { _status = string.IsNullOrWhiteSpace(_settings().Port) ? "Aucune carte Arduino trouvee (branche-la en USB)." : _settings().Port + " introuvable."; return null; }
            foreach (string name in names)
            {
                string owner;
                if (!PortRegistry.TryClaim(name, Owner, out owner)) { _status = name + " est deja utilise par le module " + owner + " de la suite."; continue; }
                SerialPort p = null;
                try
                {
                    p = new SerialPort(name, WindProtocol.Baud) { DtrEnable = true, RtsEnable = false, ReadTimeout = 250, WriteTimeout = 500, NewLine = "\n" };
                    p.Open();
                    // Nano / Uno : l'ouverture du port relance la carte (~1,5 s) -> on redemande "?" jusqu'a 4 s
                    var sw = Stopwatch.StartNew(); string version = null; string other = null;
                    while (sw.ElapsedMilliseconds < 4000 && _run && version == null)
                    {
                        p.Write("?\n");
                        long until = sw.ElapsedMilliseconds + 400;
                        while (sw.ElapsedMilliseconds < until && version == null)
                        {
                            try { string l = p.ReadLine(); string v; if (WindProtocol.TryParseHello(l, out v)) version = v; else if (!string.IsNullOrWhiteSpace(l)) other = l.Trim(); }
                            catch (TimeoutException) { }
                        }
                    }
                    if (version != null && !WindProtocol.IsCompatible(version))
                    {   // ancien firmware (protocole a 2 canaux) : il ne comprendrait pas "W,g,c,d"
                        _status = name + " : firmware AVIX Wind v" + version + " trop ancien, reflashe firmware\\AVIX_Wind (v2).";
                        try { p.Close(); } catch (Exception) { }
                        PortRegistry.Release(name, Owner);
                        continue;
                    }
                    if (version != null) { _portName = name; _firmware = version; _status = "Carte Wind connectee sur " + name + " (firmware " + version + ")"; return p; }
                    _status = other != null && other.StartsWith("AVIX") ? name + " : autre produit AVIX (" + other + ")." : name + " ne repond pas comme une carte AVIX Wind (firmware installe ?).";
                }
                catch (UnauthorizedAccessException) { _status = name + " est deja utilise par un autre programme."; }
                catch (Exception ex) { _status = name + " : " + ex.Message; }
                try { if (p != null) p.Close(); } catch (Exception) { }
                PortRegistry.Release(name, Owner);
            }
            return null;
        }
    }
}
