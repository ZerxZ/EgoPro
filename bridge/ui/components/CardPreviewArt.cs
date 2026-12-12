using EgoGui.Core;
using CardSpec = EgoPro.GodotBridge.UI.CyberProceduralCardRenderer.CardRenderSpec;

namespace EgoPro.GodotBridge.UI;

/// <summary>原图等比居中，合成预览只取插图区域。由外层窗口负责裁剪。</summary>
internal static class CardPreviewArt
{
	public static void Fit(EgoUi ui, string id, float w, float h, ulong texture, float aspect,
		byte rarity, EgoColor tint, float tiltX = 0f, float tiltY = 0f)
	{
		if (!float.IsFinite(aspect) || aspect <= 0f) aspect = w / h;
		float width = MathF.Min(w, h * aspect);
		float height = width / aspect;
		using var box = ui.Div(id).Position(EgoPosition.Absolute)
			.Inset((h - height) / 2f, (w - width) / 2f).Size(width, height);
		ui.Image("original", texture).Size(width, height).Foil(rarity, tint, aspect >= 0.85f, tiltX, tiltY);
	}

	public static void Illustration(EgoUi ui, float w, float h, in CardSpec card, EgoColor tint, bool pendulum)
	{
		float aspect = float.IsFinite(card.ArtAspect) && card.ArtAspect > 0f ? card.ArtAspect : 1f;
		// 竖幅整卡先定位其中的插图，避免在新卡框中再套一层卡框。
		bool fullCard = aspect is >= 0.60f and < 0.82f;
		var (cropW, cropH, centerY) = fullCard
			? pendulum ? (0.84f, 0.42f, 0.396f) : (0.74f, 0.50f, 0.444f)
			: (1f, 1f, 0.5f);
		float height = MathF.Max(w / (aspect * cropW), h / cropH);
		float width = height * aspect;
		using var box = ui.Div("illustration").Position(EgoPosition.Absolute)
			.Inset(h / 2f - centerY * height, (w - width) / 2f).Size(width, height);
		ui.Image("art", card.ArtTextureId).Size(width, height)
			.Foil(card.FoilRarity, tint, !fullCard, card.FoilTiltX, card.FoilTiltY);
	}
}
