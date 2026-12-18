using System.Buffers.Binary;

namespace EgoPro.Authoring;

/// <summary>仅校验静态容器、画布和帧头。跳过像素数据，避免工作台逐张解码整套立绘。</summary>
internal static class StaticWebP
{
    public static bool HasValidHeader(Stream stream)
    {
        Span<byte> riff = stackalloc byte[12];
        if (!Read(stream, riff) || !riff[..4].SequenceEqual("RIFF"u8) || !riff[8..].SequenceEqual("WEBP"u8)
            || BinaryPrimitives.ReadUInt32LittleEndian(riff[4..]) != stream.Length - 8)
            return false;

        Span<byte> chunk = stackalloc byte[8];
        Span<byte> header = stackalloc byte[10];
        (int Width, int Height)? canvas = null;
        bool frame = false;
        while (stream.Position < stream.Length)
        {
            if (!Read(stream, chunk)) return false;
            var tag = chunk[..4];
            long size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            long next = stream.Position + size + (size & 1);
            if (next > stream.Length) return false;

            if (tag.SequenceEqual("VP8X"u8))
            {
                if (stream.Position != 20 || size != 10 || !Read(stream, header) || (header[0] & 2) != 0)
                    return false;
                canvas = (1 + UInt24(header[4..]), 1 + UInt24(header[7..]));
            }
            else if (tag.SequenceEqual("VP8L"u8) || tag.SequenceEqual("VP8 "u8))
            {
                if (frame) return false;
                (int Width, int Height) dimensions;
                if (tag[3] == 'L')
                {
                    if (size <= 5 || !Read(stream, header[..5]) || header[0] != 0x2f) return false;
                    int bits = BinaryPrimitives.ReadInt32LittleEndian(header[1..]);
                    if ((bits >> 29) != 0) return false;
                    dimensions = (1 + (bits & 0x3fff), 1 + ((bits >> 14) & 0x3fff));
                }
                else
                {
                    if (size <= 10 || !Read(stream, header) || (header[0] & 1) != 0 ||
                        header[3..6] is not [0x9d, 0x01, 0x2a]) return false;
                    dimensions = (BinaryPrimitives.ReadUInt16LittleEndian(header[6..]) & 0x3fff,
                        BinaryPrimitives.ReadUInt16LittleEndian(header[8..]) & 0x3fff);
                }
                if (dimensions.Width == 0 || dimensions.Height == 0 || (canvas.HasValue && canvas.Value != dimensions))
                    return false;
                frame = true;
            }
            else if (canvas == null || tag.SequenceEqual("ANIM"u8) || tag.SequenceEqual("ANMF"u8))
                return false;

            stream.Position = next;
        }
        return frame;
    }

    private static bool Read(Stream stream, Span<byte> bytes) =>
        stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) == bytes.Length;

    private static int UInt24(ReadOnlySpan<byte> bytes) => bytes[0] | bytes[1] << 8 | bytes[2] << 16;
}
