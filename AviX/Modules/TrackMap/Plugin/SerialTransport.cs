using System;
using System.IO.Ports;
using System.Net;
using System.Threading;
using Avix.TrackMap.Core;
using Avix.Suite;

namespace Avix.TrackMap
{
    /// <summary>USB serie (CDC natif de l'ESP32-S3) : chaque paquet est encode COBS puis suivi d'un octet 0x00. Ouvre a 921600.</summary>
    internal sealed class SerialTransport : ITransport
    {
        readonly SerialPort _port;
        readonly CobsStreamDecoder _dec = new CobsStreamDecoder();
        readonly object _wlock = new object();
        volatile bool _closed;
        int _writeFails;
        const int MaxWriteFails = 4;

        public string Description { get; private set; }
        public bool IsSerial { get { return true; } }
        public event Action<RxPacket> Received;
        public event Action<string> Failed;

        const string Owner = "Track Map";   // AviX : reservation du port COM entre modules (PortRegistry)
        readonly string _portName;

        public SerialTransport(string portName)
        {
            if (string.IsNullOrWhiteSpace(portName)) throw new InvalidOperationException("aucun port COM choisi");
            string owner;
            if (!PortRegistry.TryClaim(portName, Owner, out owner)) throw new InvalidOperationException(portName.Trim() + " est deja utilise par le module " + owner + " de la suite");
            _portName = portName;
            Description = "USB serie (" + portName + ")";
            try
            {
                _port = new SerialPort(portName.Trim(), 921600, Parity.None, 8, StopBits.One)
                {
                    ReadTimeout = 200, WriteTimeout = 1500,
                    DtrEnable = true,    // le CDC natif de l'ESP32-S3 considere le port "ouvert" quand DTR est a 1
                    RtsEnable = false
                };
                _port.Open();
            }
            catch (Exception) { PortRegistry.Release(portName, Owner); throw; }
            _dec.PacketDecoded += d => { var h = Received; if (h != null) h(new RxPacket { Data = d }); };
            new Thread(ReadLoop) { IsBackground = true, Name = "AvixTM-serial" }.Start();
        }

        void ReadLoop()
        {
            var buf = new byte[1024];
            while (!_closed)
            {
                try
                {
                    int n = _port.Read(buf, 0, buf.Length);
                    if (n > 0) _dec.Push(buf, 0, n);
                }
                catch (TimeoutException) { }
                catch (Exception ex)
                {
                    if (_closed) return;
                    var f = Failed; if (f != null) f("port serie : " + ex.Message);
                    return;
                }
            }
        }

        public void SetTarget(IPEndPoint target) { }

        public void Send(byte[] packet)
        {
            if (_closed) return;
            byte[] framed = Cobs.EncodeFramed(packet);
            try
            {
                lock (_wlock) { _port.Write(framed, 0, framed.Length); }
                _writeFails = 0;
            }
            catch (Exception ex)
            {
                // Un ecrit qui expire (ESP occupe a ecrire en flash, USB sature : "delai de semaphore") n'est pas une
                // deconnexion : on jette le paquet (le protocole le renvoie) et on ne coupe qu'apres plusieurs echecs de suite.
                bool transient = (ex is TimeoutException || ex is System.IO.IOException) && _port.IsOpen;
                if (transient && ++_writeFails < MaxWriteFails)
                {
                    try { _port.DiscardOutBuffer(); } catch (Exception) { }
                    return;
                }
                _writeFails = 0;
                var f = Failed; if (f != null && !_closed) f("port serie : " + ex.Message);
            }
        }

        public void SendDiscover(byte[] packet) { Send(packet); }

        public void Dispose()
        {
            _closed = true;
            try { _port.Close(); } catch (Exception) { }
            try { _port.Dispose(); } catch (Exception) { }
            PortRegistry.Release(_portName, Owner);
        }
    }
}
