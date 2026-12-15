using System.Buffers.Binary;
using Godot;

namespace EgoPro.Game;

/// <summary>只在选定来源的图片目录内按卡号取图，视图拿不到磁盘路径。</summary>
internal static class LocalCardArt
{
    // 每个工作任务独占一张 CPU 图像，移交后仅主线程能创建纹理。
    public static Image? Decode(IReadOnlyList<string> folders, int id, bool compact, CancellationToken token,
        AndroidCardStorage? storage)
    {
        foreach (var path in folders)
        {
            if (token.IsCancellationRequested) return null;
            try
            {
                var image = storage == null
                    ? ReadFolder(new DirectoryInfo(path), id, compact, token)
                    : Pixels(storage.ReadArt(path, id, token), compact, token);
                if (image != null) return image;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                                       or NotSupportedException or OverflowException) { }
        }
        return null;
    }

    private static Image? ReadFolder(DirectoryInfo folder, int id, bool compact, CancellationToken token)
    {
        if (!Regular(folder)) return null;
        foreach (string extension in new[] { ".png", ".jpg" })
        {
            if (token.IsCancellationRequested) return null;
            var file = new FileInfo(Path.Combine(folder.FullName, id + extension));
            if (!file.Exists || (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0) continue;
            using var input = file.OpenRead();
            if (input.Length is < 24 or > 8 * 1024 * 1024) continue;
            byte[] bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            if (Pixels(bytes, compact, token) is { } pixels) return pixels;
        }
        return null;
    }

    private static Image? Pixels(byte[]? bytes, bool compact, CancellationToken token)
    {
        if (bytes is not { Length: >= 24 and <= 8 * 1024 * 1024 }) return null;
        bool png = bytes[0] == 137;
        if (!SafeSize(bytes, png) || token.IsCancellationRequested) return null;
        var pixels = new Image();
        try
        {
            if ((png ? pixels.LoadPngFromBuffer(bytes) : pixels.LoadJpgFromBuffer(bytes)) != Error.Ok) return null;
            if (token.IsCancellationRequested) return null;
            if (compact)
                while (Math.Max(pixels.GetWidth(), pixels.GetHeight()) > 384)
                    pixels.ShrinkX2();
            pixels.GenerateMipmaps();
            var result = pixels;
            pixels = null;
            return result;
        }
        finally { pixels?.Dispose(); }
    }

    private static bool Regular(DirectoryInfo directory) =>
        (directory.Parent == null || Regular(directory.Parent)) && directory.Exists &&
        (directory.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) == 0;

    // 在交给解码器分配像素之前检查 PNG IHDR 和 JPEG SOF。
    private static bool SafeSize(ReadOnlySpan<byte> bytes, bool png)
    {
        if (png)
            return bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                bytes[12..16].SequenceEqual("IHDR"u8) && bytes[^8..^4].SequenceEqual("IEND"u8) &&
                Fits(BinaryPrimitives.ReadInt32BigEndian(bytes[16..]), BinaryPrimitives.ReadInt32BigEndian(bytes[20..]));
        if (bytes[0] != 0xff || bytes[1] != 0xd8 || bytes[^2] != 0xff || bytes[^1] != 0xd9) return false;
        int pos = 2;
        while (pos + 9 <= bytes.Length && bytes[pos++] == 0xff)
        {
            byte marker = bytes[pos++];
            int length = BinaryPrimitives.ReadUInt16BigEndian(bytes[pos..]);
            if (length < 2 || pos + length > bytes.Length || marker == 0xda) break;
            if (marker is 0xc0 or 0xc1 or 0xc2)
                return length >= 8 && Fits(BinaryPrimitives.ReadUInt16BigEndian(bytes[(pos + 3)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(pos + 5)..]));
            pos += length;
        }
        return false;

        static bool Fits(int w, int h) => w is >= 16 and <= 4096 && h is >= 16 and <= 4096 && w * h <= 8_388_608;
    }
}
