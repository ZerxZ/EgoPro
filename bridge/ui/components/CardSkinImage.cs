using Godot;
using System.Buffers.Binary;

namespace EgoPro.GodotBridge.UI;

internal static class CardSkinImage
{
	// 上限按单个图层计算。槽位仅用于屏幕预览，不保留超大原图。
	internal static Image? Load(string path)
	{
		byte[]? data = Read(path, 16 * 1024 * 1024);
		if (data is not { Length: >= 24 } || data[0] != 0x89 || !data.AsSpan(1, 7).SequenceEqual("PNG\r\n\u001a\n"u8)) return null;
		int width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16));
		int height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20));
		if (width is < 1 or > 4096 || height is < 1 or > 4096 || width * height > 12_000_000) return null;
		var image = new Image();
		if (image.LoadPngFromBuffer(data) != Error.Ok || image.IsEmpty())
		{
			image.Dispose();
			return null;
		}
		float ratio = 1024f / Math.Max(width, height);
		if (ratio < 1)
			image.Resize(Math.Max(1, (int)(width * ratio)), Math.Max(1, (int)(height * ratio)), Image.Interpolation.Bilinear);
		return image;
	}

	internal static byte[]? Read(string path, int limit)
	{
		try
		{
			if (path.StartsWith("res://", StringComparison.Ordinal))
			{
				using var resource = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
				if (resource is null || resource.GetLength() < 1 || resource.GetLength() > (ulong)limit) return null;
				return resource.GetBuffer((long)resource.GetLength());
			}
			using var stream = File.OpenRead(path);
			if (stream.Length < 1 || stream.Length > limit) return null;
			byte[] data = new byte[stream.Length];
			stream.ReadExactly(data);
			return data;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
	}
}
