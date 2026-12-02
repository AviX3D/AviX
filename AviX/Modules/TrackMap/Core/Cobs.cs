using System;
using System.Collections.Generic;

namespace Avix.TrackMap.Core
{
    /// <summary>
    /// COBS (Consistent Overhead Byte Stuffing, Cheshire &amp; Baker), implementation de reference de Wikipedia.
    /// Remarque : certaines bibliotheques (ex. PacketSerial) ajoutent un code 0x01 apres un bloc plein de 254 octets en fin
    /// de donnees ; tout decodeur COBS standard accepte les deux formes (le decodeur ci-dessous aussi).
    /// </summary>
    public static class Cobs
    {
        public static byte[] Encode(byte[] input) { return Encode(input, 0, input.Length); }

        public static byte[] Encode(byte[] input, int offset, int length)
        {
            // Algorithme de reference (Wikipedia, StuffData) : pas de code 0x01 final apres un bloc plein de 254 octets en fin de donnees.
            var o = new List<byte>(length + length / 254 + 2);
            int codeIndex = 0;
            o.Add(0);
            byte code = 1;
            int i = 0;
            while (i < length)
            {
                if (code != 0xFF)
                {
                    byte b = input[offset + i++];
                    if (b != 0) { o.Add(b); code++; continue; }
                }
                o[codeIndex] = code;
                codeIndex = o.Count; o.Add(0); code = 1;
            }
            o[codeIndex] = code;
            return o.ToArray();
        }

        /// <summary>Encode puis ajoute l'octet delimiteur 0x00 (forme envoyee sur le port serie).</summary>
        public static byte[] EncodeFramed(byte[] input)
        {
            byte[] e = Encode(input, 0, input.Length);
            var r = new byte[e.Length + 1];
            Array.Copy(e, r, e.Length);
            return r;
        }

        /// <summary>Decode un bloc COBS (sans le 0x00 final). Renvoie false si le bloc est invalide.</summary>
        public static bool TryDecode(byte[] enc, int offset, int length, out byte[] data)
        {
            data = null;
            var o = new List<byte>(length);
            int i = 0;
            while (i < length)
            {
                int code = enc[offset + i];
                if (code == 0) return false;
                i++;
                int n = code - 1;
                if (i + n > length) return false;
                for (int k = 0; k < n; k++)
                {
                    byte b = enc[offset + i + k];
                    if (b == 0) return false;
                    o.Add(b);
                }
                i += n;
                if (code < 0xFF && i < length) o.Add(0);
            }
            data = o.ToArray();
            return true;
        }

        public static bool TryDecode(byte[] enc, out byte[] data) { return TryDecode(enc, 0, enc.Length, out data); }
    }

    /// <summary>Decodeur de flux serie : accumule les octets jusqu'a 0x00 puis decode le bloc COBS. Tolere le bruit (logs texte...).</summary>
    public sealed class CobsStreamDecoder
    {
        public const int MaxBlock = 1100;
        readonly byte[] _buf = new byte[MaxBlock + 8];
        int _n;
        bool _overflow;
        public int BadBlocks { get; private set; }

        public event Action<byte[]> PacketDecoded;

        public void Push(byte[] data, int offset, int count)
        {
            for (int i = 0; i < count; i++) Push(data[offset + i]);
        }

        public void Push(byte b)
        {
            if (b == 0)
            {
                if (_n > 0 && !_overflow)
                {
                    byte[] d;
                    if (Cobs.TryDecode(_buf, 0, _n, out d)) { var h = PacketDecoded; if (h != null) h(d); }
                    else BadBlocks++;
                }
                else if (_overflow) BadBlocks++;
                _n = 0; _overflow = false;
                return;
            }
            if (_n >= MaxBlock) { _overflow = true; return; }
            _buf[_n++] = b;
        }
    }
}
