using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public static partial class DeckEditorModals
{
	private static void RenderDeckFilter(EgoUi ui, DeckBanlistBrowserState browser, float available, float height)
	{
		string label = (browser.InDeckOnly ? "✓ " : "") + ViewText.Get("deck_banlist.in_deck");
		float width = MathF.Min(available * 0.30f, MathF.Max(120f, ui.MeasureText(label, 13f, bold: true).X + 26f));
		var toggle = ui.Button("ban_deck", label).Size(width, height).Shrink(0f).Bold().FontSize(13f).Ellipsis(1)
			.Bg(browser.InDeckOnly ? CyberTokens.Accent : CyberTokens.BgBlackBtn)
			.Color(browser.InDeckOnly ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary)
			.Border(1.2f, browser.InDeckOnly ? CyberTokens.CyanRule : CyberTokens.SilverBorderDim)
			.Chamfer(7f, 7f, 7f, 7f);
		browser.DeckToggleBounds = ui.GetLastRect(ui.Arena.Get(toggle.NodeIndex).Id);
		if (toggle.Clicked()) browser.ToggleDeckFilter();
	}

	private static void RenderBanlistEntry(EgoUi ui, DeckEditorViews.Callbacks cb, BanlistCard card,
		bool selected, float width, float height, float badgeW)
	{
		float remaining = width - 20f - badgeW - 10f;
		if (remaining >= 200f)
		{
			float artH = MathF.Min(58f, height - 6f);
			float artW = artH / 1.44f;
			var data = cb.LookupCard(card.Code);
			ulong texture = data is null ? 0 : cb.RequestArtTexture(card.Code, data.Alias, data.Type, data.Attribute, false);
			DeckEditorViews.RenderArtCardBox(ui, "ban_art", artW, artH, texture,
				DuelHudPrompts.GetCardFrameBg(data?.Type ?? 0), DuelHudPrompts.GetCardFrameBorder(data?.Type ?? 0),
				-1, -1, -1);
			remaining -= artW + 10f;
		}

		bool showCopies = card.Copies > 0;
		string copies = showCopies ? ViewText.Format("deck_banlist.copies", ("count", card.Copies), ("limit", card.Limit)) : "";
		float copiesW = showCopies ? ui.MeasureText(copies, 13f, bold: true).X + 18f : 0f;
		bool separate = showCopies && remaining >= 126f + copiesW;
		float textW = MathF.Max(1f, remaining - (separate ? copiesW + 10f : 0f));
		using (ui.Column("ban_label").Width(textW).Gap(2f))
		{
			ui.Label("ban_name", card.Name ?? ViewText.Get("deck_banlist.unknown")).FontSize(15f).Bold()
				.Width(textW).Ellipsis(1).Color(selected ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary);
			string detail = showCopies && !separate ? $"{copies} · #{card.Code}" : $"#{card.Code}";
			ui.Label("ban_code", detail).Width(textW).Ellipsis(1).FontSize(12f)
				.Color(selected ? CyberTokens.TextOnAccent : CyberTokens.TextMuted);
		}
		if (separate)
		{
			EgoColor bg = card.ExceedsLimit ? CyberTokens.DangerBg : CyberTokens.BgBlackBtn;
			EgoColor fg = card.ExceedsLimit ? CyberTokens.Danger : CyberTokens.TextPrimary;
			using var usage = ui.Row("ban_usage").Size(copiesW, height - 22f).Align(EgoAlign.Center)
				.Justify(EgoJustify.Center).Bg(bg).Radius(5f);
			ui.Label("ban_copies", copies).FontSize(13f).Bold().Color(fg.EnsureReadableOn(bg, 4.5f));
		}
		EgoColor tint = card.Limit switch { 0 => CyberTokens.Danger, 1 => CyberTokens.Gold, _ => CyberTokens.CyanBright };
		using (ui.Row("ban_badge").Size(badgeW, height - 22f).Align(EgoAlign.Center).Justify(EgoJustify.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, tint).Radius(5f))
			ui.Label("ban_rule", BanlistGroup(card.Limit)).FontSize(13f).Bold()
				.Color(tint.EnsureReadableOn(CyberTokens.BgBlackBtn, 4.5f));
	}
}
