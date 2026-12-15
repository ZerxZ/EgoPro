namespace EgoPro.Profiles;

public readonly record struct LocalArtWindow(float X, float Y, float Width, float Height)
{
    internal bool TryNormalize(out LocalArtWindow result)
    {
        const float epsilon = 1e-5f;
        result = default;
        if (!(X >= -epsilon && Y >= -epsilon && Width >= .1f && Height >= .1f &&
              X + Width <= 1 + epsilon && Y + Height <= 1 + epsilon)) return false;

        float width = Math.Min(1, Width), height = Math.Min(1, Height);
        result = new(Math.Clamp(X, 0, 1 - width), Math.Clamp(Y, 0, 1 - height), width, height);
        return true;
    }
}

/// <summary>仅记录卡号和手动取景。整图是有效设置，移除设置才恢复自动取景。</summary>
public static class LocalArtWindows
{
    private const int Maximum = 32768;
    private static ReadOnlySpan<byte> Header => "ART1"u8;

    public static IReadOnlyDictionary<int, LocalArtWindow> Read(string directory)
    {
        try { return Load(PreferenceFile(directory)); }
        catch (Exception ex) when (Unavailable(ex)) { return new Dictionary<int, LocalArtWindow>(); }
    }

    public static bool TrySave(string directory, int code, LocalArtWindow region)
    {
        if (code <= 0) return false;
        try
        {
            var file = PreferenceFile(directory);
            var windows = Load(file);
            if (region == default)
            {
                if (!windows.Remove(code)) return true;
            }
            else if (region.TryNormalize(out var normalized)) windows[code] = normalized;
            else return false;
            if (windows.Count > Maximum) return false;

            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            writer.Write(Header);
            writer.Write(windows.Count);
            foreach (var (id, rect) in windows)
            {
                writer.Write(id);
                writer.Write(rect.X);
                writer.Write(rect.Y);
                writer.Write(rect.Width);
                writer.Write(rect.Height);
            }
            file.Directory!.Create();
            AtomicFile.Write(file.FullName, bytes.ToArray(), replace: file.Exists);
            return true;
        }
        catch (Exception ex) when (Unavailable(ex)) { return false; }
    }

    private static FileInfo PreferenceFile(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var file = new FileInfo(Path.Combine(directory, "local-art-windows.prefs"));
        if (file.Directory!.LinkTarget != null || file.LinkTarget != null)
            throw new InvalidDataException("不能通过链接访问取景偏好");
        return file;
    }

    private static Dictionary<int, LocalArtWindow> Load(FileInfo file)
    {
        if (!file.Exists) return [];
        using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        using var reader = new BinaryReader(stream);
        if (!reader.ReadBytes(Header.Length).AsSpan().SequenceEqual(Header))
            throw new InvalidDataException("取景偏好格式无效");
        int count = reader.ReadInt32();
        if (count is < 0 or > Maximum || stream.Length - stream.Position != count * (sizeof(int) + 4 * sizeof(float)))
            throw new InvalidDataException("取景偏好长度无效");
        var windows = new Dictionary<int, LocalArtWindow>(count);
        for (int i = 0; i < count; i++)
        {
            int code = reader.ReadInt32();
            var region = new LocalArtWindow(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (code <= 0 || !region.TryNormalize(out var normalized) || !windows.TryAdd(code, normalized))
                throw new InvalidDataException("卡号或取景范围无效");
        }
        return windows;
    }

    private static bool Unavailable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException;
}
