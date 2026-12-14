using System.Buffers.Binary;

namespace EgoPro.Backend.Duel.Modern;

internal static partial class ModernQueries
{
    private static byte Narrow(uint value) => value <= byte.MaxValue ? (byte)value
        : throw new InvalidDataException($"OCG query value {value} exceeds classic byte width.");

    private static uint PackLocation(uint team, uint location, uint sequence, uint position) =>
        Narrow(team) | ((uint)Narrow(location) << 8) | ((uint)Narrow(sequence) << 16) | ((uint)Narrow(position) << 24);

    private ref struct QueryInput(ReadOnlySpan<byte> data)
    {
        public ReadOnlySpan<byte> Remaining { get; private set; } = data;

        public ReadOnlySpan<byte> Take(int length)
        {
            if ((uint)length > (uint)Remaining.Length) throw new InvalidDataException("Truncated OCG query.");
            var slice = Remaining[..length];
            Remaining = Remaining[length..];
            return slice;
        }

        public byte Byte() => Take(1)[0];
        public ushort Short() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        public uint Word() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        public ulong Long() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));
        public uint Location() => PackLocation(Byte(), Byte(), Word(), Word());
        public void RequireEnd()
        {
            if (!Remaining.IsEmpty) throw new InvalidDataException("Trailing data in OCG query.");
        }
    }

    private ref struct ClassicBuffer(Span<byte> destination)
    {
        private readonly Span<byte> _buffer = destination;
        public int Length { get; private set; }
        public void SetWord(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(_buffer[at..], value);
        public void Word(uint value)
        {
            SetWord(Length, value);
            Length += sizeof(uint);
        }

        public void Byte(byte value)
        {
            if (Length >= _buffer.Length) throw new ArgumentException("Query destination too small.", nameof(destination));
            _buffer[Length++] = value;
        }

        public void Bytes(scoped ReadOnlySpan<byte> bytes)
        {
            bytes.CopyTo(_buffer[Length..]);
            Length += bytes.Length;
        }
    }
}
