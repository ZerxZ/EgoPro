using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>按文字和用途选择字体。映射只影响卡面，不改变可滚动的效果详情、输入法和系统正文。</summary>
internal sealed class CardSkinFonts(CardSkinAssets assets) : IDisposable
{
	private readonly Dictionary<string, FontFile?> _fonts = new();
	private readonly Dictionary<string, Task<FontFile?>> _pending = new();

	internal Font? Resolve(EgoFontRole role, ReadOnlySpan<char> text, Font? fallback)
	{
		if (!assets.Available || text.IsEmpty) return fallback;
		string? face = SelectFace(role, text);
		if (face is null) return fallback;
		if (!_fonts.TryGetValue(face, out var font))
		{
			if (_pending.ContainsKey(face)) return fallback;
			if (assets.Find($"font/{face}.woff2") is not { } path)
			{
				_fonts.Add(face, null);
				return fallback;
			}
			// 大字库的 WOFF2 解压和首次字形探测独立执行。完成后由画布在主线程换字。
			if (face is "ygo-sc" or "ygo-jp" or "ygo-tc" or "ygo-kr-name")
			{
				_pending[face] = Task.Run(() => Load(path));
				return fallback;
			}
			_fonts.Add(face, font = Load(path));
		}
		if (font is null) return fallback;
		// 让混排中的生僻汉字、圈号及全角标点使用同一个系统回退链。
		if (fallback is not null && font.Fallbacks.Count == 0) font.Fallbacks = [fallback];
		return font;
	}

	private string? SelectFace(EgoFontRole role, ReadOnlySpan<char> text)
	{
		if (role == EgoFontRole.Numeric) return "ygo-atk-def";
		if (role == EgoFontRole.Rating) return "ygo-link";
		if (role == EgoFontRole.Serial) return "ygo-password";

		if (text.ContainsAnyInRange('\u3040', '\u30ff')) return role == EgoFontRole.Heading ? "ygo-jp" : null;
		if (text.ContainsAnyInRange('\uac00', '\ud7af')) return role == EgoFontRole.Heading ? "ygo-kr-name" : null;
		if (text.ContainsAnyInRange('\u3400', '\u9fff'))
		{
			if (role != EgoFontRole.Heading) return null;
			string language = assets.Locale;
			if (language.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return "ygo-jp";
			return language is "zh-TW" or "zh-HK" or "zh-Hant" ? "ygo-tc" : "ygo-sc";
		}
		return role switch
		{
			EgoFontRole.Heading => "ygo-en-name",
			EgoFontRole.Subtitle => "ygo-en-race",
			EgoFontRole.Italic => "ygo-en-italic",
			EgoFontRole.Body => "ygo-en",
			_ => null
		};
	}

	private static FontFile? Load(string path)
	{
		byte[]? data = CardSkinImage.Read(path, 12 * 1024 * 1024);
		if (data is not { Length: >= 48 } || !data.AsSpan(0, 4).SequenceEqual("wOF2"u8)) return null;
		var font = new FontFile { Data = data };
		if (font.HasChar('0')) return font;
		font.Dispose();
		return null;
	}

	internal async Task PrepareForExportAsync(string? title)
	{
		if (string.IsNullOrEmpty(title)) return;
		_ = Resolve(EgoFontRole.Heading, title, null);
		if (_pending.Count == 0) return;
		await Task.WhenAll(_pending.Values);
		Pump();
	}

	internal bool Pump()
	{
		bool changed = false;
		foreach (var (name, task) in _pending)
		{
			if (!task.IsCompleted) continue;
			_pending.Remove(name);
			_fonts[name] = task.IsCompletedSuccessfully ? task.Result : null;
			changed = true;
		}
		return changed;
	}

	public void Dispose()
	{
		foreach (var font in _fonts.Values) font?.Dispose();
		foreach (var task in _pending.Values)
			_ = task.ContinueWith(done => done.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
		_fonts.Clear();
		_pending.Clear();
	}
}
