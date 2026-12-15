using EgoPro.Duel;
using Godot;
using Saf = Godot.FileAccess;

namespace EgoPro.Game;

/// <summary>Android SAF 颁发的地址仅交给 Godot。只读指定文档和树内约定位置，不反推磁盘路径。</summary>
internal sealed class AndroidCardStorage : IDisposable
{
    private readonly Dictionary<string, LocalCardArchive?> _archives = [];
    private int _owners = 1;

    // 仅在保存设置后、主线程调用。移除授权和临时停用分开处理。
    public static void Remember(IEnumerable<string> selected, IEnumerable<string> removed)
    {
        if (!Engine.HasSingleton("AndroidRuntime")) return;
        var runtime = Engine.GetSingleton("AndroidRuntime");
        foreach (var uri in selected)
            if (uri != "") runtime.Call("updatePersistableUriPermission", uri, true);
        foreach (var uri in removed)
            if (uri != "") runtime.Call("updatePersistableUriPermission", uri, false);
    }

    public static byte[] ReadDatabase(string uri, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (uri.EndsWith("#cards.cdb", StringComparison.Ordinal) &&
            (Saf.FileExists(uri + "-wal") || Saf.FileExists(uri + "-journal")))
            throw new InvalidDataException("请关闭写入卡库的程序");
        var data = ReadFile(uri, 64 << 20);
        token.ThrowIfCancellationRequested();
        return data ?? throw new InvalidDataException("无法打开授权的卡库");
    }

    private static byte[]? ReadFile(string uri, int maximum)
    {
        using var file = Saf.Open(uri, Saf.ModeFlags.Read);
        if (file == null) return null;
        ulong length = file.GetLength();
        if (length < 24 || length > (ulong)maximum) return null;
        var bytes = file.GetBuffer((long)length);
        return (ulong)bytes.Length == length ? bytes : null;
    }

    public byte[]? ReadArt(string path, int id, CancellationToken token)
    {
        if (!path.EndsWith("#pics.zip", StringComparison.Ordinal))
            return ReadFile(path + "/" + id + ".png", 8 << 20) ?? ReadFile(path + "/" + id + ".jpg", 8 << 20);
        // 同一挂载期复用目录索引。只在后台串行访问 ZIP，避免两个读者同时移动文件指针。
        lock (_archives)
        {
            if (token.IsCancellationRequested) return null;
            if (!_archives.TryGetValue(path, out var archive))
            {
                _archives[path] = null;
                var file = Saf.Open(path, Saf.ModeFlags.Read);
                if (file == null) return null;
                var stream = new BufferedStream(new DocumentStream(file), 64 * 1024);
                try { _archives[path] = archive = new LocalCardArchive(stream); }
                catch { stream.Dispose(); throw; }
            }
            return archive?.Read(id, token);
        }
    }

    // 换库不阻塞主线程，最后一项后台解码完成后才释放旧图库。
    public AndroidCardStorage Retain()
    {
        Interlocked.Increment(ref _owners);
        return this;
    }

    public void Dispose()
    {
        if (Interlocked.Decrement(ref _owners) != 0) return;
        foreach (var archive in _archives.Values) archive?.Dispose();
    }

    private sealed class DocumentStream(Saf file) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length { get; } = checked((long)file.GetLength());
        public override long Position
        {
            get => (long)file.GetPosition();
            set => Seek(value, SeekOrigin.Begin);
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long pos = checked(offset + (origin switch
            {
                SeekOrigin.Begin => 0, SeekOrigin.Current => Position, SeekOrigin.End => Length,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            }));
            if (pos < 0 || pos > Length) throw new IOException("卡图包偏移无效");
            file.Seek((ulong)pos);
            if (Position != pos) throw new IOException("无法定位卡图包");
            return pos;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            long size = Math.Min(buffer.Length, Length - Position);
            if (size <= 0) return 0;
            var bytes = file.GetBuffer(size);
            bytes.AsSpan().CopyTo(buffer);
            return bytes.Length;
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) file.Dispose();
            base.Dispose(disposing);
        }
    }
}
