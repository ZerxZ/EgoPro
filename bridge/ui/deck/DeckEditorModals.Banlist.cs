using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public static partial class DeckEditorModals
{
	private static void RenderBanlistBrowser(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState editor,
		DeckEditorViews.Callbacks cb, DeckBanlistBrowserState browser)
	{
		browser.Refresh(editor);
		var vp = ui.Input.ViewportSize;
		float areaW = vp.X - editor.SafeLeft - editor.SafeRight;
		float areaH = vp.Y - editor.SafeTop - editor.SafeBottom;
		float w = MathF.Min(1140f, areaW - 20f);
		float h = MathF.Min(798f, areaH - 20f);
		float x = editor.SafeLeft + (areaW - w) / 2f;
		float y = editor.SafeTop + (areaH - h) / 2f;
		float headerH = MathF.Max(56f, ui.MeasureText("M", 16f, bold: true).Y + 18f);
		float innerW = w - 24f, innerH = h - headerH - 24f;
		bool split = innerW >= 760f;
		if (split) browser.DetailOnly = false;

		using (ui.Div("dd_ban_bg").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vp.X, vp.Y)
			.Bg(CyberTokens.BackdropDim).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, w, h).Contains(host.PointerPosCanvas))
				editor.BanlistDropdownOpen = false;
		}
		using var panel = ui.Column("dd_ban_pop").Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).ZIndex(80)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.CyanRule).Chamfer(12f, 12f, 12f, 12f).CapturePointer();
		using (ui.Row("ban_header").Size(w, headerH).Pad(0f, 12f).Gap(8f).Shrink(0f)
			.Bg(CyberTokens.BgHeaderBar).Align(EgoAlign.Center))
		{
			if (split)
			{
				using var ribbon = CyberPrimitives.SectionRibbon(ui, "ban_ribbon", headerH - 10f).Pad(0f, 26f, 0f, 18f);
				ui.Label("ban_title", ViewText.Get("deck_banlist.title")).FontSize(16f).Bold().Color(EgoColor.White);
			}
			ui.Label("ban_current", browser.Table?.Name ?? ViewText.Get("deck_banlist.title"))
				.FontSize(15f).Bold().MinWidth(0f).Grow(1f).Ellipsis(1).Color(CyberTokens.TextPrimary);
			bool back = browser.ChoosingTable || browser.DetailOnly;
			string action = back ? ViewText.Get("deck_banlist.back") : ViewText.Get("deck_banlist.switch");
			float buttonW = MathF.Min(innerW * 0.54f, MathF.Max(120f, ui.MeasureText(action, 13f, bold: true).X + 30f));
			if ((back || editor.Banlists.Count > 1) && DeckEditorTheme.RenderChamferSlashButton(
					ui, "ban_switch", action, buttonW, headerH - 14f, primary: true, fontSize: 13f))
			{
				if (!browser.BackToCards()) browser.ChoosingTable = true;
			}
			if (DeckEditorTheme.RenderCircleCloseButton(ui, "ban_close", 42f)) editor.BanlistDropdownOpen = false;
		}

		using var body = ui.Row("ban_body").Size(w, h - headerH).Pad(12f).Gap(12f).Shrink(0f);
		if (browser.ChoosingTable)
		{
			RenderBanlistTables(ui, host, editor, cb, browser, innerW, innerH);
			return;
		}
		if (browser.Table is null || browser.Table.IsUnrestricted)
		{
			string message = editor.Banlists.Count <= 1 || browser.Table is null
				? ViewText.Get("deck_banlist.unmounted") : ViewText.Get("deck_banlist.unrestricted");
			BanlistMessage(ui, innerW, innerH, message);
			return;
		}

		float previewWidth = split ? MathF.Min(424f, innerW * 0.44f) : innerW;
		if (!browser.DetailOnly)
			RenderBanlistCards(ui, host, browser, split ? innerW - previewWidth - 12f : innerW, innerH, split);

		if (!(split || browser.DetailOnly) || browser.Selected is not { } selected) return;
		using var preview = ui.Column("ban_card").Size(previewWidth, innerH).Pad(10f).Gap(4f)
			.Bg(CyberTokens.BgSettingCard).Border(1f, CyberTokens.SilverBorderDim).Radius(8f);
		if (selected.Name is null)
			BanlistMessage(ui, previewWidth - 20f, innerH - 20f, ViewText.Format("deck_banlist.missing", ("code", selected.Code)));
		else
			DeckEditorViews.RenderInspectorSummaryContent(ui, editor, cb, previewWidth - 20f, innerH - 20f,
				compactSheet: true, hostForScroll: host, previewCode: selected.Code, previewScroll: browser.PreviewScroll);
	}

	private static void RenderBanlistTables(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState editor,
		DeckEditorViews.Callbacks cb, DeckBanlistBrowserState browser, float w, float h)
	{
		float rowH = MathF.Max(48f, ui.MeasureText("M", 15f, bold: true).Y + 16f);
		EgoVirtualGrid.Render(ui, host, "ban_tables", browser.TablesScroll, editor.Banlists.Count, 1, rowH, 5f, 0f, w, h,
			(u, i, cw, ch) =>
			{
				var table = editor.Banlists[i];
				bool current = table.Id == browser.Table?.Id;
				if (u.Button("ban_option", table.Name).Size(cw, ch).Bold().FontSize(15f).Ellipsis(1)
					.Bg(current ? CyberTokens.Accent : CyberTokens.BgSettingCard)
					.Color(current ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary).Chamfer(8f, 8f, 8f, 8f).Clicked())
				{
					if (!current) cb.SelectBanlist(table.Id);
					browser.ChoosingTable = false;
				}
			});
	}

	private static string BanlistGroup(int? group) => group switch
	{
		0 => ViewText.Get("deck_banlist.forbidden"),
		1 => ViewText.Get("deck_banlist.limited"),
		2 => ViewText.Get("deck_banlist.semi"),
		_ => ViewText.Get("deck_banlist.all"),
	};

	private static void RenderBanlistCards(EgoUi ui, EgoGuiCanvasHost host, DeckBanlistBrowserState browser,
		float w, float h, bool split)
	{
		using var column = ui.Column("ban_cards").Size(w, h).Gap(8f);
		float controlH = MathF.Max(42f, ui.MeasureText("M", 14f, bold: true).Y + 12f);
		using (var slot = ui.Div("ban_search").Size(w, controlH).Shrink(0f).Bg(CyberTokens.BgInputDark)
			.Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
			browser.SearchNode = slot.NodeIndex;

		int cols = w < ui.MeasureText(BanlistGroup(2) + "  999", 13f, bold: true).X * 4f + 84f ? 2 : 4;
		float buttonW = (w - 6f * (cols - 1)) / cols;
		float tabsH = (controlH + 6f) * (4 / cols) - 6f;
		using (ui.Row("ban_tabs").Size(w, tabsH).Shrink(0f).Wrap().Gap(6f))
		{
			for (int i = 0; i < 4; i++)
			{
				int? group = i == 0 ? null : i - 1;
				int count = group.HasValue ? browser.Matches.Counts[group.Value] : browser.Matches.Counts.Sum();
				string label = ViewText.Format("deck_banlist.group", ("label", BanlistGroup(group)), ("count", count));
				if (DeckEditorTheme.RenderOvalPillButton(ui, $"ban_tab_{i}", label, buttonW, controlH,
					activeLime: group == browser.Group, fontSize: 13f))
					browser.SetGroup(group);
			}
		}
		float listH = h - controlH - tabsH - 16f;
		if (browser.Table?.IsWhitelist == true)
		{
			string hint = ViewText.Get("deck_banlist.whitelist");
			float hintH = ui.MeasureText(hint, 12.5f, maxWidth: w).Y + 2f;
			ui.Label("ban_hint", hint).Width(w).Height(hintH).Shrink(0f).FontSize(12.5f).Color(CyberTokens.TextMuted);
			listH -= hintH + 8f;
		}
		if (browser.Matches.Rows.Count == 0)
		{
			string message = !string.IsNullOrWhiteSpace(browser.SearchText) ? ViewText.Get("deck_banlist.no_match")
				: browser.Group.HasValue ? ViewText.Get("deck_banlist.empty_group") : ViewText.Get("deck_banlist.empty");
			BanlistMessage(ui, w, listH, message);
			return;
		}
		float rowH = MathF.Max(60f, ui.MeasureText("M", 15f, bold: true).Y + ui.MeasureText("0", 12f).Y + 16f);
		float badgeW = MathF.Max(70f, ui.MeasureText(BanlistGroup(2), 13f, bold: true).X + 16f);
		EgoVirtualGrid.Render(ui, host, "ban_rows", browser.CardsScroll, browser.Matches.Rows.Count, 1, rowH, 5f, 0f, w, listH,
			(u, i, cw, ch) =>
			{
				var card = browser.Matches.Rows[i];
				bool selected = browser.Selected == card;
				using var row = u.Row("ban_row").Size(cw, ch).Gap(12f).Pad(0f, 10f).Align(EgoAlign.Center)
					.Border(selected ? 2f : 1f, selected ? CyberTokens.CyanRule : CyberTokens.SilverBorderDim)
					.Chamfer(7f, 7f, 7f, 7f).Interactive();
				row.Bg(selected ? CyberTokens.Accent : row.Result().Hovered ? CyberTokens.BgSettingCardHover : CyberTokens.BgSettingCard);
				EgoColor tint = card.Limit switch { 0 => CyberTokens.Danger, 1 => CyberTokens.Gold, _ => CyberTokens.CyanBright };
				using (u.Row("ban_badge").Size(badgeW, ch - 22f).Align(EgoAlign.Center).Justify(EgoJustify.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1f, tint).Radius(5f))
					u.Label("ban_rule", BanlistGroup(card.Limit)).FontSize(13f).Bold().Color(tint);
				using (u.Column("ban_label").Width(cw - badgeW - 32f).Gap(2f))
				{
					u.Label("ban_name", card.Name ?? ViewText.Get("deck_banlist.unknown")).FontSize(15f).Bold()
						.Width(cw - badgeW - 32f).Ellipsis(1).Color(selected ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary);
					u.Label("ban_code", $"#{card.Code}").FontSize(12f).Color(selected ? CyberTokens.TextOnAccent : CyberTokens.TextMuted);
				}
				if (row.Clicked()) browser.Select(card, !split);
			});
	}

	private static void BanlistMessage(EgoUi ui, float width, float height, string message)
	{
		using var empty = ui.Column("ban_empty").Size(width, height).Justify(EgoJustify.Center).Align(EgoAlign.Center);
		ui.Label("ban_message", message).MaxWidth(width - 24f).FontSize(15f).Color(CyberTokens.TextMuted);
	}
}
