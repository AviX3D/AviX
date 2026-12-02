namespace Avix.TrackMap.Core
{
    /// <summary>CRC-16/CCITT-FALSE : poly 0x1021, init 0xFFFF, sans reflexion, xorout 0. Vecteur : "123456789" -> 0x29B1.</summary>
    public static class Crc16
    {
        public const ushort Init = 0xFFFF;

        public static ushort Ccitt(byte[] data, int offset, int length)
        {
            return Update(Init, data, offset, length);
        }

        public static ushort Ccitt(byte[] data) { return Ccitt(data, 0, data.Length); }

        public static ushort Update(ushort crc, byte[] data, int offset, int length)
        {
            for (int i = 0; i < length; i++)
            {
                crc ^= (ushort)(data[offset + i] << 8);
                for (int b = 0; b < 8; b++)
                    crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
            }
            return crc;
        }
    }
}
