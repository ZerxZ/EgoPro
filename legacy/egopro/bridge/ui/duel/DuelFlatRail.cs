using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>横屏二维决斗右栏。只消费 HUD 快照，阶段目标与动作编号由当前询问提供。</summary>
public static class DuelFlatRail
{
	private const float Gap = 6f;
	private const float LabelSize = 13.5f;

	public static void Render(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb, Rect2 rail)
	{
		if (!rail.HasArea()) return;
		float width = rail.Size.X - 20f;
		using var panel = ui.Scroll("flat_rail").Position(EgoPosition.Fixed)
			.Inset(rail.Position.Y, rail.Position.X).Size(rail.Size.X, rail.Size.Y).ZIndex(42)
			.Pad(8f, 10f).Gap(Gap).Bg(CyberTokens.BgModalTop.WithAlpha(0.94f))
			.Grad(ui, CyberTokens.BgModalBot.WithAlpha(0.94f)).Border(1f, CyberTokens.SilverBorder)
			.Chamfer(12f, 0f, 12f, 0f);

		RenderDuelist(ui, s, width, self: false);
		RenderDuelist(ui, s, width, self: true);
		RenderPhase(ui, s, in cb, width);
		if (!s.IsSpectator) RenderChain(ui, s, in cb, width);
		RenderTools(ui, s, in cb, width);
	}

	private static void RenderDuelist(EgoUi ui, DuelHudState s, float width, bool self)
	{
		bool partner = s.IsTagDuel && !s.ActiveTagDeckIsMine;
		bool second = s.IsTagDuel && s.LastActiveEnemySlot == 1;
		string name = self ? (partner ? s.PartnerName : s.SelfName) : (second ? s.Opp2Name : s.OppName);
		if (s.IsSpectator) name = SpectatorLabels.Seat(s, self, self ? partner : second);
		ulong portrait = self ? (partner ? s.PartnerAvatarTexId : s.PlayerAvatarTexId)
			: (second ? s.Opp2AvatarTexId : s.Opp1AvatarTexId);
		float lp = MathF.Max(0f, self ? s.SelfLpDisplay : s.OppLpDisplay);
		float fill = Math.Clamp(lp / Math.Max(1, s.StartLp), 0f, 1f);
		EgoColor side = self ? CyberTokens.CyanBright : CyberTokens.CrimsonStripe;
		bool active = self == (s.IsSelfTurn || (s.IsTagDuel && s.CurrentTurnRelation == "teammate"));
		float avatar = Math.Clamp(width * 0.235f, 42f, 56f);
		float textWidth = width - avatar - 24f;
		string value = ViewText.Format("duel.flat_rail.lp", ("value", MathF.Round(lp)));
		float lpSize = 21f;
		float measured = ui.MeasureText(value, lpSize, bold: true).X;
		if (measured > textWidth) lpSize *= (textWidth - 3f) / measured;

		using var card = ui.Column(self ? "flat_self" : "flat_opponent").Width(width).Shrink(0f)
			.Pad(8f).Gap(6f).Bg(CyberTokens.BgSettingCard).Radius(7f)
			.Border(active ? 2f : 1f, active ? side : CyberTokens.SilverBorderDim);
		using (ui.Row("identity").Gap(8f).Align(EgoAlign.Center))
		{
			if (portrait != 0) ui.Image("avatar", portrait).Size(avatar, avatar).Shrink(0f);
			else CyberIcons.Render(ui, "avatar", CyberIcon.UserRound, avatar, side);
			using (ui.Column("stats").Width(textWidth).Gap(1f))
			{
				ui.Label("name", name).Width(textWidth).Bold().FontSize(LabelSize).Color(CyberTokens.TextPrimary).Ellipsis();
				ui.Label("lp", value).Bold().FontSize(lpSize).Color(fill < 0.2f ? CyberTokens.Danger : CyberTokens.TextPrimary).NoWrap();
			}
		}
		using (ui.Row("lp_track").Height(5f).Bg(CyberTokens.RecessedTrackBg).Radius(2f))
			if (fill > 0) ui.Div("lp_fill").Size((width - 16f) * fill, 5f).Bg(side).Radius(2f).Dispose();
	}

	private static void RenderPhase(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb, float width)
	{
		string turn = s.IsTagDuel && s.CurrentTurnRelation == "teammate"
			? ViewText.Format("duel.flat_rail.partner_turn", ("turn_count", s.TurnCount))
			: s.IsSelfTurn
				? ViewText.Format("ui.duel.duel_hud.flank_orbs.turn_txt", ("turn_count", s.TurnCount))
				: ViewText.Format("ui.duel.duel_hud.flank_orbs.turn_txt.2", ("turn_count", s.TurnCount));
		if (s.IsSpectator) turn = SpectatorLabels.Turn(s);
		string phase = s.Phase switch
		{
			"Draw" => ViewText.Get("duel.phase.draw"),
			"Standby" => ViewText.Get("duel.phase.standby"),
			"Main1" => ViewText.Get("duel.phase.main_one"),
			"Battle" or "BattleStart" => ViewText.Get("duel.phase.battle"),
			"BattleStep" => ViewText.Get("duel.phase.battle_step"),
			"Damage" => ViewText.Get("duel.phase.damage"),
			"DamageCal" => ViewText.Get("duel.phase.calculation"),
			"Main2" => ViewText.Get("duel.phase.main_two"),
			"End" => ViewText.Get("duel.phase.end"),
			_ => s.Phase,
		};
		using (ui.Column("flat_turn").Width(width).Shrink(0f).Pad(7f, 12f).Gap(2f)
			.Bg(MainLobbyViews.Navy).Chamfer(0f, 0f, 14f, 0f))
		{
			ui.Label("turn", turn).Width(width - 24f).Bold().FontSize(12f).Color(MainLobbyViews.Sky);
			ui.Label("phase", phase).Width(width - 24f).Bold().FontSize(16f).Color(EgoColor.White);
			if (s.TurnTimerSeconds > 0 && s.RemainingTimeSeconds >= 0)
				ui.Label("timer", ViewText.Format("duel.settings.seconds", ("seconds", s.RemainingTimeSeconds)))
					.Width(width - 24f).Bold().FontSize(13f).Color(s.RemainingTimeSeconds <= 30 ? MainLobbyViews.Highlight : MainLobbyViews.Sky);
		}
		if (!s.IsSelfTurn || s.PhasePromptId <= 0 || s.IsAnyModalOpen || s.BoardPromptVisible)
			return;
		foreach (string key in DuelHudState.PhaseOrder)
		{
			if (!s.PhaseTransitions.TryGetValue(key, out int index)) continue;
			var (caption, icon) = key switch
			{
				"Battle" => (ViewText.Get("duel.flat_rail.battle"), CyberIcon.Swords),
				"Main2" => (ViewText.Get("duel.flat_rail.main_two"), CyberIcon.Layers),
				"End" => (ViewText.Get("duel.flat_rail.end"), CyberIcon.SkipForward),
				_ => ("", CyberIcon.None),
			};
			if (caption.Length > 0 && Button(ui, key, caption, icon, width, primary: true))
			{
				cb.SubmitSingle(s.PhasePromptId, index);
				return;
			}
		}
	}

	private static void RenderChain(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb, float width)
	{
		string title = ViewText.Get("duel.flat_rail.chain");
		float height = ui.MeasureText(title, LabelSize, bold: true, maxWidth: width - 58f).Y + 12f;
		using (CyberPrimitives.SectionRibbon(ui, "flat_chain", height).Width(width).Shrink(0f))
		{
			CyberIcons.Render(ui, "link", CyberIcon.Link2, 17f, MainLobbyViews.Sky);
			ui.Label("title", title).Bold().FontSize(LabelSize).Color(EgoColor.White).Grow();
		}
		// 快捷键仅暂时覆盖。保留常驻选项勾选，单独展示按住时实际生效的提示。
		if (!string.IsNullOrEmpty(s.ChainHoldOverride))
			ui.Label("held", s.ChainHoldOverride).Width(width).FontSize(LabelSize).Bold().Color(CyberTokens.CyanBright);
		if (Button(ui, "chain_auto", ViewText.Get("duel.flat_rail.auto"), CyberIcon.Filter, width, selected: s.ChainMode == "auto"))
			cb.EmitHudAction("chain:auto");
		if (Button(ui, "chain_on", ViewText.Get("duel.flat_rail.on"), CyberIcon.Link2, width, selected: s.ChainMode == "on"))
			cb.EmitHudAction("chain:on");
		if (Button(ui, "chain_off", ViewText.Get("duel.flat_rail.off"), CyberIcon.Ban, width, selected: s.ChainMode == "off"))
			cb.EmitHudAction("chain:off");
	}

	private static void RenderTools(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb, float width)
	{
		Pair(ui, width, cb.EmitHudAction,
			new("toggle_pause", s.IsPaused ? ViewText.Get("ui.duel.duel_hud.bottom_hud.btn_pause")
				: ViewText.Get("ui.duel.duel_hud.bottom_hud.btn_pause.2"), s.IsPaused ? CyberIcon.Play : CyberIcon.Pause, s.IsPaused),
			new("toggle_speed", ViewText.Format("duel.flat_rail.speed", ("speed", s.IsFast ? 2 : 1)), CyberIcon.Zap, s.IsFast));
		var auto = new Tool("auto_step", ViewText.Get("ui.duel.duel_hud.bottom_hud.btn_auto"), CyberIcon.Sparkles);
		if (!s.IsSpectator && s.HasExternalEraScript)
			Pair(ui, width, cb.EmitHudAction, auto, new("gal_talk", ViewText.Get("duel.flat_rail.talk"), CyberIcon.Users));
		else if (!s.IsSpectator && Button(ui, auto.Action, auto.Label, auto.Icon, width)) cb.EmitHudAction(auto.Action);
		if (Button(ui, "flat_log", ViewText.Get("duel.flat_rail.log"), CyberIcon.ScrollText, width, selected: s.LogOpen))
		{
			s.LogOpen = !s.LogOpen;
			if (s.LogOpen) s.PileModalOpen = false;
		}
		if (s.IsSolitaireHandTest)
			Pair(ui, width, cb.EmitHudAction,
				new("return_to_deck_editor", ViewText.Get("ui.duel.duel_hud.corner_chrome.btn_sol_ret"), CyberIcon.ArrowLeft),
				new("restart_solitaire", ViewText.Get("duel.flat_rail.redeal"), CyberIcon.RefreshCw));
	}

	private readonly record struct Tool(string Action, string Label, CyberIcon Icon, bool Selected = false);

	private static void Pair(EgoUi ui, float width, Action<string> emit, Tool a, Tool b)
	{
		float half = (width - Gap) * 0.5f;
		bool split = MathF.Max(ui.MeasureText(a.Label, LabelSize, true).X, ui.MeasureText(b.Label, LabelSize, true).X) + 40f <= half;
		float itemWidth = split ? half : width;
		using var row = split ? ui.Row(a.Action).Width(width).Shrink(0f).Gap(Gap)
			: ui.Column(a.Action).Width(width).Shrink(0f).Gap(Gap);
		if (Button(ui, a.Action, a.Label, a.Icon, itemWidth, selected: a.Selected)) emit(a.Action);
		if (Button(ui, b.Action, b.Label, b.Icon, itemWidth, selected: b.Selected)) emit(b.Action);
	}

	private static bool Button(EgoUi ui, string id, string label, CyberIcon icon, float width, bool primary = false, bool selected = false)
	{
		// 多语种长标签按实测字高增长，宽度始终受右栏约束。
		var size = ui.MeasureText(label, LabelSize, bold: true, maxWidth: width - 40f);
		float height = MathF.Max(ui.Input.IsTouchMode ? 46f : 39f, size.Y + 12f);
		bool emphasized = primary || selected;
		var fg = emphasized ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary;
		using var button = ui.Row(id).Size(width, height).Shrink(0f).Pad(0f, 7f).Gap(6f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive().Selected(selected)
			.Bg(emphasized ? CyberTokens.Accent : CyberTokens.BgBlackBtn)
			.HoverBg(emphasized ? CyberTokens.AccentHover : CyberTokens.BgBlackBtnHover)
			.Border(1f, emphasized ? CyberTokens.AccentDark : CyberTokens.SilverBorderDim)
			.HoverBorder(CyberTokens.CyanRule).FocusBorder(CyberTokens.Gold)
			.Radius(6f).Chamfer(0f, 0f, emphasized ? 11f : 0f, 0f);
		CyberIcons.Render(ui, "icon", selected ? CyberIcon.Check : icon, 16f, fg);
		ui.Label("label", label).Bold().FontSize(LabelSize).MaxWidth(width - 40f).Color(fg);
		return button.Clicked();
	}
}
