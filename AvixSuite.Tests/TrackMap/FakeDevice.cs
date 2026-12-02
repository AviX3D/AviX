using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    /// <summary>ESP32 simule : meme protocole que le firmware (SPEC 3). Independant du transport (UDP ou serie COBS).</summary>
    class FakeDevice
    {
        public uint DeviceId = 0x00A1B2C3; public string Name = "AVIX-TM-TEST"; public byte TransportCode = 0;
        public volatile bool Silent;                   // n'emet / ne repond plus (debranche)
        public int DropChunkAcks;                      // nombre d'ACK de TRACK_CHUNK a "perdre"
        public bool AckBegin = true, AckChunks = true; // le firmware serie peut ne pas ACK
        public int FailEnd;                            // nombre de TRACK_END a refuser (ACK status 3)
        public readonly object Lock = new object();
        public readonly Dictionary<uint, TrackPoint[]> Stored = new Dictionary<uint, TrackPoint[]>();
        public readonly Dictionary<uint, int[]> StoredSectors = new Dictionary<uint, int[]>();
        public readonly List<FrameData> Frames = new List<FrameData>();
        public readonly List<string> Log = new List<string>();
        public DeviceSettings LastSettings; public uint LastTime; public int TimeCount, PingCount, SettingsCount, ChunkReceived, BeginCount, EndCount, BadPackets;
        public uint SelectedTrack; public string LastName = "";
        uint _bId; int _bCount; TrackPoint[] _bPts; int _bFilled;
        ushort _seq;

        public void Reboot() { lock (Lock) { Stored.Clear(); StoredSectors.Clear(); Frames.Clear(); SelectedTrack = 0; } }

        public byte[] Reply(byte type, byte[] payload) { return Wire.Build(type, _seq++, payload); }

        public byte[] HelloPacket()
        {
            return Reply(Proto.Hello, Wire.HelloPayload(new HelloInfo { DeviceId = DeviceId, FwMajor = 1, FwMinor = 0, Width = 64, Height = 64, Transport = TransportCode, Name = Name }));
        }

        /// <summary>Traite un paquet recu (brut). Renvoie les paquets a emettre.</summary>
        public List<byte[]> Handle(byte[] raw)
        {
            var outp = new List<byte[]>();
            if (Silent) return outp;
            Packet p;
            if (Wire.TryParse(raw, out p) != ParseResult.Ok) { lock (Lock) BadPackets++; return outp; }
            Func<byte, byte, byte[]> ack = (t, st) => Reply(Proto.Ack, Wire.AckPayload(t, p.Seq, st));
            lock (Lock)
            {
                switch (p.Type)
                {
                    case Proto.Discover: outp.Add(HelloPacket()); break;
                    case Proto.Ping: PingCount++; outp.Add(ack(Proto.Ping, 0)); break;
                    case Proto.TrackSelect:
                        {
                            uint id = BitConverter.ToUInt32(p.Payload, 0); SelectedTrack = id;
                            bool has = Stored.ContainsKey(id);
                            outp.Add(Reply(Proto.TrackStatus, Wire.TrackStatusPayload(id, has, has ? Stored[id].Length : 0)));
                            break;
                        }
                    case Proto.TrackBegin:
                        {
                            uint id; int c, s1, s2; string nm;
                            if (!Wire.TryParseTrackBegin(p.Payload, out id, out c, out s1, out s2, out nm) || c < 1 || c > 1024) { outp.Add(ack(Proto.TrackBegin, 1)); break; }
                            _bId = id; _bCount = c; _bPts = new TrackPoint[c]; _bFilled = 0; BeginCount++; LastName = nm;
                            StoredSectors[id] = new[] { s1, s2 };
                            if (AckBegin) outp.Add(ack(Proto.TrackBegin, 0));
                            break;
                        }
                    case Proto.TrackChunk:
                        {
                            uint id; int off; TrackPoint[] pts;
                            if (!Wire.TryParseTrackChunk(p.Payload, out id, out off, out pts) || id != _bId || off + pts.Length > _bCount) { outp.Add(ack(Proto.TrackChunk, 1)); break; }
                            ChunkReceived++;
                            Array.Copy(pts, 0, _bPts, off, pts.Length); _bFilled = Math.Max(_bFilled, off + pts.Length);
                            if (!AckChunks) break;
                            if (DropChunkAcks > 0) { DropChunkAcks--; break; }
                            outp.Add(ack(Proto.TrackChunk, 0));
                            break;
                        }
                    case Proto.TrackEnd:
                        {
                            uint id; ushort crc;
                            if (!Wire.TryParseTrackEnd(p.Payload, out id, out crc) || id != _bId) { outp.Add(ack(Proto.TrackEnd, 1)); break; }
                            EndCount++;
                            if (FailEnd > 0) { FailEnd--; outp.Add(ack(Proto.TrackEnd, 3)); break; }
                            if (_bFilled != _bCount || Wire.PointsCrc(_bPts) != crc) { outp.Add(ack(Proto.TrackEnd, 3)); break; }
                            Stored[id] = (TrackPoint[])_bPts.Clone(); SelectedTrack = id;
                            outp.Add(Reply(Proto.TrackStatus, Wire.TrackStatusPayload(id, true, _bCount)));
                            break;
                        }
                    case Proto.Settings:
                        { DeviceSettings s; if (Wire.TryParseSettings(p.Payload, out s)) { LastSettings = s; SettingsCount++; outp.Add(ack(Proto.Settings, 0)); } else outp.Add(ack(Proto.Settings, 1)); break; }
                    case Proto.Time:
                        LastTime = BitConverter.ToUInt32(p.Payload, 0); TimeCount++; outp.Add(ack(Proto.Time, 0)); break;
                    case Proto.Frame:
                        { FrameData f; if (Wire.TryParseFrame(p.Payload, out f)) Frames.Add(f); else BadPackets++; break; }
                    default: outp.Add(ack(p.Type, 1)); break;
                }
            }
            return outp;
        }

        public int FrameCount { get { lock (Lock) return Frames.Count; } }
        public FrameData LastFrame { get { lock (Lock) return Frames.LastOrDefault(); } }
    }

    /// <summary>ESP32 simule en UDP sur 127.0.0.1.</summary>
    sealed class UdpFakeDevice : FakeDevice, IDisposable
    {
        readonly Socket _sock; public readonly int Port; volatile bool _stop;
        public UdpFakeDevice(int port) { Port = port; _sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); _sock.Bind(new IPEndPoint(IPAddress.Loopback, port)); new Thread(Loop) { IsBackground = true }.Start(); }

        void Loop()
        {
            var buf = new byte[2048];
            while (!_stop)
            {
                try
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    int n = _sock.ReceiveFrom(buf, ref ep);
                    var raw = new byte[n]; Array.Copy(buf, raw, n);
                    foreach (var r in Handle(raw)) _sock.SendTo(r, ep);
                }
                catch (Exception) { if (_stop) return; }
            }
        }

        /// <summary>HELLO diffuse vers le port d'ecoute HELLO du plugin (127.0.0.1 : equivalent de la diffusion).</summary>
        public void SendHelloTo(int helloPort) { if (Silent) return; try { _sock.SendTo(HelloPacket(), new IPEndPoint(IPAddress.Loopback, helloPort)); } catch (Exception) { } }

        public void Dispose() { _stop = true; try { _sock.Close(); } catch (Exception) { } }
    }

    /// <summary>Transport "serie" en memoire : COBS + 0x00 des deux cotes, sans reseau.</summary>
    sealed class MemSerialTransport : ITransport
    {
        readonly FakeDevice _dev; readonly CobsStreamDecoder _toDev = new CobsStreamDecoder(), _fromDev = new CobsStreamDecoder();
        public int BytesToDevice; public bool Fail;
        public string Description { get { return "Serie (test)"; } }
        public bool IsSerial { get { return true; } }
        public event Action<RxPacket> Received;
        public event Action<string> Failed;
        public MemSerialTransport(FakeDevice dev)
        {
            _dev = dev;
            _fromDev.PacketDecoded += d => { var h = Received; if (h != null) h(new RxPacket { Data = d }); };
            _toDev.PacketDecoded += d => { foreach (var r in _dev.Handle(d)) { var framed = Cobs.EncodeFramed(r); _fromDev.Push(framed, 0, framed.Length); } };
        }
        public void Send(byte[] packet)
        {
            if (Fail) { var f = Failed; if (f != null) f("port ferme"); throw new InvalidOperationException("port ferme"); }
            var framed = Cobs.EncodeFramed(packet); BytesToDevice += framed.Length;
            _toDev.Push(framed, 0, framed.Length);
        }
        public void SendDiscover(byte[] packet) { Send(packet); }
        public void SetTarget(IPEndPoint t) { }
        public void Dispose() { }
    }
}
