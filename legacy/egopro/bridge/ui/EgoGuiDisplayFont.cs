using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>短拉丁标题和数字专用。排版及绘制共用此选择，中文、日文或缺失资源沿用宿主粗体。</summary>
internal static class EgoGuiDisplayFont
{
	private const string FontPath = "res://assets/fonts/TitilliumWeb-Bold.ttf";
	private static readonly Lazy<FontFile?> Typeface = new(() =>
		ResourceLoader.Exists(FontPath) ? ResourceLoader.Load<FontFile>(FontPath) : null);

	internal static Font? Resolve(ReadOnlySpan<char> text, Font? fallback) =>
		text.ContainsAnyExceptInRange(' ', '~') ? fallback : Typeface.Value ?? fallback;
}
