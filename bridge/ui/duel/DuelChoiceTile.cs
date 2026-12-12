using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>决斗选卡格。固定状态栏高度，选取、禁选和撤回时不移动相邻卡片。</summary>
internal static class DuelChoiceTile
{
	public static void Render(EgoUi ui, DuelHudState s, int index, bool isUnselect, float fixedWidth,
		in DuelHudViews.Callbacks cb, ref string hoveredZone)
	{
		var item = s.ModalChoices[index];
		int order = s.ModalMulti ? s.ModalSelectedOrder.IndexOf(item.ActionIndex) + 1 : 0;
		bool picked = s.ModalMulti ? order > 0 : s.ModalSinglePickedIdx == item.ActionIndex || item.PreSelected;
		bool capped = !picked && DuelModalSelection.AtLimit(s);
		bool blocked = capped || (!picked && !DuelHudPrompts.CanCardJoinLegalSum(s, item.ActionIndex));
		int counterTake = s.CounterPreview.GetValueOrDefault(item.ActionIndex);
		bool marked = picked || counterTake > 0;

		var bg = blocked ? CyberTokens.BgTabInactive
			: marked ? CyberTokens.LimeSelectedTint : DuelHudPrompts.GetCardFrameBg(item.CardType);
		var border = blocked ? CyberTokens.SilverBorderDim
			: marked ? CyberTokens.CyanBright : DuelHudPrompts.GetCardFrameBorder(item.CardType);
		float contentWidth = fixedWidth - 20f;
		using var key = ui.Key(item.ActionIndex);
		using var tile = ui.Column("choice_card").Pad(7f).Gap(5f).Align(EgoAlign.Center)
			.Bg(bg).Border(marked ? 2.4f : 1.5f, border).Radius(7f);
		tile.Width(fixedWidth).Shrink(0f);
		if (!blocked) tile.Interactive().InitialFocus(index == 0 || (!s.ModalMulti && picked));

		var result = tile.Result();
		bool inspect = s.DecisionIsTopmost && (ui.FocusRingVisible ? result.Focused : result.Hovered);
		if (marked || inspect)
			tile.Shadow(0f, 0f, 12f, CyberTokens.AccentGlow);
		if (inspect && !marked)
			tile.Border(2.4f, CyberTokens.CyanBright);

		string status = "";
		if (s.ModalCounterActive && s.ModalMulti)
			status = $"{counterTake}/{item.MaxCounters}";
		else if (s.ModalCounterActive && marked)
			status = picked ? ViewText.Format("duel.hud.counter_start", ("count", counterTake))
				: ViewText.Format("duel.hud.counter_take", ("count", counterTake));
		else if (order > 0)
			status = $"#{order}";
		else if (blocked && !capped)
			status = ViewText.Get("ui.duel.duel_hud_prompts.choice_card_tile.blk_lbl");
		RenderHeader(ui, item, status, contentWidth, marked, blocked);
		if (item.TextureId != 0)
		{
			bool square = item.TextureAspect >= 0.85f;
			float w = square ? 104f : 84f, h = square ? 104f : 120f;
			using var art = ui.Div("art_well").Size(w + 4f, h + 4f).Pad(2f)
				.Bg(EgoColor.FromRgba(6, 10, 18, 238)).Border(1.2f, border).Radius(5f);
			ui.Image("art", item.TextureId).Size(w, h);
		}

		string shortcut = !s.ModalSearchActive && index < 6 ? $"[{index + 1}] " : "";
		using (ui.Column("caption").Width(contentWidth).Pad(3f, 4f).Gap(2f).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(6, 10, 18, 222)).Radius(4f))
		{
			ui.Label("name", shortcut + item.Label).Bold().Width(contentWidth - 8f).FontSize(13f)
				.Color(blocked ? EgoColor.FromHex("#B2C7DD") : EgoColor.White).Ellipsis(2);
			if (!string.IsNullOrEmpty(item.StatLine))
				ui.Label("stats", item.StatLine).Bold().Width(contentWidth - 8f).FontSize(12f)
					.Color(EgoColor.FromHex("#FFE89C")).Ellipsis(2);
			if (!string.IsNullOrEmpty(item.ShortEffect))
				ui.Label("effect", item.ShortEffect).Width(contentWidth - 8f).FontSize(11.5f)
					.Color(EgoColor.FromHex("#7CE8FF")).Ellipsis(3);
		}

		if (inspect)
		{
			hoveredZone = item.ZoneKey;
			if (item.CardDetail.Count > 0 && ui.Input.ViewportSize.X >= 960f &&
				(!s.InspectorOpen || s.ModalInspectedAction != item.ActionIndex))
			{
				s.ModalInspectedAction = item.ActionIndex;
				s.InspectorOpen = true;
				cb.InspectCard(item.CardDetail);
			}
		}

		if (!result.Clicked || blocked || !s.DecisionIsTopmost) return;
		if (s.ModalMulti)
			DuelModalSelection.Toggle(s, item.ActionIndex);
		else if (isUnselect || s.ModalSinglePickedIdx == item.ActionIndex)
		{
			s.ModalOpen = false;
			cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
		}
		else
			DuelModalSelection.PreviewSingle(s, index);
	}

	private static void RenderHeader(EgoUi ui, DuelHudState.ModalChoiceItem item, string status, float width,
		bool marked, bool blocked)
	{
		var bg = marked ? CyberTokens.Accent : blocked ? CyberTokens.BgTabInactive
			: item.IsOpponent ? EgoColor.FromHex("#962F47") : EgoColor.FromHex("#195E9E");
		var fg = marked ? CyberTokens.TextOnAccent : blocked ? CyberTokens.TextMuted : EgoColor.White;
		float h = MathF.Max(26f, ui.MeasureText("M1", 12f, bold: true).Y + 6f);
		using var row = ui.Row("location").Width(width).Height(h).Shrink(0f).Gap(4f).Pad(0f, 5f)
			.Align(EgoAlign.Center).Justify(EgoJustify.Center).Bg(bg).Radius(4f);
		if (blocked) CyberIcons.Render(ui, "lock", CyberIcon.Lock, 13f, fg);
		else if (marked) CyberIcons.Render(ui, "selected", CyberIcon.Check, 14f, fg);
		if (status.Length > 0)
			ui.Label("status", status).Bold().FontSize(12f).Color(fg.EnsureReadableOn(bg, 4.5f)).NoWrap().Shrink(0f);
		if (item.Badge.Length > 0)
			ui.Label("badge", item.Badge).Bold().FontSize(11.5f).Color(fg.EnsureReadableOn(bg, 4.5f)).Ellipsis();
	}
}
