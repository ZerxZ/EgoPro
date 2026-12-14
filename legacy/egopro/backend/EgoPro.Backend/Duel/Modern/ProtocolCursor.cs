using System.Buffers.Binary;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>一个已去掉长度前缀的核心消息。经典消息的各字段只会缩短或保持原宽度。</summary>
internal ref struct ProtocolCursor(ReadOnlySpan<byte> message)
{
    private ReadOnlySpan<byte> _remaining = message;
    private readonly byte[] _buffer = new byte[message.Length];
    private int _written;

    public readonly int Remaining => _remaining.Length;

    public ReadOnlySpan<byte> Take(int length)
    {
        if (length > _remaining.Length)
            throw new InvalidDataException($"OCG message {_buffer[0]} of {_buffer.Length} bytes is truncated at field of size {length}.");
        var field = _remaining[..length];
        _remaining = _remaining[length..];
        return field;
    }

    public byte Byte() => Take(1)[0];
    public uint UInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
    public ulong UInt64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

    public void Write(byte value) => _buffer[_written++] = value;

    public void WriteUInt32(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_written), value);
        _written += 4;
    }

    public void Copy(int length)
    {
        Take(length).CopyTo(_buffer.AsSpan(_written));
        _written += length;
    }

    // 数量、序号不能直接截断，回绕后会指向另一张卡或让后续消息错位。
    public byte Narrow()
    {
        uint value = UInt32();
        return value <= byte.MaxValue ? (byte)value
            : throw new InvalidDataException($"OCG message {_buffer[0]} field at offset {_buffer.Length - Remaining - 4} of {_buffer.Length}: {value} exceeds classic byte width.");
    }

    public byte Count()
    {
        byte count = Narrow();
        Write(count);
        return count;
    }

    public readonly byte[] Finish()
    {
        if (Remaining != 0)
            throw new InvalidDataException($"OCG message {_buffer[0]} has {Remaining} unexpected trailing bytes.");
        return _written == _buffer.Length ? _buffer : _buffer[.._written];
    }
}
