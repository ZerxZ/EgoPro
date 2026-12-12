using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>宽屏 2D 将完整卡面放在检视器上半部，下半部仍用共用的战术信息、素材和可滚动效果。</summary>
internal static class DuelFlatCard
{
	public static float Render(EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, CyberCardDetailPanel.Model m, float width, float height)
	{
		if (height < 620f || m.ArtTexId == 0) return 0f;
		// 大字号时完整卡面中的微缩文字会互相覆盖。改为原图，把空间让给下方可滚动的正文。
		bool largeText = s.UiFontScale >= 1.5f;
		float aspect = largeText ? Math.Clamp(m.ArtAspect, 0.6f, 1.5f) : CyberProceduralCardRenderer.StandardAspect;
		float available = height - (largeText ? 468f : 370f);
		float h = MathF.Min(MathF.Min(height * (largeText ? 0.34f : 0.48f), available), (width - 10f) / aspect);
		float w = MathF.Floor(h * aspect);
		using var wrap = ui.Row("flat_card_stage").Size(width, h + 12f).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgHeaderBar).Grad(ui, MainLobbyViews.Navy, 100f).Radius(6f);
		using var preview = ui.Div("flat_card_zoom").Size(w, h).Shrink(0f).Interactive()
			.Shadow(0f, 4f, 10f, MainLobbyViews.Shade);
		// 竖幅卡图和未知盖牌直接显示。不为未公开信息查询卡库。
		if (largeText || m.ArtAspect < 0.85f || m.CardCode <= 0)
			CardPreviewArt.Fit(ui, "flat_art", w, h, m.ArtTexId, m.ArtAspect, m.FoilRarity, CyberTokens.SilverBorder);
		else
		{
			var spec = new CyberProceduralCardRenderer.CardRenderSpec(
				m.CardCode, 0, m.Title, m.Description, m.CardType, m.Attribute,
				m.Race, m.Level, -1, -1, m.LinkMarker, m.LScale, m.RScale, 0,
				m.ArtTexId, m.ArtAspect, m.AtkDisplay, m.DefDisplay, m.FoilRarity);
			CyberProceduralCardRenderer.RenderInEgoGui(ui, "flat_card_face", w, h, in spec, host);
		}
		if (preview.Clicked() && m.CardCode > 0) s.CardDetailLightboxOpen = true;
		return h + 19f;
	}
}
