using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

internal static class DeckEditorLayout
{
	internal enum Mode { Full, Split, Stacked }

	// 选择布局只看安全区和字号。外接触屏、窗口缩放、旋转设备走同一套规则。
	public static Mode Choose(float width, float height, float scale)
	{
		bool large = scale > 1.5f;
		if (width < (large ? 1060f : 840f) || height < (large ? 620f : 428f) || height > width)
			return Mode.Stacked;
		return width >= (large ? 1680f : 1350f) && height >= (large ? 780f : 675f)
			? Mode.Full : Mode.Split;
	}
}

public static partial class DeckEditorViews
{
	private static void RenderSplitBody(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		const float gap = 8f;
		float catalog = Math.Clamp((width - gap) * 0.398f, 340f, 560f);
		using var row = ui.Row("dk_split").Size(width, height).Gap(gap).Align(EgoAlign.Stretch);
		RenderDesktopDeckPane(ui, host, s, cb, width - catalog - gap, height);
		if (s.IsChangeSideMode) RenderSideReferencePane(ui, host, s, cb, catalog, height);
		else RenderCatalogPane(ui, host, s, cb, catalog, height, isCompact: false);
	}
}
