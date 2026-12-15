using System;
using System.Collections.Generic;
using System.Text;

// Formats filaires du chantier 3 (au-dessus du socle `NetInput`/`NetSnapshot`, figé) :
//   Command  : 1 o indice de pilote + 4 o tick visé (int32 LE) + 5 o `NetInput` = 10 octets ;
//   Snapshot : 1 o indice de pilote + 66 o `NetSnapshot` = 67 octets ;
//   Control  : JSON UTF-8 (rare : lobby, lancement, remplacement) — voir `NetControl`.
namespace ChMickair.Sim
{
    public static class NetWire
    {
        public const int CommandSize = 1 + 4 + NetInput.EncodedSize;
        public const int SnapshotSize = 1 + NetSnapshot.EncodedSize;

        public static int EncodeCommand(byte[] buf, int pilot, long targetTick, in NetInput input)
        {
            buf[0] = (byte)pilot;
            int t = unchecked((int)targetTick);
            buf[1] = (byte)t; buf[2] = (byte)(t >> 8); buf[3] = (byte)(t >> 16); buf[4] = (byte)(t >> 24);
            var tmp = new byte[NetInput.EncodedSize];
            input.Encode(tmp);
            Buffer.BlockCopy(tmp, 0, buf, 5, NetInput.EncodedSize);
            return CommandSize;
        }

        public static bool DecodeCommand(byte[] data, out int pilot, out long targetTick, out NetInput input)
        {
            pilot = 0; targetTick = 0; input = default;
            if (data == null || data.Length < CommandSize) return false;
            pilot = data[0];
            targetTick = unchecked((int)(data[1] | data[2] << 8 | data[3] << 16 | data[4] << 24));
            var tmp = new byte[NetInput.EncodedSize];
            Buffer.BlockCopy(data, 5, tmp, 0, NetInput.EncodedSize);
            input = NetInput.Decode(tmp, NetInput.EncodedSize);
            return true;
        }

        public static int EncodeSnapshot(byte[] buf, int pilot, in NetSnapshot snap)
        {
            buf[0] = (byte)pilot;
            var tmp = new byte[NetSnapshot.EncodedSize];
            snap.Encode(tmp);
            Buffer.BlockCopy(tmp, 0, buf, 1, NetSnapshot.EncodedSize);
            return SnapshotSize;
        }

        public static bool DecodeSnapshot(byte[] data, out int pilot, out NetSnapshot snap)
        {
            pilot = 0; snap = default;
            if (data == null || data.Length < SnapshotSize) return false;
            pilot = data[0];
            var tmp = new byte[NetSnapshot.EncodedSize];
            Buffer.BlockCopy(data, 1, tmp, 0, NetSnapshot.EncodedSize);
            snap = NetSnapshot.Decode(tmp, NetSnapshot.EncodedSize);
            return true;
        }

        public static string ToHex(byte[] b, int count)
        {
            var sb = new StringBuilder(count * 2);
            for (int i = 0; i < count; i++) sb.Append(b[i].ToString("x2"));
            return sb.ToString();
        }

        public static byte[] FromHex(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length % 2 != 0) return new byte[0];
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++)
            {
                try { b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16); }
                catch (FormatException) { return new byte[0]; }
            }
            return b;
        }
    }

    /// <summary>Messages du canal Control : un dictionnaire JSON dont « t » est le type.</summary>
    public static class NetControl
    {
        public static byte[] Pack(Dictionary<string, object> msg) => Encoding.UTF8.GetBytes(JsonWriter.Write(msg));

        public static Dictionary<string, object> Unpack(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try { return MiniJson.Parse(Encoding.UTF8.GetString(data)) as Dictionary<string, object>; }
            catch (Exception) { return null; }   // paquet corrompu : ignoré
        }

        public static Dictionary<string, object> Msg(string type) => new Dictionary<string, object> { { "t", type } };
    }
}
