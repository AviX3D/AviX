using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;

namespace Avix.TrackMap.Core
{
    public sealed class RxPacket
    {
        public byte[] Data;          // paquet brut (apres decodage COBS en serie) : magic ... crc
        public IPEndPoint From;      // null en serie
    }

    /// <summary>Transport d'octets : un paquet = un datagramme (UDP) ou un bloc COBS + 0x00 (serie).</summary>
    public interface ITransport : IDisposable
    {
        string Description { get; }
        bool IsSerial { get; }
        event Action<RxPacket> Received;
        event Action<string> Failed;               // erreur d'E/S fatale : le lien recree le transport
        void Send(byte[] packet);                  // vers l'appareil courant (UDP : cible connue ; sinon ignore)
        void SendDiscover(byte[] packet);          // UDP : broadcast ; serie : identique a Send
        void SetTarget(IPEndPoint target);         // UDP : IP:port de l'appareil
    }

    /// <summary>UDP : un socket d'envoi/reception (ephemere, broadcast autorise) + un socket d'ecoute HELLO (port 51076).</summary>
    public sealed class UdpTransport : ITransport
    {
        readonly Socket _main;
        readonly Socket _hello;
        readonly int _devicePort;
        volatile IPEndPoint _target;
        volatile bool _closed;

        public string Description { get { return "Wi-Fi (UDP)"; } }
        public bool IsSerial { get { return false; } }
        public event Action<RxPacket> Received;
        public event Action<string> Failed;

        public UdpTransport(IPEndPoint initialTarget, int devicePort, int helloPort)
        {
            _devicePort = devicePort;
            _target = initialTarget;
            _main = NewSocket(0, false);
            _hello = null;
            Socket h = null;
            if (helloPort > 0) { try { h = NewSocket(helloPort, true); } catch (Exception) { h = null; } }   // port deja pris : decouverte par DISCOVER seulement
            _hello = h;
            StartReader(_main, "AvixTM-udp-main");
            if (_hello != null) StartReader(_hello, "AvixTM-udp-hello");
        }

        public int LocalPort { get { return ((IPEndPoint)_main.LocalEndPoint).Port; } }

        static Socket NewSocket(int port, bool reuse)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                if (reuse) s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                s.EnableBroadcast = true;
                try { s.IOControl(-1744830452, new byte[] { 0 }, null); } catch (Exception) { /* SIO_UDP_CONNRESET : Windows seulement */ }
                s.Bind(new IPEndPoint(IPAddress.Any, port));
                return s;
            }
            catch (Exception) { s.Close(); throw; }
        }

        void StartReader(Socket sock, string name)
        {
            var t = new Thread(() => ReadLoop(sock)) { IsBackground = true, Name = name };
            t.Start();
        }

        void ReadLoop(Socket sock)
        {
            var buf = new byte[2048];
            while (!_closed)
            {
                try
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    int n = sock.ReceiveFrom(buf, ref ep);
                    if (n <= 0) continue;
                    var data = new byte[n]; Array.Copy(buf, data, n);
                    var h = Received; if (h != null) h(new RxPacket { Data = data, From = (IPEndPoint)ep });
                }
                catch (SocketException ex)
                {
                    if (_closed) return;
                    if (ex.SocketErrorCode == SocketError.ConnectionReset || ex.SocketErrorCode == SocketError.MessageSize || ex.SocketErrorCode == SocketError.Interrupted) continue;
                    var f = Failed; if (f != null) f("Reseau : " + ex.Message);
                    return;
                }
                catch (ObjectDisposedException) { return; }
                catch (Exception ex) { if (_closed) return; var f = Failed; if (f != null) f("Reseau : " + ex.Message); return; }
            }
        }

        public void SetTarget(IPEndPoint target) { _target = target; }

        public void Send(byte[] packet)
        {
            var t = _target;
            if (t == null || _closed) return;
            try { _main.SendTo(packet, t); } catch (SocketException) { /* reseau coupe : le lien detecte l'absence de reponse */ }
        }

        public void SendDiscover(byte[] packet)
        {
            if (_closed) return;
            var sent = new HashSet<string>();
            Action<IPAddress> go = a =>
            {
                if (!sent.Add(a.ToString())) return;
                try { _main.SendTo(packet, new IPEndPoint(a, _devicePort)); } catch (Exception) { }
            };
            go(IPAddress.Broadcast);
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        byte[] a = ua.Address.GetAddressBytes(), m = ua.IPv4Mask.GetAddressBytes(), b = new byte[4];
                        for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
                        go(new IPAddress(b));
                    }
                }
            }
            catch (Exception) { }
            var t = _target;
            if (t != null) { try { _main.SendTo(packet, t); } catch (Exception) { } }
        }

        public void Dispose()
        {
            _closed = true;
            try { _main.Close(); } catch (Exception) { }
            try { if (_hello != null) _hello.Close(); } catch (Exception) { }
        }
    }
}
