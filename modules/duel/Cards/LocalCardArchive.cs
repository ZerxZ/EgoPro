using System.Globalization;
using System.IO.Compression;
using static System.Buffers.Binary.BinaryPrimitives;

namespace EgoPro.Duel;

/// <summary>Android 的 pics.zip 只建一次索引，每次只读取指定卡号。调用方串行访问同一个流。</summary>
public sealed class LocalCardArchive : IDisposable
{
    private const long MaxArchiveBytes = 8L << 30;
    private const int MaxDirectoryBytes = 8 << 20;
    private const int MaxEntries = 60_000;
    private const int MaxImageBytes = 8 << 20;
    private readonly Stream _input;
    private readonly ZipArchive _archive;
    private readonly Dictionary<int, (ZipArchiveEntry Entry, int Priority)> _images = [];
    private bool _disposed;

    public LocalCardArchive(Stream input)
    {
        // ZipArchive 遇到不可定位的流会复制整包。先拒绝这类来源，在创建条目对象前限制目录。
        if (!input.CanRead || !input.CanSeek || input.Length is < 22 or > MaxArchiveBytes)
            throw new InvalidDataException("卡图包需要可定位的只读来源，大小不能超过 8 GiB");
        int count = CheckDirectory(input);
        _input = input;
        _archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        try
        {
            if (_archive.Entries.Count != count) throw new InvalidDataException("卡图包的目录数量不一致");
            foreach (var entry in _archive.Entries)
            {
                if (entry.IsEncrypted || entry.Length is < 24 or > MaxImageBytes ||
                    entry.CompressedLength is <= 0 or > MaxImageBytes + 65536) continue;
                if (!TryImage(entry.FullName, out int code, out int priority)) continue;
                if (!_images.TryGetValue(code, out var current) || priority < current.Priority)
                    _images[code] = (entry, priority);
            }
        }
        catch
        {
            _archive.Dispose();
            throw;
        }
    }

    // 仅接受根目录或一层 pics/，不规范化、拼接或提取包内路径。相同格式优先根目录。
    private static bool TryImage(ReadOnlySpan<char> name, out int code, out int priority)
    {
        code = 0;
        priority = 0;
        bool nested = name.StartsWith("pics/", StringComparison.OrdinalIgnoreCase);
        if (nested) name = name[5..];
        int dot = name.IndexOf('.');
        if (dot is < 1 or > 10 || name[..dot].ContainsAnyExceptInRange('0', '9') ||
            !int.TryParse(name[..dot], NumberStyles.None, CultureInfo.InvariantCulture, out code) || code <= 0)
            return false;
        var extension = name[dot..];
        if (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)) priority = 2;
        else if (extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)) priority = 4;
        else if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase)) return false;
        if (nested) priority++;
        return true;
    }

    public byte[]? Read(int code, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        token.ThrowIfCancellationRequested();
        if (!_images.TryGetValue(code, out var image)) return null;
        using var source = image.Entry.Open();
        var bytes = new byte[(int)image.Entry.Length];
        int offset = 0;
        while (offset < bytes.Length)
        {
            token.ThrowIfCancellationRequested();
            int n = source.Read(bytes, offset, Math.Min(65536, bytes.Length - offset));
            if (n == 0) throw new InvalidDataException("卡图数据不完整");
            offset += n;
        }
        token.ThrowIfCancellationRequested();
        if (source.ReadByte() != -1) throw new InvalidDataException("卡图超出声明长度");
        return bytes;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _images.Clear();
        _archive.Dispose();
        _input.Dispose();
    }

    // 预检单卷 ZIP 的末尾记录。目录必须恰好位于末尾记录之前，不能只信任声明的目录大小。
    internal static int CheckDirectory(Stream input)
    {
        Span<byte> end = stackalloc byte[22];
        long boundary = input.Length - end.Length;
        ReadAt(input, boundary, end);
        if (!end.StartsWith("PK\x05\x06"u8) || ReadUInt16LittleEndian(end[20..]) != 0)
        {
            // 只有带注释的 ZIP 才需回看至多 64 KiB。
            var tail = new byte[(int)Math.Min(input.Length, ushort.MaxValue + end.Length)];
            ReadAt(input, input.Length - tail.Length, tail);
            int pos = tail.AsSpan(0, tail.Length - 18).LastIndexOf("PK\x05\x06"u8);
            if (pos < 0 || pos + end.Length + ReadUInt16LittleEndian(tail.AsSpan(pos + 20)) != tail.Length)
                throw InvalidDirectory();
            tail.AsSpan(pos, end.Length).CopyTo(end);
            boundary = input.Length - tail.Length + pos;
        }
        long count = ReadUInt16LittleEndian(end[10..]);
        long size = ReadUInt32LittleEndian(end[12..]);
        long start = ReadUInt32LittleEndian(end[16..]);
        if (ReadUInt32LittleEndian(end[4..]) != 0 || ReadUInt16LittleEndian(end[8..]) != count)
            throw InvalidDirectory();
        if (start == uint.MaxValue || size == uint.MaxValue || count == ushort.MaxValue)
        {
            // 大于 4 GiB 的卡图包可用 ZIP64。仅访问定位器和固定头，不分配扩展区。
            Span<byte> locator = stackalloc byte[20];
            ReadAt(input, boundary - locator.Length, locator);
            long record = ReadInt64LittleEndian(locator[8..]);
            if (!locator.StartsWith("PK\x06\x07"u8) || ReadUInt32LittleEndian(locator[4..]) != 0 ||
                ReadUInt32LittleEndian(locator[16..]) != 1 || record > boundary - 76) throw InvalidDirectory();
            Span<byte> header = stackalloc byte[56];
            ReadAt(input, record, header);
            if (!header.StartsWith("PK\x06\x06"u8) || ReadInt64LittleEndian(header[4..]) != boundary - record - 32 ||
                ReadInt64LittleEndian(header[16..]) != 0 || ReadInt64LittleEndian(header[24..]) != ReadInt64LittleEndian(header[32..]))
                throw InvalidDirectory();
            boundary = record;
            count = ReadInt64LittleEndian(header[32..]);
            size = ReadInt64LittleEndian(header[40..]);
            start = ReadInt64LittleEndian(header[48..]);
        }
        if (count is < 0 or > MaxEntries || size < count * 46 || size > MaxDirectoryBytes ||
            start < 0 || start != boundary - size) throw InvalidDirectory();
        return (int)count;
    }

    private static void ReadAt(Stream input, long offset, Span<byte> bytes)
    {
        if (offset < 0) throw InvalidDirectory();
        input.Seek(offset, SeekOrigin.Begin);
        input.ReadExactly(bytes);
    }

    private static InvalidDataException InvalidDirectory() => new("卡图包目录无效或超出读取上限");
}
