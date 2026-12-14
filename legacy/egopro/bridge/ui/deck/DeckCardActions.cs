using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>触屏卡片详情。卡池可新增，已有卡片可移动、复制或移除。</summary>
internal static class DeckCardActions
{
	public static void Render(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		int code = s.InspectedCardCode;
		var source = s.MobileSheetSourceZone;
		int index = s.MobileSheetSourceIndex;
		if (code <= 0 || !s.MobileSheetFromCatalog && s.Session?.GetZoneList(source).ElementAtOrDefault(index) != code)
		{
			s.MobileActionSheetOpen = false;
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float width = MathF.Min(560f, vpW - 24f - s.SafeLeft - s.SafeRight);
		float height = MathF.Min(514f, vpH - 24f - s.SafeTop - s.SafeBottom);
		float x = (vpW - width + s.SafeLeft - s.SafeRight) * 0.5f;
		float y = (vpH - height + s.SafeTop - s.SafeBottom) * 0.5f;
		const float gap = 8f;
		const float buttonH = 44f;
		float inner = width - 28f;
		float third = (inner - gap * 2f) / 3f;

		using (ui.Div("mas_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(82).CapturePointer()) { }
		using var panel = ui.Column("mas_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(width, height).Pad(14f).Gap(gap).ZIndex(84)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(10f, 10f, 10f, 10f).CapturePointer();

		DeckEditorViews.RenderInspectorSummaryContent(ui, s, cb, inner, height - 28f - 2f * (buttonH + gap),
			compactSheet: true, hostForScroll: host);

		using (ui.Row("mas_edit").Width(inner).Height(buttonH).Shrink(0f).Gap(gap))
		{
			if (s.MobileSheetFromCatalog)
			{
				float half = (inner - gap) * 0.5f;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_add_m", ViewText.Get("ui.deck.deck_editor_modals.mobile_action_sheet.mas_add_m"), half, buttonH, primary: true))
					cb.AddCard(code, DeckZoneKind.Main, -1);
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_add_s", ViewText.Get("ui.deck.deck_editor_modals.mobile_action_sheet.mas_add_s"), half, buttonH))
					cb.AddCard(code, DeckZoneKind.Side, -1);
			}
			else
			{
				string move = source == DeckZoneKind.Side ? ViewText.Get("deck_editor.return_from_side") : ViewText.Get("deck_editor.move_to_side");
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_copy", ViewText.Get("deck_editor.edit_copy"), third, buttonH, primary: true, fontSize: 13f))
					cb.DuplicateCard(source, index);
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_move", move, third, buttonH, fontSize: 13f))
				{
					cb.QuickSwapSideCard(source, index);
					s.MobileActionSheetOpen = false;
				}
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_rm", ViewText.Get("ui.deck.deck_editor_modals.mobile_action_sheet.mas_rm"), third, buttonH, danger: true, fontSize: 13f))
				{
					cb.RemoveCard(source, index);
					s.MobileActionSheetOpen = false;
				}
			}
		}

		using (ui.Row("mas_tools").Width(inner).Height(buttonH).Shrink(0f).Gap(gap))
		{
			bool marked = cb.IsCardBookmarked(code);
			if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_bk", marked ? "★" : "☆", third, buttonH, activeLime: marked, fontSize: 15f))
				cb.ToggleBookmark(code, null);
			if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_rel", ViewText.Get("ui.deck.deck_editor_modals.mobile_action_sheet.mas_rel"), third, buttonH, fontSize: 13f))
			{
				s.MobileActionSheetOpen = false;
				cb.ShowRelatedCards(code);
			}
			if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_cls", ViewText.Get("ui.deck.deck_editor_modals.mobile_action_sheet.mas_cls"), third, buttonH, fontSize: 13f))
				s.MobileActionSheetOpen = false;
		}
	}
}
