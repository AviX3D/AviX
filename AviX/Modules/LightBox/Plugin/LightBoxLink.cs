// Liaison serie avec une LightBox en firmware AviX (firmware/AVIX_LightBox). Meme methode que AVIX Wind :
//  candidats = port choisi, sinon cartes Arduino / CH340 / FTDI ; port reserve via PortRegistry ; poignee de main "?" -> "AVIXLIGHTBOX,1,<nbLED>".
//  Une image toutes les 33 ms au plus ; on attend l'accuse 'K' de la carte avant la suivante (timeout 150 ms).
//  A l'arret : image noire puis fermeture. La carte s'eteint seule sans image depuis 2 s.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Management;
using System.Threading;
using Avix.LightBox.Core;
using Avix.Suite;

namespace Avix.LightBox
{
    internal sealed class LightBoxLink
    {
        public const string Owner = "LightBox";
        readonly Func<LightBoxSettings> _settings;
        readonly Func<byte[]> _frame;       // image deja dans l'ordre de la chaine (luminosite appliquee)
        Thread _thread;
        volatile bool _run, _reconnect;
        SerialPort _port;
        volatile string _portName = "", _firmware = "";
        string _status = "Arret", _logged = "";
        // chaque changement d'etat est aussi ecrit dans le journal de SimHub (Logs\SimHub.txt) pour le depannage
        string StatusSet
        {
            set
            {
                _status = value;
                string key = value.Length > 40 ? value.Substring(0, 40) : value;
                if (key != _logged) { _logged = key; try { SuiteLog.Info("LightBox : " + value); } catch (Exception) { } }
            }
        }
        public volatile int Fps;
        public string PortName { get { return _portName; } }
        public string Status { get { return _status; } }
        public string Firmware { get { return _firmware; } }
        public bool Connected { get { return _port != null && _portName != ""; } }

        public LightBoxLink(Func<LightBoxSettings> settings, Func<byte[]> frame) { _settings = settings; _frame = frame; }

        public void Start()
        {
            if (_run) return;
            _run = true; _reconnect = false; StatusSet = "Recherche de la LightBox...";
            _thread = new Thread(Loop) { IsBackground = true, Name = "AvixLightBox-serial" };
            _thread.Start();
        }

        public void Stop()
        {
            _run = false;
            try { if (_thread != null) _thread.Join(2500); } catch (Exception) { }
            _thread = null; StatusSet = "Arret";
        }

        public void Reconnect() { _reconnect = true; }

        void Loop()
        {
            var sw = Stopwatch.StartNew();
            int frames = 0; long fpsAt = 0;
            while (_run)
            {
                try
                {
                    if (_reconnect) { _reconnect = false; Close(true); }
                    if (_port == null)
                    {
                        _port = Find();
                        if (_port == null) { Wait(3000); continue; }
                    }
                    long t0 = sw.ElapsedMilliseconds;
                    var rgb = _frame();
                    _port.Write(LightBoxProtocol.EncodeFrame(rgb), 0, rgb.Length + 5);
                    WaitAck(150);
                    Report(sw.ElapsedMilliseconds);
                    frames++;
                    if (sw.ElapsedMilliseconds - fpsAt >= 1000) { Fps = frames; frames = 0; fpsAt = sw.ElapsedMilliseconds; }
                    int rest = 33 - (int)(sw.ElapsedMilliseconds - t0);
                    if (rest > 0) Thread.Sleep(rest);
                }
                catch (Exception ex)
                {
                    StatusSet = "Liaison perdue (" + ex.Message + "), nouvelle recherche...";
                    Fps = 0;
                    Close(false);
                    Wait(1000);
                }
            }
            Close(true);
        }

        // diagnostic : accuses recus de la carte (K = image affichee, E = image refusee, somme fausse)
        public volatile int AckOk, AckBad, AckNone;
        int _reports; long _reportAt;

        void WaitAck(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                int n = _port.BytesToRead;
                if (n > 0)
                {
                    var b = new byte[n];
                    _port.Read(b, 0, n);
                    if (Array.IndexOf(b, (byte)'K') >= 0) { AckOk++; return; }
                    if (Array.IndexOf(b, (byte)'E') >= 0) { AckBad++; return; }
                }
                else Thread.Sleep(1);
            }
            AckNone++;
        }

        void Report(long nowMs)
        {
            if (_reports >= 6 || nowMs - _reportAt < 5000) return;
            _reportAt = nowMs; _reports++;
            try { SuiteLog.Info("LightBox : images affichees " + AckOk + ", refusees (somme fausse) " + AckBad + ", sans reponse " + AckNone); } catch (Exception) { }
        }

        void Wait(int ms) { for (int t = 0; t < ms && _run && !_reconnect; t += 100) Thread.Sleep(100); }

        void Close(bool sendBlack)
        {
            var p = _port; string name = _portName;
            if (p != null)
            {
                if (sendBlack)
                {
                    try { var s = _settings(); var z = new byte[s.LedCount * 3]; p.Write(LightBoxProtocol.EncodeFrame(z), 0, z.Length + 5); } catch (Exception) { }
                }
                try { p.Close(); } catch (Exception) { }
            }
            if (p != null || name != "") PortRegistry.Release(name, Owner);
            _port = null; _portName = ""; Fps = 0;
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
            if (names.Count == 0) { StatusSet = string.IsNullOrWhiteSpace(_settings().Port) ? "Aucune carte Arduino trouvee (branche la LightBox en USB)." : _settings().Port + " introuvable."; return null; }
            foreach (string name in names)
            {
                string owner;
                if (!PortRegistry.TryClaim(name, Owner, out owner)) { StatusSet = name + " est deja utilise par le module " + owner + "."; continue; }
                SerialPort p = null;
                try
                {
                    p = new SerialPort(name, LightBoxProtocol.Baud) { DtrEnable = true, RtsEnable = false, ReadTimeout = 250, WriteTimeout = 500, NewLine = "\n" };
                    p.Open();
                    var sw = Stopwatch.StartNew(); int version = 0, leds = 0; string other = null; bool ok = false;
                    while (sw.ElapsedMilliseconds < 4000 && _run && !ok)
                    {
                        p.Write("?\n");
                        long until = sw.ElapsedMilliseconds + 400;
                        while (sw.ElapsedMilliseconds < until && !ok)
                        {
                            try { string l = p.ReadLine(); if (LightBoxProtocol.TryParseHello(l, out version, out leds)) ok = true; else if (!string.IsNullOrWhiteSpace(l)) other = l.Trim(); }
                            catch (TimeoutException) { }
                        }
                    }
                    if (ok)
                    {
                        _portName = name; _firmware = version + (leds > 0 ? " (" + leds + " LED)" : "");
                        StatusSet = "LightBox connectee sur " + name + " (firmware AviX " + _firmware + ")";
                        if (leds > 0 && leds != _settings().LedCount) _status += " - attention : la carte annonce " + leds + " LED, le reglage en prevoit " + _settings().LedCount;
                        return p;
                    }
                    StatusSet = other != null && other.StartsWith("AVIX") ? name + " : autre produit AVIX (" + other + ")." :
                        name + " ne repond pas comme une LightBox AviX (firmware SimHub d'origine ? reflashe firmware\\AVIX_LightBox ou repasse en mode Appareil SimHub).";
                }
                catch (UnauthorizedAccessException) { StatusSet = name + " est deja utilise par un autre programme (SimHub l'utilise peut-etre encore pour l'appareil LightBox)."; }
                catch (Exception ex) { StatusSet = name + " : " + ex.Message; }
                try { if (p != null) p.Close(); } catch (Exception) { }
                PortRegistry.Release(name, Owner);
            }
            return null;
        }
    }
}
