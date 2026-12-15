using System.Buffers.Binary;
using Godot;

namespace EgoPro.Game;

/// <summary>只在选定来源的图片目录内按卡号取图，视图拿不到磁盘路径。</summary>
internal static class LocalCardArt
{
    private const int DesktopPixels = 8_388_608;
    private const int AndroidPixels = 4_194_304;
    private const int DesktopThumbnail = 384;
    private const int AndroidThumbnail = 256;
    private const int AndroidDetail = 1536;
    private static readonly string[] Extensions = [".png", ".jpg"];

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
                    : ReadDocument(storage, path, id, compact, token);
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
        foreach (string extension in Extensions)
        {
            if (token.IsCancellationRequested) return null;
            var file = new FileInfo(Path.Combine(folder.FullName, id + extension));
            if (!file.Exists || (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0) continue;
            using var input = file.OpenRead();
            if (input.Length is < 24 or > 8 * 1024 * 1024) continue;
            byte[] bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            if (Pixels(bytes, DesktopPixels, compact ? DesktopThumbnail : 4096, token) is { } pixels) return pixels;
        }
        return null;
    }

    private static Image? ReadDocument(AndroidCardStorage storage, string path, int id, bool compact, CancellationToken token)
    {
        int edge = compact ? AndroidThumbnail : AndroidDetail;
        if (path.EndsWith("#pics.zip", StringComparison.Ordinal))
            return Pixels(storage.ReadArchive(path, id, token), AndroidPixels, edge, token);
        // 高分辨率 PNG 超出解码预算时仍可使用同目录的 JPEG。
        foreach (string extension in Extensions)
        {
            if (token.IsCancellationRequested) return null;
            var bytes = AndroidCardStorage.ReadPicture(path, id, extension);
            if (Pixels(bytes, AndroidPixels, edge, token) is { } pixels) return pixels;
        }
        return null;
    }

    private static Image? Pixels(byte[]? bytes, int maxPixels, int maxEdge, CancellationToken token)
    {
        if (bytes is not { Length: >= 24 and <= 8 * 1024 * 1024 }) return null;
        bool png = bytes[0] == 137;
        if (!SafeSize(bytes, png, maxPixels) || token.IsCancellationRequested) return null;
        var pixels = new Image();
        try
        {
            if ((png ? pixels.LoadPngFromBuffer(bytes) : pixels.LoadJpgFromBuffer(bytes)) != Error.Ok) return null;
            if (token.IsCancellationRequested || !Fits(pixels.GetWidth(), pixels.GetHeight(), maxPixels)) return null;
            // 先按 2 倍收缩，再对非整倍尺寸等比缩放，避免略超上限的图直接损失一半分辨率。
            while (Math.Max(pixels.GetWidth(), pixels.GetHeight()) >= maxEdge * 2)
            {
                pixels.ShrinkX2();
                if (token.IsCancellationRequested) return null;
            }
            int width = pixels.GetWidth(), height = pixels.GetHeight();
            double ratio = (double)maxEdge / Math.Max(width, height);
            if (ratio < 1)
                pixels.Resize(Math.Max(1, (int)Math.Round(width * ratio)), Math.Max(1, (int)Math.Round(height * ratio)),
                    Image.Interpolation.Bilinear);
            if (token.IsCancellationRequested || pixels.GenerateMipmaps() != Error.Ok) return null;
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
    private static bool SafeSize(ReadOnlySpan<byte> bytes, bool png, int maxPixels)
    {
        if (png)
            return bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                bytes[12..16].SequenceEqual("IHDR"u8) && bytes[^8..^4].SequenceEqual("IEND"u8) &&
                Fits(BinaryPrimitives.ReadInt32BigEndian(bytes[16..]), BinaryPrimitives.ReadInt32BigEndian(bytes[20..]), maxPixels);
        if (bytes[0] != 0xff || bytes[1] != 0xd8 || bytes[^2] != 0xff || bytes[^1] != 0xd9) return false;
        int pos = 2;
        while (pos + 9 <= bytes.Length && bytes[pos++] == 0xff)
        {
            byte marker = bytes[pos++];
            int length = BinaryPrimitives.ReadUInt16BigEndian(bytes[pos..]);
            if (length < 2 || pos + length > bytes.Length || marker == 0xda) break;
            if (marker is 0xc0 or 0xc1 or 0xc2)
                return length >= 8 && Fits(BinaryPrimitives.ReadUInt16BigEndian(bytes[(pos + 3)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(pos + 5)..]), maxPixels);
            pos += length;
        }
        return false;
    }

    private static bool Fits(int w, int h, int maxPixels) =>
        w is >= 16 and <= 4096 && h is >= 16 and <= 4096 && w * h <= maxPixels;
}
