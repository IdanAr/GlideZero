using System;

namespace Hoverboard.Simulation
{
    /// <summary>FNV-1a 64-bit hash of simulation state. Values are hashed little-endian, in the order added.</summary>
    public struct StateHash
    {
        const ulong OffsetBasis = 14695981039346656037UL;
        const ulong Prime = 1099511628211UL;

        // Stored XOR the offset basis, so that default(StateHash) starts at the basis.
        ulong _stored;

        public ulong Value => _stored ^ OffsetBasis;

        public void Add(float v) => Add(BitConverter.SingleToInt32Bits(v));

        public void Add(int v) => Add(unchecked((uint)v));

        public void Add(uint v)
        {
            AddByte((byte)v);
            AddByte((byte)(v >> 8));
            AddByte((byte)(v >> 16));
            AddByte((byte)(v >> 24));
        }

        public void Add(bool v) => AddByte(v ? (byte)1 : (byte)0);

        void AddByte(byte b)
        {
            var hash = unchecked((Value ^ b) * Prime);
            _stored = hash ^ OffsetBasis;
        }
    }
}
