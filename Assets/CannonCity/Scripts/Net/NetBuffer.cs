using System;
using System.Text;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Writes the net session's compact binary format (GDD: positions to the centimetre, angles in 16 bits). One
    /// writer is reused for every message; <see cref="Buffer"/> is valid until the next <see cref="Reset"/>.
    /// </summary>
    public sealed class NetWriter
    {
        private byte[] _buf = new byte[1024];
        private int _pos;

        public byte[] Buffer => _buf;
        public int Length => _pos;

        public NetWriter Reset(NetMsg type)
        {
            _pos = 0;
            Byte((byte)type);
            return this;
        }

        private void Room(int n)
        {
            if (_pos + n <= _buf.Length) return;
            Array.Resize(ref _buf, Mathf.Max(_buf.Length * 2, _pos + n));
        }

        public void Byte(byte v) { Room(1); _buf[_pos++] = v; }
        public void Bool(bool v) => Byte((byte)(v ? 1 : 0));
        public void SByte(sbyte v) => Byte((byte)v);

        public void UShort(ushort v)
        {
            Room(2);
            _buf[_pos++] = (byte)v;
            _buf[_pos++] = (byte)(v >> 8);
        }

        public void Short(short v) => UShort((ushort)v);

        public void UInt(uint v)
        {
            Room(4);
            _buf[_pos++] = (byte)v;
            _buf[_pos++] = (byte)(v >> 8);
            _buf[_pos++] = (byte)(v >> 16);
            _buf[_pos++] = (byte)(v >> 24);
        }

        public void ULong(ulong v)
        {
            UInt((uint)v);
            UInt((uint)(v >> 32));
        }

        public void Float(float v) => UInt(BitConverter.ToUInt32(BitConverter.GetBytes(v), 0));

        /// <summary>7 bits a byte, small numbers in one byte (ids, counts).</summary>
        public void VarUInt(uint v)
        {
            while (v >= 0x80)
            {
                Byte((byte)(v | 0x80));
                v >>= 7;
            }
            Byte((byte)v);
        }

        public void VarInt(int v) => VarUInt((uint)((v << 1) ^ (v >> 31)));

        public void String(string s)
        {
            s = s ?? "";
            byte[] b = Encoding.UTF8.GetBytes(s);
            int n = Mathf.Min(b.Length, 64);
            Byte((byte)n);
            Room(n);
            System.Buffer.BlockCopy(b, 0, _buf, _pos, n);
            _pos += n;
        }

        /// <summary>A position to the centimetre (±327 m covers Map 1, the pier and the cannon arcs).</summary>
        public void Pos(Vector3 p)
        {
            Short(Cm(p.x));
            Short(Cm(p.y));
            Short(Cm(p.z));
        }

        public void Angle(float degrees) => UShort((ushort)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) * (65536f / 360f)) & 0xFFFF));

        /// <summary>0..1 in one byte.</summary>
        public void Unit(float v) => Byte((byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255));

        private static short Cm(float m) => (short)Mathf.Clamp(Mathf.RoundToInt(m * 100f), short.MinValue, short.MaxValue);
    }

    /// <summary>Reads what <see cref="NetWriter"/> wrote. Reading past the end returns zeros and clears <see cref="Ok"/>.</summary>
    public struct NetReader
    {
        private readonly byte[] _buf;
        private int _pos;
        private readonly int _end;

        public NetReader(byte[] buf, int offset, int end)
        {
            _buf = buf;
            _pos = offset;
            _end = end;
            Ok = true;
        }

        public bool Ok { get; private set; }
        public int Remaining => _end - _pos;

        public byte Byte()
        {
            if (_pos >= _end) { Ok = false; return 0; }
            return _buf[_pos++];
        }

        public bool Bool() => Byte() != 0;
        public sbyte SByte() => (sbyte)Byte();
        public ushort UShort() => (ushort)(Byte() | (Byte() << 8));
        public short Short() => (short)UShort();
        public uint UInt() => (uint)(Byte() | (Byte() << 8) | (Byte() << 16) | (Byte() << 24));
        public ulong ULong() => UInt() | ((ulong)UInt() << 32);
        public float Float() => BitConverter.ToSingle(BitConverter.GetBytes(UInt()), 0);

        public uint VarUInt()
        {
            uint v = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = Byte();
                v |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
            }
            return v;
        }

        public int VarInt()
        {
            uint u = VarUInt();
            return (int)(u >> 1) ^ -(int)(u & 1);
        }

        public string String()
        {
            int n = Byte();
            if (_pos + n > _end) { Ok = false; return ""; }
            string s = Encoding.UTF8.GetString(_buf, _pos, n);
            _pos += n;
            return s;
        }

        public Vector3 Pos() => new Vector3(Short() * 0.01f, Short() * 0.01f, Short() * 0.01f);
        public float Angle() => UShort() * (360f / 65536f);
        public float Unit() => Byte() / 255f;
    }
}
