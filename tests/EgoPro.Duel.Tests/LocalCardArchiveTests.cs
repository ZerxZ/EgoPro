using System.Buffers.Binary;
using System.IO.Compression;
using Xunit;

namespace EgoPro.Duel.Tests;

public sealed class LocalCardArchiveTests
{
    [Fact]
    public void ReadsOnlyRequestedImagesAndKeepsTheIndexAcrossCancellation()
    {
        byte[] selected = [.. Enumerable.Range(0, 24).Select(i => (byte)i)];
        using var input = Pack(("42.jpg", new byte[32]), ("pics/42.PNG", selected),
            ("pics/17.jpeg", new byte[29]), ("800.png", new byte[512 * 1024]));
        using (var archive = new LocalCardArchive(input))
        {
            Assert.Equal(selected, archive.Read(42, default));
            Assert.Throws<OperationCanceledException>(() => archive.Read(17, new CancellationToken(true)));
            Assert.Equal(29, archive.Read(17, default)!.Length);
            Assert.Equal(selected, archive.Read(42, default));
            Assert.True(input.BytesRead < 256 * 1024);
        }
        Assert.False(input.CanRead);
    }

    [Fact]
    public void OnlyIndexesDirectNumericImageNamesAndBoundedSizes()
    {
        byte[] data = new byte[40];
        using var input = Pack(("../1.png", data), ("pics/../2.jpg", data), (@"pics\3.jpg", data),
            ("/4.png", data), ("5.bpg", data), ("6.png.exe", data), ("pics/sub/7.jpg", data),
            ("+8.png", data), ("9.jpg", new byte[23]), ("10.png", data));
        // 伪造最后一张图的解压长度即可验证上限，无须生成大文件。
        var buffer = input.GetBuffer().AsSpan(0, (int)input.Length);
        int last = buffer.LastIndexOf("PK\x01\x02"u8);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[(last + 24)..], (8 << 20) + 1);
        using var archive = new LocalCardArchive(input);
        for (int id = 1; id <= 10; id++) Assert.Null(archive.Read(id, default));
    }

    [Fact]
    public void RejectsUnseekableOrExcessiveDirectoriesWithoutTakingOwnership()
    {
        using var input = Pack(("1.png", new byte[24]));
        input.Seekable = false;
        Assert.Throws<InvalidDataException>(() => new LocalCardArchive(input));
        Assert.Equal(0, input.BytesRead);
        input.Seekable = true;
        var end = input.GetBuffer().AsSpan((int)input.Length - 22);
        BinaryPrimitives.WriteUInt16LittleEndian(end[8..], 60_001);
        BinaryPrimitives.WriteUInt16LittleEndian(end[10..], 60_001);
        Assert.Throws<InvalidDataException>(() => new LocalCardArchive(input));
        Assert.Equal(22, input.BytesRead);
        Assert.True(input.CanRead);
    }

    private static Input Pack(params (string Name, byte[] Data)[] images)
    {
        var input = new Input();
        using var zip = new ZipArchive(input, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var (name, data) in images)
        {
            var level = data.Length > 1024 ? CompressionLevel.NoCompression : CompressionLevel.Fastest;
            using var file = zip.CreateEntry(name, level).Open();
            file.Write(data);
        }
        return input;
    }

    private sealed class Input : MemoryStream
    {
        public bool Seekable { get; set; } = true;
        public override bool CanSeek => Seekable && base.CanSeek;
        public int BytesRead { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            int previous = BytesRead;
            int n = base.Read(buffer);
            BytesRead = previous + n;
            return n;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = base.Read(buffer, offset, count);
            BytesRead += n;
            return n;
        }
    }
}
