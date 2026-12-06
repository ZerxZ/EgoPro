using System.Runtime.CompilerServices;
using System.Text;

namespace EgoGui.Core;

/// <summary>
/// Per-frame flat character arena. Reset() is O(1) with 0 heap allocations in steady state.
/// </summary>
public sealed class FrameTextArena
{
    private char[] _buffer;
    private int _length;

    public FrameTextArena(int initialCapacity = 8192)
    {
        _buffer = new char[Math.Max(256, initialCapacity)];
    }

    public int UsedChars => _length;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset() => _length = 0;

    public EgoTextSlice Alloc(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
            return EgoTextSlice.Empty;

        EnsureCapacity(_length + text.Length);
        text.CopyTo(_buffer.AsSpan(_length));
        var slice = new EgoTextSlice(_length, text.Length);
        _length += text.Length;
        return slice;
    }

    public EgoTextSlice AllocUtf8(ReadOnlySpan<byte> utf8)
    {
        if (utf8.IsEmpty)
            return EgoTextSlice.Empty;

        var maxChars = Encoding.UTF8.GetMaxCharCount(utf8.Length);
        EnsureCapacity(_length + maxChars);
        var written = Encoding.UTF8.GetChars(utf8, _buffer.AsSpan(_length, maxChars));
        var slice = new EgoTextSlice(_length, written);
        _length += written;
        return slice;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> GetSpan(EgoTextSlice slice) =>
        slice.IsEmpty ? ReadOnlySpan<char>.Empty : _buffer.AsSpan(slice.Offset, slice.Length);

    internal int BeginAppend() => _length;

    internal void AppendRaw(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return;
        EnsureCapacity(_length + text.Length);
        text.CopyTo(_buffer.AsSpan(_length));
        _length += text.Length;
    }

    internal void AppendFormatted<T>(T value, ReadOnlySpan<char> format) where T : ISpanFormattable
    {
        EnsureCapacity(_length + 64);
        int written;
        while (!value.TryFormat(_buffer.AsSpan(_length), out written, format, null))
        {
            EnsureCapacity(_buffer.Length * 2);
        }
        _length += written;
    }

    internal EgoTextSlice EndAppend(int start) =>
        _length <= start ? EgoTextSlice.Empty : new EgoTextSlice(start, _length - start);

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length) return;
        var next = Math.Max(_buffer.Length * 2, required);
        Array.Resize(ref _buffer, next);
    }
}

/// <summary>
/// Zero-allocation interpolated string handler that formats directly into <see cref="FrameTextArena"/>.
/// </summary>
[InterpolatedStringHandler]
public ref struct EgoTextBuilder
{
    private readonly FrameTextArena _arena;
    private readonly int _start;

    public EgoTextBuilder(int literalLength, int formattedCount, FrameTextArena arena)
    {
        _arena = arena;
        _start = arena.BeginAppend();
    }

    public EgoTextBuilder(int literalLength, int formattedCount, EgoUi ui)
    {
        _arena = ui.TextArena;
        _start = _arena.BeginAppend();
    }

    public void AppendLiteral(string s) => _arena.AppendRaw(s.AsSpan());

    public void AppendFormatted(ReadOnlySpan<char> s) => _arena.AppendRaw(s);

    public void AppendFormatted(string? s)
    {
        if (!string.IsNullOrEmpty(s))
            _arena.AppendRaw(s.AsSpan());
    }

    public void AppendFormatted<T>(T value) where T : ISpanFormattable =>
        _arena.AppendFormatted(value, ReadOnlySpan<char>.Empty);

    public void AppendFormatted<T>(T value, string? format) where T : ISpanFormattable =>
        _arena.AppendFormatted(value, format is null ? ReadOnlySpan<char>.Empty : format.AsSpan());

    public void AppendFormatted<T>(T value, int alignment, string? format = null) where T : ISpanFormattable
    {
        var before = _arena.UsedChars;
        _arena.AppendFormatted(value, format is null ? ReadOnlySpan<char>.Empty : format.AsSpan());
        var written = _arena.UsedChars - before;
        var pad = Math.Abs(alignment) - written;
        if (pad > 0)
        {
            for (var i = 0; i < pad; i++)
                _arena.AppendRaw(" ");
        }
    }

    public readonly EgoTextSlice Finish() => _arena.EndAppend(_start);
}
