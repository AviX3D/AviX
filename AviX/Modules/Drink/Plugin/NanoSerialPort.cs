// Port serie reel pour NanoFlasher (System.IO.Ports).
using System;
using System.IO;
using System.IO.Ports;
using Avix.Drink.Core;

namespace Avix.Drink
{
    internal sealed class NanoSerialPort : INanoPort
    {
        readonly SerialPort _p;

        public NanoSerialPort(string dev, int baud)
        {
            _p = new SerialPort(dev, baud, Parity.None, 8, StopBits.One) { DtrEnable = false, RtsEnable = false, WriteTimeout = 2000 };
            try
            {
                _p.Open();
                GC.SuppressFinalize(_p.BaseStream);        // cable arrache : le finaliseur de SerialStream leverait une exception fatale pour SimHub
            }
            catch (Exception) { _p.Dispose(); throw; }
        }

        public void SetDtrRts(bool on) { _p.DtrEnable = on; _p.RtsEnable = on; }
        public void DiscardInput() { _p.DiscardInBuffer(); }

        public void Write(byte[] data)
        {
            try { _p.Write(data, 0, data.Length); }
            catch (TimeoutException) { throw new IOException("écriture bloquée"); }
        }

        public int Read(byte[] buffer, int offset, int count, int timeoutMs)
        {
            _p.ReadTimeout = Math.Max(1, timeoutMs);
            try { return _p.Read(buffer, offset, count); }
            catch (TimeoutException) { return 0; }
        }

        public void Dispose() { _p.Close(); }
    }
}
