using EgoGui.Core;
using EgoGui.Widgets;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Modular, composable <see cref="EgoUi"/> view components for the Duel HUD.
/// Replaces the old 864-line monolithic DuelHudEgoUiHost draw logic with focused, readable functions.
/// </summary>
public static class DuelHudViews
{
	private static readonly EgoColor BgGlass = EgoColor.FromRgba(12, 18, 30, 236);
	private static readonly EgoColor BgCard = EgoColor.FromRgba(26, 38, 58, 244);
	private static readonly EgoColor BtnSurface = EgoColor.FromHex("#2A3E5E");
	private static readonly EgoColor BtnBorder = EgoColor.FromHex("#729DD4");
	private static readonly EgoColor PrimaryBtnBg = EgoColor.FromHex("#145C6E");
	private static readonly EgoColor PrimaryBtnBorder = EgoColor.FromHex("#6FF2C6");
	private static readonly EgoColor ColorLime = EgoColor.FromHex("#E2FF70");
	private static readonly EgoColor BorderCyan = EgoColor.FromHex("#4EA8DE");
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#E9C46A");
	private static readonly EgoColor ColorSelf = EgoColor.FromHex("#56CFE1");
	private static readonly EgoColor ColorOpp = EgoColor.FromHex("#F4845F");
	private static readonly EgoColor ColorHeal = EgoColor.FromHex("#52B788");
	private static readonly EgoColor ColorMuted = EgoColor.FromHex("#A8BCD8");

	public readonly record struct Callbacks(
		Action<string> EmitHudAction,
		Action<int, int> SubmitSingle,
		Action<int, IReadOnlyCollection<int>> SubmitMulti,
		Action<string, string, bool> StartDuel,
		Action<Godot.Collections.Dictionary> InspectCard,
		Action<string> HoverPromptZone);

	public static void RenderAll(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		RenderDamageFrame(ui, s);
		RenderTopBar(ui, s, in cb);
		RenderBottomHud(ui, s, in cb);
		RenderChainStackOverlay(ui, s);
		RenderStepBanner(ui, s);
		DuelHudFlowOverlays.RenderTurnChangeBanner(ui, s);
		DuelHudPrompts.RenderSummonCutIn(ui, s);
		DuelHudFlowOverlays.RenderBattleCallout(ui, s);
		DuelHudFlowOverlays.RenderRevealToast(ui, s, in cb);
		RenderActionHintBar(ui, s);
		RenderBoardPromptBar(ui, s, in cb);

		if (s.InspectorSlide01 > 0.02f) RenderInspectorDrawer(ui, s, in cb);
		if (s.PileSlide01 > 0.02f) RenderCardListDrawer(ui, s, in cb);
		if (s.LogSlide01 > 0.02f) RenderLogDrawer(ui, s, in cb);
		if (s.ContextVisible) RenderContextMenu(ui, s, in cb);
		if (s.PhaseModalOpen) RenderPhaseModal(ui, s, in cb);
		if (s.ModalOpen) DuelHudPrompts.RenderDecisionModal(ui, s, in cb);
		if (s.SettingsOpen) RenderSettingsModal(ui, s, in cb);
		if (s.CardDetailLightboxOpen) RenderCardDetailLightbox(ui, s);
		if (s.DuelResultOpen) DuelHudFlowOverlays.RenderDuelResultOverlay(ui, s, in cb);
		if (s.HoverTooltipVisible) RenderHoverTooltip(ui, s);
	}

	/// <summary>
	/// MDPro3 DamageFrame: crimson/heal screen-edge border flash on self LP change + low-LP warning pulse.
	/// </summary>
	private static void RenderDamageFrame(EgoUi ui, DuelHudState s)
	{
		float alpha = 0f;
		EgoColor col = EgoColor.FromRgba(235, 42, 42, 0);

		if (s.DamageFlashTimer > 0f)
		{
			float norm = Math.Clamp(s.DamageFlashTimer / 0.65f, 0f, 1f);
			alpha = norm * norm * 0.72f * s.DamageFlashIntensity;
			col = s.DamageFlashHeal
				? EgoColor.FromFloats(0.22f, 0.86f, 0.68f, alpha)
				: EgoColor.FromFloats(0.95f, 0.16f, 0.18f, alpha);
		}
		else if (s.SelfLpTarget > 0 && s.SelfLpTarget <= 2000)
		{
			alpha = 0.18f + 0.16f * MathF.Abs(MathF.Sin(s.LowLpPulseClock));
			col = EgoColor.FromFloats(0.92f, 0.14f, 0.18f, alpha);
		}

		if (alpha <= 0.01f) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float thickness = s.DamageFlashTimer > 0f ? 14f : 8f;
		using (ui.Div("dmg_frame")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Border(thickness, col).ZIndex(10))
		{
		}
	}

	/// <summary>
	/// MDPro3 persistent action hint bar + opponent thinking pulse pill.
	/// </summary>
	private static void RenderActionHintBar(EgoUi ui, DuelHudState s)
	{
		if (s.BannerTimer > 0f || s.TurnBannerTimer > 0f || s.RevealToastTimer > 0f || s.BoardPromptVisible || s.ModalOpen || s.DuelResultOpen)
			return;

		float vpW = ui.Input.ViewportSize.X;
		float topY = s.ActiveChains.Count > 0 ? 104f : 62f;

		if (!s.IsSelfTurn && !s.HasPendingAction)
		{
			float pulse = 0.68f + 0.32f * MathF.Abs(MathF.Sin(s.WaitingPulseClock));
			int dots = ((int)(s.WaitingPulseClock * 1.4f)) % 3 + 1;
			string waitTxt = $"◆ 对手思考与操作中{new string('.', dots)}";
			float wWait = 272f;
			using (ui.Row("opp_wait_pill")
				.Position(EgoPosition.Fixed).Inset(topY, (vpW - wWait) * 0.5f).Width(wWait).Height(30f).Pad(4f, 14f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(35)
				.Bg(EgoColor.FromFloats(0.24f, 0.09f, 0.11f, 0.90f))
				.Border(1.5f, EgoColor.FromFloats(0.96f, 0.52f, 0.37f, pulse)).Radius(14f))
			{
				ui.Label("ow_txt", waitTxt).Bold().FontSize(13f).Color(EgoColor.FromHex("#FFD6C2"));
			}
			return;
		}

		if (string.IsNullOrWhiteSpace(s.ActionHintText))
			return;

		float w = MathF.Min(560f, vpW - 160f);
		using (ui.Row("action_hint")
			.Position(EgoPosition.Fixed).Inset(topY, (vpW - w) * 0.5f).Width(w).Height(30f).Pad(4f, 14f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(35)
			.Bg(EgoColor.FromRgba(12, 19, 32, 212)).Border(1.2f, EgoColor.FromRgba(88, 174, 232, 165)).Radius(13f))
		{
			ui.Label("ah_txt", s.ActionHintText).FontSize(12.5f).Color(EgoColor.FromHex("#DCEEFF"));
		}
	}

	/// <summary>
	/// MDPro3 PlaceCount floating cursor tooltip when hovering Deck / Extra / Graveyard / Banished.
	/// </summary>
	private static void RenderHoverTooltip(EgoUi ui, DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float x = Math.Clamp(s.HoverTooltipPos.X + 16f, 12f, MathF.Max(12f, vpW - 260f));
		float y = Math.Clamp(s.HoverTooltipPos.Y - 34f, 58f, MathF.Max(58f, vpH - 48f));

		using (ui.Row("place_tooltip")
			.Position(EgoPosition.Fixed).Inset(y, x).Height(28f).Pad(4f, 10f).ZIndex(99)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(10, 16, 28, 238)).Border(1f, BorderGold).Radius(6f))
		{
			ui.Label("pt_txt", s.HoverTooltipText).FontSize(12f).Color(BorderGold);
		}
	}

	private static void RenderTopBar(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		// Opponent LP plate (top-left)
		using (ui.Row("opp_plate")
			.Position(EgoPosition.Fixed).Inset(12f, 16f).Width(310f).Height(56f).Pad(10f, 14f).Gap(10f)
			.Bg(BgGlass).Border(1.5f, ColorOpp).Radius(8f).Chamfer(0f, 12f, 0f, 0f).Shadow(0f, 6f, 18f).CapturePointer())
		{
			using (ui.Column("opp_info").Grow(1f).Gap(3f))
			{
				ui.Label("opp_name", s.OppName).FontSize(13f).Color(ColorMuted);
				ui.ProgressBar("opp_lp_bar", Math.Clamp(s.OppLpDisplay / 8000f, 0f, 1f)).Height(7f).Fill(ColorOpp);
			}
			ui.Label("opp_lp_num", $"{(int)MathF.Round(s.OppLpDisplay)}").Bold().FontSize(22f).Color(ColorOpp);
			if (s.OppLpDeltaTimer > 0f)
				ui.Label("opp_delta", s.OppLpDeltaText).Bold().FontSize(14f).Color(s.OppLpDeltaHeal ? ColorHeal : ColorOpp);
		}

		// Opponent Quick Pile Bar (beside opp_plate)
		using (ui.Row("opp_piles")
			.Position(EgoPosition.Fixed).Inset(18f, 336f).Width(256f).Height(38f).Gap(6f)
			.Align(EgoAlign.Center))
		{
			if (ui.Button("opp_gy", $"墓:{s.OppGraveCount}").Bg(s.OppGraveCount > 0 ? EgoColor.FromHex("#512E78") : BtnSurface).Border(1.3f, s.OppGraveCount > 0 ? EgoColor.FromHex("#B589F5") : BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:oppo:GY");
			if (ui.Button("opp_ban", $"除:{s.OppBanishedCount}").Bg(s.OppBanishedCount > 0 ? EgoColor.FromHex("#7A2B52") : BtnSurface).Border(1.3f, s.OppBanishedCount > 0 ? EgoColor.FromHex("#F07BB3") : BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:oppo:BAN");
			if (ui.Button("opp_ex", $"额:{s.OppExtraCount}").Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:oppo:EX");
		}

		// MDPro3-style Center Turn & Interactive 1-Click Phase Bar (DP · SP · M1 · BP · M2 · EP)
		float vpW = ui.Input.ViewportSize.X;
		using (ui.Row("turn_pill")
			.Position(EgoPosition.Fixed).Inset(12f, (vpW - 404f) * 0.5f).Width(404f).Height(42f).Pad(5f, 10f).Gap(4f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(BgGlass).Border(1.8f, s.IsSelfTurn ? BorderCyan : ColorOpp).Radius(18f).CapturePointer())
		{
			ui.Label("turn_lbl", $"T{s.TurnCount}·{(s.IsSelfTurn ? "我" : "敌")}").Bold().FontSize(13.5f).Color(s.IsSelfTurn ? ColorSelf : ColorOpp);
			foreach (var (phaseKey, shortLabel) in DuelHudState.PhaseChips)
			{
				bool isCurrent = string.Equals(s.Phase, phaseKey, StringComparison.OrdinalIgnoreCase);
				bool canSwitch = s.PhaseTransitions.TryGetValue(phaseKey, out int actIdx);
				var phBtn = ui.Button(phaseKey, shortLabel).Pad(4f);
				if (isCurrent) phBtn.Bold().Bg(BorderGold).Border(1.5f, EgoColor.White).Color(EgoColor.FromHex("#0F1522"));
				else if (canSwitch) phBtn.Bold().Bg(EgoColor.FromHex("#1F6296")).Border(1.4f, ColorSelf).Color(EgoColor.White);
				else phBtn.Bg(EgoColor.FromRgba(24, 34, 52, 215)).Border(1f, EgoColor.FromRgba(78, 102, 138, 150)).Color(ColorMuted);

				if (phBtn.Clicked() && canSwitch)
					cb.SubmitSingle(s.PhasePromptId, actIdx);
			}
		}

		// Top-Right Utility Controls (elevated crisp borders — never sink into background)
		using (ui.Row("top_tools")
			.Position(EgoPosition.Fixed).Inset(12f, vpW - 504f).Width(488f).Height(42f).Gap(5f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center))
		{
			if (s.ShowReturnToMaker && ui.Button("btn_maker", "制作器").Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("return_to_maker");
			if (ui.Button("btn_view", s.Is2DView ? "2D视图" : "3D视图").Bold()
				.Bg(s.Is2DView ? EgoColor.FromHex("#1E7D73") : EgoColor.FromHex("#24527A"))
				.Border(1.4f, s.Is2DView ? EgoColor.FromHex("#6FF2D8") : BorderCyan).Pad(5f).Clicked())
				cb.EmitHudAction("toggle_view_2d");
			if (ui.Button("btn_insp", s.InspectorOpen ? "关检视" : "检视")
				.Bg(s.InspectorOpen ? EgoColor.FromHex("#2E537D") : BtnSurface).Border(1.3f, s.InspectorOpen ? ColorSelf : BtnBorder).Pad(5f).Clicked())
				s.InspectorOpen = !s.InspectorOpen;
			if (ui.Button("btn_log", s.LogOpen ? "关战报" : "战报")
				.Bg(s.LogOpen ? EgoColor.FromHex("#2E537D") : BtnSurface).Border(1.3f, s.LogOpen ? ColorSelf : BtnBorder).Pad(5f).Clicked())
			{
				s.LogOpen = !s.LogOpen;
				if (s.LogOpen) s.PileModalOpen = false;
			}
			bool hasHoldOverride = !string.IsNullOrEmpty(s.ChainHoldOverride);
			EgoColor chainBg = hasHoldOverride
				? EgoColor.FromHex("#85222E")
				: s.ChainMode.ToLowerInvariant() switch
				{
					"on" => EgoColor.FromHex("#8F6416"),
					"off" => EgoColor.FromHex("#3A455A"),
					_ => EgoColor.FromHex("#1D5E7E"),
				};
			EgoColor chainBorder = hasHoldOverride
				? EgoColor.FromHex("#FF7B85")
				: s.ChainMode.ToLowerInvariant() switch
				{
					"on" => BorderGold,
					"off" => EgoColor.FromHex("#8A9AB8"),
					_ => ColorSelf,
				};
			string chainLabel = hasHoldOverride ? $"连锁:{s.ChainHoldOverride}" : $"连锁:{s.ChainMode.ToUpperInvariant()}";
			if (ui.Button("btn_chain", chainLabel).Bold().Bg(chainBg).Border(1.4f, chainBorder).Pad(5f).Clicked())
				cb.EmitHudAction("cycle_chain");
			if (ui.Button("btn_spd", s.IsFast ? "2x" : "1x").Bold()
				.Bg(s.IsFast ? EgoColor.FromHex("#6B4E18") : BtnSurface).Border(1.3f, s.IsFast ? BorderGold : BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("toggle_speed");
			if (ui.Button("btn_set", "设置").Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(5f).Clicked())
				s.SettingsOpen = !s.SettingsOpen;
		}
	}

	private static void RenderBottomHud(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		// Self LP plate (bottom-left) + optional MDPro3 turn countdown clock
		using (ui.Row("self_plate")
			.Position(EgoPosition.Fixed).Inset(vpH - 74f, 16f).Width(332f).Height(58f).Pad(10f, 14f).Gap(10f)
			.Bg(BgGlass).Border(1.8f, BorderCyan).Radius(8f).Chamfer(0f, 12f, 0f, 0f).Shadow(0f, 6f, 18f).CapturePointer())
		{
			using (ui.Column("self_info").Grow(1f).Gap(3f))
			{
				using (ui.Row("self_hdr").Gap(6f).Align(EgoAlign.Center))
				{
					string selfTitle = s.HasExternalEraScript
						? $"{s.SelfName} [{s.PlayerGenderLabel}] · ♥{s.AriaFavor}"
						: $"{s.SelfName} [{s.PlayerGenderLabel}]";
					ui.Label("self_name", selfTitle).FontSize(13f).Color(BorderGold).Grow(1f);
					if (s.RemainingTimeSeconds >= 0)
					{
						bool lowTime = s.RemainingTimeSeconds <= 30;
						using (ui.Row("time_pill").Pad(1f, 6f).Bg(lowTime ? EgoColor.FromHex("#7D1F28") : EgoColor.FromHex("#1D3856"))
							.Border(1f, lowTime ? EgoColor.FromHex("#FF7680") : ColorSelf).Radius(5f))
						{
							ui.Label("time_txt", $"{s.RemainingTimeSeconds}s").Bold().FontSize(11.5f).Color(lowTime ? EgoColor.FromHex("#FFD2D6") : ColorSelf);
						}
					}
				}
				ui.ProgressBar("self_lp_bar", Math.Clamp(s.SelfLpDisplay / 8000f, 0f, 1f)).Height(7f).Fill(ColorSelf);
			}
			ui.Label("self_lp_num", $"{(int)MathF.Round(s.SelfLpDisplay)}").Bold().FontSize(22f).Color(ColorSelf);
			if (s.SelfLpDeltaTimer > 0f)
				ui.Label("self_delta", s.SelfLpDeltaText).Bold().FontSize(14f).Color(s.SelfLpDeltaHeal ? ColorHeal : ColorOpp);
		}

		// Self Quick Pile Bar (bottom-right above action buttons — highlights with gold when Extra/GY/Banished has playable actions!)
		using (ui.Row("self_piles")
			.Position(EgoPosition.Fixed).Inset(vpH - 104f, vpW - 394f).Width(378f).Height(36f).Gap(5f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center))
		{
			if (ui.Button("self_deck", $"卡组:{s.SelfDeckCount}").Bg(EgoColor.FromHex("#243E63")).Border(1.3f, BtnBorder).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:self:DECK");
			if (ui.Button("self_ex", s.SelfExtraActionable ? $"✦额外:{s.SelfExtraCount}" : $"额外:{s.SelfExtraCount}")
				.Bg(s.SelfExtraActionable ? EgoColor.FromHex("#8F6416") : EgoColor.FromHex("#2E4274"))
				.Border(1.4f, s.SelfExtraActionable ? ColorLime : EgoColor.FromHex("#7FA2F0")).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:self:EX");
			if (ui.Button("self_gy", s.SelfGraveActionable ? $"✦墓地:{s.SelfGraveCount}" : $"墓地:{s.SelfGraveCount}")
				.Bg(s.SelfGraveActionable ? EgoColor.FromHex("#8F6416") : (s.SelfGraveCount > 0 ? EgoColor.FromHex("#54307D") : BtnSurface))
				.Border(1.4f, s.SelfGraveActionable ? ColorLime : (s.SelfGraveCount > 0 ? EgoColor.FromHex("#C294FF") : BtnBorder)).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:self:GY");
			if (ui.Button("self_ban", s.SelfBanishedActionable ? $"✦除外:{s.SelfBanishedCount}" : $"除外:{s.SelfBanishedCount}")
				.Bg(s.SelfBanishedActionable ? EgoColor.FromHex("#8F6416") : (s.SelfBanishedCount > 0 ? EgoColor.FromHex("#7A2C54") : BtnSurface))
				.Border(1.4f, s.SelfBanishedActionable ? ColorLime : (s.SelfBanishedCount > 0 ? EgoColor.FromHex("#F288BF") : BtnBorder)).Pad(5f).Clicked())
				cb.EmitHudAction("open_pile:self:BAN");
		}

		// Quick Action cluster (bottom-right)
		using (ui.Row("bottom_actions")
			.Position(EgoPosition.Fixed).Inset(vpH - 58f, vpW - 318f).Width(302f).Height(44f).Gap(6f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center))
		{
			if (ui.Button("btn_talk", "伙伴对话").Bold().Bg(EgoColor.FromHex("#613E7A")).Border(1.4f, EgoColor.FromHex("#C896F0")).Pad(6f).Clicked())
				cb.EmitHudAction("gal_talk");
			if (ui.Button("btn_auto", "托管步进").Bold().Bg(BtnSurface).Border(1.4f, BtnBorder).Pad(6f).Clicked())
				cb.EmitHudAction("auto_step");
			if (ui.Button("btn_pause", s.IsPaused ? "继续" : "暂停").Bold()
				.Bg(s.IsPaused ? PrimaryBtnBg : BtnSurface).Border(1.4f, s.IsPaused ? PrimaryBtnBorder : BtnBorder).Pad(6f).Clicked())
				cb.EmitHudAction("toggle_pause");
		}
	}

	private static void RenderChainStackOverlay(EgoUi ui, DuelHudState s)
	{
		bool hasActive = s.ActiveChains.Count > 0;
		bool hasSolveFlash = s.ChainSolveTimer > 0f && s.SolvingChainIndex > 0;
		if (!hasActive && !hasSolveFlash) return;

		float vpW = ui.Input.ViewportSize.X;
		float w = MathF.Min(720f, vpW - 140f);
		EgoColor borderCol = s.ChainSolveNegated ? EgoColor.FromHex("#FF5263") : (hasSolveFlash ? ColorLime : BorderGold);

		using (ui.Row("chain_stack")
			.Position(EgoPosition.Fixed).Inset(58f, (vpW - w) * 0.5f).Width(w).Height(40f).Pad(4f, 12f).Gap(8f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(44)
			.Bg(EgoColor.FromRgba(10, 16, 30, 244)).Border(1.8f, borderCol).Radius(9f))
		{
			string hdrTxt = s.ChainSolveNegated
				? "✖ 连锁无效:"
				: (hasSolveFlash ? $"▶ 逆序结算 C{s.SolvingChainIndex}:" : $"连锁栈 ({s.ActiveChains.Count}):");
			ui.Label("ch_hdr", hdrTxt).Bold().FontSize(13f).Color(borderCol);

			if (hasActive)
			{
				for (int i = 0; i < s.ActiveChains.Count; i++)
				{
					var ch = s.ActiveChains[i];
					bool isSolvingThis = hasSolveFlash && ch.ChainIndex == s.SolvingChainIndex;
					using (ui.Key(ch.ChainIndex))
					using (ui.Row("ch_pill").Pad(3f, 7f).Gap(5f).Align(EgoAlign.Center)
						.Bg(isSolvingThis
							? EgoColor.FromRgba(78, 60, 16, 240)
							: (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase)
								? EgoColor.FromRgba(18, 48, 72, 230)
								: EgoColor.FromRgba(68, 22, 28, 230)))
						.Border(isSolvingThis ? 1.8f : 1.1f, isSolvingThis ? ColorLime : (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase) ? ColorSelf : ColorOpp))
						.Radius(6f))
					{
						if (ch.TextureId != 0)
							ui.Image("ch_img", ch.TextureId).Size(22f, 22f);
						EgoColor txtCol = isSolvingThis
							? ColorLime
							: (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase) ? ColorSelf : ColorOpp);
						ui.Label("c", $"[C{ch.ChainIndex}] {ch.CardName}").Bold().FontSize(12.5f).Color(txtCol);
					}
				}
			}
			else if (hasSolveFlash && !string.IsNullOrWhiteSpace(s.ChainSolveCardName))
			{
				ui.Label("ch_sol_only", $"[C{s.SolvingChainIndex}] {s.ChainSolveCardName}")
					.Bold().FontSize(13.5f).Color(s.ChainSolveNegated ? EgoColor.FromHex("#FF7B85") : ColorLime);
			}
		}
	}

	private static void RenderStepBanner(EgoUi ui, DuelHudState s)
	{
		if (s.BannerTimer <= 0f || string.IsNullOrWhiteSpace(s.BannerText))
			return;

		float vpW = ui.Input.ViewportSize.X;
		float total = MathF.Max(0.25f, s.BannerTotalDuration);
		float elapsed = Math.Clamp(total - s.BannerTimer, 0f, total);
		float inFrac = Math.Clamp(elapsed / MathF.Max(0.08f, total * 0.16f), 0f, 1f);
		float outFrac = Math.Clamp(s.BannerTimer / MathF.Max(0.10f, total * 0.22f), 0f, 1f);
		float inEase = 1f - (1f - inFrac) * (1f - inFrac);
		float outEase = 1f - (1f - outFrac) * (1f - outFrac);
		float slideOffsetX = (1f - inEase) * -120f + (1f - outEase) * 120f;
		float alpha = MathF.Min(inEase, outEase);

		float bw = 460f;
		float leftX = (vpW - bw) * 0.5f + slideOffsetX;
		float topY = s.ActiveChains.Count > 0 ? 96f : 66f;
		using (ui.Row("step_banner")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(bw).Height(38f).Pad(6f, 16f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(40)
			.Bg(EgoColor.FromFloats(0.07f, 0.12f, 0.20f, 0.92f * alpha))
			.Border(1.5f, EgoColor.FromFloats(0.91f, 0.77f, 0.42f, alpha))
			.Radius(8f).Chamfer(10f, 0f, 10f, 0f))
		{
			ui.Label("banner_txt", s.BannerText).Bold().FontSize(15f).Color(EgoColor.FromFloats(0.96f, 0.85f, 0.52f, alpha));
		}
	}

	private static void RenderBoardPromptBar(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		if (!s.BoardPromptVisible) return;

		float vpW = ui.Input.ViewportSize.X;
		float barW = MathF.Min(640f, vpW - 140f);
		using (ui.Row("board_prompt")
			.Position(EgoPosition.Fixed).Inset(104f, (vpW - barW) * 0.5f).Width(barW).Height(48f).Pad(6f, 14f).Gap(8f)
			.Align(EgoAlign.Center).ZIndex(45)
			.Bg(EgoColor.FromRgba(9, 14, 25, 248)).Border(2f, BorderGold).Radius(10f).CapturePointer())
		{
			ui.Label("bp_txt", s.BoardPromptText).Bold().FontSize(14.5f).Color(BorderGold).Grow(1f);
			if (s.BoardPromptCanSwitchList && ui.Button("bp_list", "列表视图").Bold()
				.Bg(BtnSurface).Border(1.4f, BtnBorder).Color(EgoColor.White).Pad(6f).Clicked())
				cb.EmitHudAction("switch_select_to_modal");
			if (s.BoardPromptShowConfirm && ui.Button("bp_ok", s.BoardPromptConfirmLabel).Bold()
				.Bg(s.BoardPromptConfirmEnabled ? PrimaryBtnBg : EgoColor.FromHex("#243045"))
				.Border(1.6f, s.BoardPromptConfirmEnabled ? PrimaryBtnBorder : EgoColor.FromHex("#526480"))
				.Color(s.BoardPromptConfirmEnabled ? ColorLime : ColorMuted).Pad(6f).Clicked())
			{
				if (s.BoardPromptConfirmEnabled) cb.EmitHudAction("board_confirm");
			}
			if (s.BoardPromptCancelIdx != -999 && ui.Button("bp_cancel", "取消").Bold()
				.Bg(EgoColor.FromHex("#3A4761")).Border(1.4f, EgoColor.FromHex("#8FA5C9")).Color(EgoColor.White).Pad(6f).Clicked())
				cb.SubmitSingle(s.BoardPromptId, s.BoardPromptCancelIdx);
		}
	}

	private static void RenderContextMenu(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float x = Math.Clamp(s.ContextAnchor.X - 95f, 12f, MathF.Max(12f, ui.Input.ViewportSize.X - 210f));
		float y = Math.Clamp(s.ContextAnchor.Y - 120f, 64f, MathF.Max(64f, ui.Input.ViewportSize.Y - 220f));

		using (ui.Column("ctx_menu")
			.Position(EgoPosition.Fixed).Inset(y, x).Width(196f).Pad(10f).Gap(6f).ZIndex(80)
			.Bg(BgGlass).Border(1.5f, BorderGold).Radius(8f).Shadow(0f, 8f, 20f).CapturePointer())
		{
			ui.Label("ctx_title", s.ContextTitle).Bold().FontSize(13f).Color(BorderGold);
			for (int i = 0; i < s.ContextActions.Count; i++)
			{
				var act = s.ContextActions[i];
				using (ui.Key(act.ActionIndex))
				{
					// MDPro3 DuelButton color coding by action kind with crisp glowing border
					EgoColor btnBg = act.Kind switch
					{
						"activate" => EgoColor.FromHex("#926412"),
						"attack" => EgoColor.FromHex("#992428"),
						"summon" or "spsummon" or "flipsummon" or "pendulum_summon" => EgoColor.FromHex("#1A5F90"),
						"set" or "set_monster" or "set_spell" or "mset" or "sset" => EgoColor.FromHex("#553880"),
						"to_attack" or "to_defense" or "reposition" => EgoColor.FromHex("#1B6E6E"),
						_ => BtnSurface,
					};
					EgoColor btnBd = act.Kind switch
					{
						"activate" => BorderGold,
						"attack" => EgoColor.FromHex("#FF8086"),
						"summon" or "spsummon" or "flipsummon" or "pendulum_summon" => ColorSelf,
						"set" or "set_monster" or "set_spell" or "mset" or "sset" => EgoColor.FromHex("#BFA0F5"),
						_ => BtnBorder,
					};
					if (ui.Button("act", act.Verb).Bold().Bg(btnBg).Border(1.5f, btnBd).Color(EgoColor.White).Pad(7f).Clicked())
					{
						s.ContextVisible = false;
						cb.SubmitSingle(s.ContextPromptId, act.ActionIndex);
					}
				}
			}
		}
	}

	private static void RenderPhaseModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		using (ui.Column("phase_modal")
			.Position(EgoPosition.Fixed).Inset(70f, (vpW - 360f) * 0.5f).Width(360f).Pad(14f).Gap(8f).ZIndex(90)
			.Bg(BgGlass).Border(1.5f, BorderCyan).Radius(10f).Shadow(0f, 10f, 24f).CapturePointer())
		{
			ui.Label("pm_hdr", "切换阶段 (Phase Transition)").Bold().FontSize(15f).Color(BorderGold);
			using (ui.Row("pm_btns").Wrap().Gap(8f))
			{
				foreach (string ph in DuelHudState.PhaseOrder)
				{
					if (s.PhaseTransitions.TryGetValue(ph, out int actIdx))
					{
						if (ui.Button(ph, ph).Bg(BorderCyan).Pad(8f).Clicked())
						{
							s.PhaseModalOpen = false;
							cb.SubmitSingle(s.PhasePromptId, actIdx);
						}
					}
				}
			}
			if (ui.Button("pm_close", "关闭").Pad(6f).Clicked())
				s.PhaseModalOpen = false;
		}
	}

	private static readonly (string Key, string Label)[] GenderChoices =
	[
		("male", "男性"),
		("female", "女性"),
		("futanari", "扶她"),
		("genderless", "无性别"),
	];

	private static void RenderSettingsModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		const float mw = 636f;
		using (ui.Column("settings_modal")
			.Position(EgoPosition.Fixed).Inset(46f, (vpW - mw) * 0.5f).Width(mw).Pad(18f).Gap(9f).ZIndex(96)
			.Bg(EgoColor.FromRgba(9, 14, 25, 252)).Border(2f, BorderCyan).Radius(12f).Shadow(0f, 14f, 34f).CapturePointer())
		{
			ui.Label("set_title", "✦ EgoPro 启动器设置 · 外部素材导入 / 身份 / 卡组").Bold().FontSize(17f).Color(BorderGold);

			// 1. BYOD MDPro3 / YGOPro / .ypk 外部素材导入与挂载区（启动器打包后零门槛导入）
			EgoColor extBorder = s.HasExternalData ? EgoColor.FromHex("#3CD099") : EgoColor.FromHex("#4EA8DE");
			using (ui.Column("ext_mount_box").Pad(10f, 12f).Gap(6f)
				.Bg(EgoColor.FromRgba(14, 23, 39, 245)).Border(1.4f, extBorder).Radius(8f))
			{
				using (ui.Row("ext_hdr").Gap(8f).Align(EgoAlign.Center))
				{
					string badgeTxt = s.HasExternalData
						? $"◆ BYOD 外部素材已挂载：{s.ExternalClientKind}"
						: "◆ BYOD 外部素材（MDPro3 / YGOPro / .ypk）· 当前内置原创";
					ui.Label("eh_t", badgeTxt).Bold().FontSize(13.5f)
						.Color(s.HasExternalData ? ColorLime : BorderGold).Grow(1f);
				}

				ui.Label("set_mount", s.MountStatus).Width(mw - 62f).FontSize(12.2f).Color(EgoColor.FromHex("#D8E7FF"));
				if (!string.IsNullOrWhiteSpace(s.ExternalMountStats))
					ui.Label("set_ext_stats", s.ExternalMountStats).Width(mw - 62f).FontSize(11.8f).Color(ColorSelf);
				if (!string.IsNullOrWhiteSpace(s.ExternalMountFeedback))
					ui.Label("set_ext_fb", s.ExternalMountFeedback).Width(mw - 62f).FontSize(11.8f).Color(BorderGold);

				using (ui.Row("ext_actions").Wrap().Gap(6f).Align(EgoAlign.Center))
				{
					if (ui.Button("btn_pick_ext_dir", "选择 MDPro3 / YGOPro 目录...")
						.Bold().Bg(EgoColor.FromHex("#1D4E89")).Border(1.4f, EgoColor.FromHex("#74C7FF")).FontSize(12.5f).Pad(6f).Clicked())
						cb.EmitHudAction("pick_external_data_folder");

					if (ui.Button("btn_pick_ypk", "导入 .ypk / .zip 卡包...")
						.Bold().Bg(EgoColor.FromHex("#1D5C54")).Border(1.4f, EgoColor.FromHex("#5AE0C8")).FontSize(12.5f).Pad(6f).Clicked())
						cb.EmitHudAction("pick_external_archive");

					if (ui.Button("btn_rescan_ext", "重新扫描")
						.Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12.5f).Pad(6f).Clicked())
						cb.EmitHudAction("reload_external_data");

					if (s.HasExternalData &&
						ui.Button("btn_clear_ext", "恢复内置原创")
							.Bg(EgoColor.FromHex("#4B2A32")).Border(1.3f, EgoColor.FromHex("#E07A8C")).FontSize(12.5f).Pad(6f).Clicked())
						cb.EmitHudAction("clear_external_data");
				}
			}

			// 2. 玩家身份与四性别选择 + 本地化语种切换（自动持久化至 saves/launcher_settings.json）
			using (ui.Row("gender_row").Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("gl", $"{s.SelfName}性别:").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
				foreach (var (gKey, gLabel) in GenderChoices)
				{
					bool active = string.Equals(s.PlayerGender, gKey, StringComparison.OrdinalIgnoreCase);
					var gBtn = ui.Button($"g_{gKey}", gLabel).FontSize(12.5f).Pad(5f)
						.Bg(active ? PrimaryBtnBg : BtnSurface)
						.Border(1.4f, active ? PrimaryBtnBorder : BtnBorder)
						.Color(active ? ColorLime : EgoColor.White);
					if (active) gBtn.Bold();
					if (gBtn.Clicked())
					{
						s.PlayerGender = gKey;
						s.PlayerGenderLabel = gLabel;
						cb.EmitHudAction("set_player_gender:" + gKey);
					}
				}
			}

			using (ui.Row("locale_row").Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("ll", "本地化语种 (localization/):").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
				foreach (string loc in s.AvailableLocales.Take(5))
				{
					bool active = string.Equals(s.ActiveLocale, loc, StringComparison.OrdinalIgnoreCase);
					var lBtn = ui.Button($"loc_{loc}", loc).FontSize(12f).Pad(5f)
						.Bg(active ? EgoColor.FromHex("#5B3EA8") : BtnSurface)
						.Border(1.3f, active ? EgoColor.FromHex("#C8A8FF") : BtnBorder)
						.Color(EgoColor.White);
					if (active) lBtn.Bold();
					if (lBtn.Clicked())
					{
						s.ActiveLocale = loc;
						cb.EmitHudAction("set_locale:" + loc);
					}
				}
				if (ui.Button("btn_hot_reload", "热重载 F5").Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
					cb.EmitHudAction("hot_reload_project");
			}

			ui.Label("mon_gender_hint", "怪兽默认性别：无性别（可由外部 EraScript 项目覆写） · 外部脚本：" +
				(s.HasExternalEraScript ? "已挂载外部 EraScript 项目" : "纯净启动器模式（无内置剧情）"))
				.Width(mw - 38f).FontSize(11.8f).Color(ColorSelf);

			// 3. 卡组选择（支持上一套 / 下一套快速浏览挂载的 MDPro3 / YGOPro 卡组）
			string pName = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Name : "星光默认卡组";
			string bName = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Name : "试作型卡组";
			string pIdx = s.PlayerDecks.Count > 0 ? $"({s.SelectedPlayerDeckIdx + 1}/{s.PlayerDecks.Count})" : "";
			string bIdx = s.BotDecks.Count > 0 ? $"({s.SelectedBotDeckIdx + 1}/{s.BotDecks.Count})" : "";

			using (ui.Row("p_deck_row").Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("pl", $"我方卡组 {pIdx}: {pName}").FontSize(13f).Grow(1f);
				if (s.PlayerDecks.Count > 1)
				{
					if (ui.Button("p_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
						s.SelectedPlayerDeckIdx = (s.SelectedPlayerDeckIdx - 1 + s.PlayerDecks.Count) % s.PlayerDecks.Count;
					if (ui.Button("p_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
						s.SelectedPlayerDeckIdx = (s.SelectedPlayerDeckIdx + 1) % s.PlayerDecks.Count;
				}
			}
			using (ui.Row("b_deck_row").Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("bl", $"对手卡组 {bIdx}: {bName}").FontSize(13f).Grow(1f);
				if (s.BotDecks.Count > 1)
				{
					if (ui.Button("b_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
						s.SelectedBotDeckIdx = (s.SelectedBotDeckIdx - 1 + s.BotDecks.Count) % s.BotDecks.Count;
					if (ui.Button("b_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
						s.SelectedBotDeckIdx = (s.SelectedBotDeckIdx + 1) % s.BotDecks.Count;
				}
			}

			// 4. 合规与免费学习声明框
			using (ui.Column("notice_box").Pad(7f, 10f).Gap(2f)
				.Bg(EgoColor.FromRgba(14, 22, 38, 240)).Border(1.2f, EgoColor.FromRgba(233, 196, 106, 150)).Radius(7f))
			{
				ui.Label("nt_hdr", "✦ 合规声明（仅供学习与免费游玩 · 配置保存在 saves/launcher_settings.json）").Bold().FontSize(12f).Color(BorderGold);
				ui.Label("nt_body", s.LauncherNotice).Width(mw - 60f).FontSize(11.6f).Color(EgoColor.FromHex("#DCEAFF"));
			}

			using (ui.Row("set_btns").Gap(8f).Justify(EgoJustify.End))
			{
				if (ui.Button("btn_restart", "✓ 应用并开始 1v1").Bold().Bg(PrimaryBtnBg).Border(1.6f, PrimaryBtnBorder).Color(ColorLime).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
					string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
					cb.StartDuel(pid, bid, false);
				}
				if (ui.Button("btn_spectate", "AI 观战").Bold().Bg(BtnSurface).Border(1.4f, BtnBorder).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
					string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
					cb.StartDuel(pid, bid, true);
				}
				if (ui.Button("btn_surrender", "投降").Bold().Bg(EgoColor.FromHex("#8F262C")).Border(1.4f, EgoColor.FromHex("#FF8086")).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					cb.EmitHudAction("surrender");
				}
				if (ui.Button("btn_close_set", "关闭").Bold().Bg(BtnSurface).Border(1.4f, BtnBorder).Pad(8f).Clicked())
					s.SettingsOpen = false;
			}
		}
	}

	private static void RenderInspectorDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.InspectorSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float leftX = -348f + (16f - (-348f)) * ease;
		const float drawerW = 336f;
		using (ui.Column("inspector_drawer")
			.Position(EgoPosition.Fixed).Inset(76f, leftX).Width(drawerW).Height(MathF.Max(280f, vpH - 164f)).Pad(12f).Gap(8f).ZIndex(60)
			.Bg(BgGlass).Border(1.5f, BorderCyan).Radius(10f).Shadow(0f, 8f, 20f).CapturePointer())
		{
			using (ui.Row("insp_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("insp_title", s.CardTitle).Bold().FontSize(16f).Color(BorderGold).Grow(1f);
				if (s.CardArtTextureId != 0 && ui.Button("insp_zoom", "大图").Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(4f).Clicked())
					s.CardDetailLightboxOpen = true;
				if (ui.Button("insp_x", "X").Bg(EgoColor.FromHex("#3D2B3D")).Border(1.3f, EgoColor.FromHex("#B87A90")).Pad(4f).Clicked())
					s.InspectorOpen = false;
			}
			using (ui.Row("insp_top").Gap(10f).Shrink(0f).Align(EgoAlign.Start))
			{
				if (s.CardArtTextureId != 0)
				{
					bool isSq = s.CardArtAspect >= 0.85f;
					float artW = isSq ? 136f : 112f;
					float artH = isSq ? 136f : 162f;
					using (ui.Div("insp_art_frame").Size(artW + 8f, artH + 8f).Pad(4f).Shrink(0f)
						.Bg(DuelHudPrompts.GetCardFrameBg(s.CardArtType))
						.Border(1.5f, DuelHudPrompts.GetCardFrameBorder(s.CardArtType)).Radius(6f))
					{
						if (ui.Image("insp_art", s.CardArtTextureId).Size(artW, artH).Interactive().Clicked())
							s.CardDetailLightboxOpen = true;
					}
				}

				float statColW = s.CardArtTextureId != 0 ? (drawerW - 24f - (s.CardArtAspect >= 0.85f ? 150f : 126f)) : (drawerW - 24f);
				using (ui.Column("insp_stats").Width(statColW).Gap(6f))
				{
					ui.Label("insp_meta", s.CardMeta).Width(statColW).FontSize(12.5f).Color(ColorSelf);
					if (!string.IsNullOrWhiteSpace(s.CardStatBadge))
					{
						// MDPro3 CardDescription stat diff coloring: cyan=buffed, red=debuffed, gold=base
						EgoColor statCol = s.CardStatTrend > 0
							? EgoColor.FromHex("#4CEBFF")
							: (s.CardStatTrend < 0 ? EgoColor.FromHex("#FF5C5C") : BorderGold);
						ui.Label("insp_atkdef", s.CardStatBadge).Bold().Width(statColW).FontSize(14.5f).Color(statCol);
					}
					if (s.CardArtTextureId != 0 && ui.Button("insp_detail_btn", "放大查看卡图").Bold()
						.Bg(PrimaryBtnBg).Border(1.4f, PrimaryBtnBorder).Color(EgoColor.White).Pad(6f).Clicked())
						s.CardDetailLightboxOpen = true;
				}
			}
			using (ui.Scroll("insp_desc_scroll").Grow(1f).Pad(2f))
			{
				ui.Label("insp_desc", s.CardDesc).Width(drawerW - 30f).FontSize(14f).Color(EgoColor.FromHex("#ECF2FC"));
			}
		}
	}

	/// <summary>
	/// MDPro3 CardDescription.ShowDetail(): Full HD enlarged card preview Lightbox (aspect-accurate 1:1 / 59:86 art + top-aligned scrollable text).
	/// </summary>
	private static void RenderCardDetailLightbox(EgoUi ui, DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float mw = MathF.Min(860f, vpW - 80f);
		float mh = MathF.Min(490f, vpH - 110f);
		bool isSq = s.CardArtAspect >= 0.85f;
		float artW = isSq ? 380f : 292f;
		float artH = isSq ? 380f : 424f;
		float infoW = MathF.Max(260f, mw - 36f - (s.CardArtTextureId != 0 ? (artW + 24f) : 0f));

		using (ui.Row("detail_lightbox")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.5f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(18f).Gap(18f).ZIndex(98)
			.Align(EgoAlign.Stretch)
			.Bg(EgoColor.FromRgba(10, 16, 28, 248)).Border(2f, BorderGold).Radius(12f).Chamfer(0f, 18f, 0f, 0f).Shadow(0f, 16f, 36f).CapturePointer())
		{
			if (s.CardArtTextureId != 0)
			{
				using (ui.Column("lb_art_col").Width(artW + 12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				using (ui.Div("lb_art_frame").Size(artW + 12f, artH + 12f).Pad(6f)
					.Bg(DuelHudPrompts.GetCardFrameBg(s.CardArtType))
					.Border(2f, DuelHudPrompts.GetCardFrameBorder(s.CardArtType)).Radius(8f))
				{
					ui.Image("lb_art", s.CardArtTextureId).Size(artW, artH);
				}
			}

			using (ui.Column("lb_info").Width(infoW).Grow(1f).Gap(10f))
			{
				using (ui.Row("lb_hdr").Gap(8f).Shrink(0f).Align(EgoAlign.Center))
				{
					ui.Label("lb_title", s.CardTitle).Bold().FontSize(21f).Color(BorderGold).Grow(1f);
					if (ui.Button("lb_close", "关闭 (ESC)").Pad(6f).Clicked())
						s.CardDetailLightboxOpen = false;
				}
				ui.Label("lb_meta", s.CardMeta).Width(infoW).FontSize(14f).Color(ColorSelf);
				if (!string.IsNullOrWhiteSpace(s.CardStatBadge))
				{
					EgoColor statCol = s.CardStatTrend > 0
						? EgoColor.FromHex("#4CEBFF")
						: (s.CardStatTrend < 0 ? EgoColor.FromHex("#FF5C5C") : BorderGold);
					ui.Label("lb_stats", s.CardStatBadge).Bold().Width(infoW).FontSize(17f).Color(statCol);
				}
				using (ui.Scroll("lb_desc_scroll").Grow(1f).Pad(4f)
					.Bg(EgoColor.FromRgba(16, 24, 40, 190)).Border(1f, EgoColor.FromRgba(78, 168, 222, 85)).Radius(6f))
				{
					ui.Label("lb_desc", s.CardDesc).Width(infoW - 14f).FontSize(15.5f).Color(EgoColor.FromHex("#F1F5FD"));
				}
			}
		}
	}

	/// <summary>
	/// MDPro3 / Master Duel style right-side CardList drawer:
	/// Never blocks the center 3D duel field or left Card Inspector; supports 1-col / 3-col toggle & instant zone switching.
	/// </summary>
	private static void RenderCardListDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float drawerW = s.PileThreeCol ? 396f : 176f;
		float drawerH = MathF.Max(280f, vpH - 180f);
		float targetX = MathF.Max(16f, vpW - drawerW - 14f);
		float t = Math.Clamp(s.PileSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;

		using (ui.Column("pile_drawer")
			.Position(EgoPosition.Fixed).Inset(62f, leftX).Size(drawerW, drawerH).Pad(10f).Gap(8f).ZIndex(65)
			.Bg(BgGlass).Border(1.5f, BorderGold).Radius(10f).Chamfer(12f, 0f, 0f, 0f).Shadow(0f, 8f, 22f).CapturePointer())
		{
			using (ui.Row("pm_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("pm_title", s.PileTitle).Bold().FontSize(15.5f).Color(BorderGold).Grow(1f);
				if (ui.Button("pm_layout", s.PileThreeCol ? "1列" : "3列").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(4f).Clicked())
					s.PileThreeCol = !s.PileThreeCol;
				if (ui.Button("pm_close_x", "X").Bold().Bg(EgoColor.FromHex("#3D2B3D")).Border(1.3f, EgoColor.FromHex("#B87A90")).Pad(4f).Clicked())
					s.PileModalOpen = false;
			}

			if (s.PileThreeCol && !string.IsNullOrWhiteSpace(s.PileSubtitle))
				ui.Label("pm_sub", s.PileSubtitle).FontSize(11.5f).Color(ColorMuted).Shrink(0f);

			// Quick zone switcher pills (MDPro3 / YGOPro2 style — crisp elevated borders)
			using (ui.Row("pm_tabs").Wrap().Shrink(0f).Gap(4f))
			{
				RenderPileTab(ui, s, "self:GY", $"墓{s.SelfGraveCount}", in cb);
				RenderPileTab(ui, s, "self:BAN", $"除{s.SelfBanishedCount}", in cb);
				RenderPileTab(ui, s, "self:EX", $"额{s.SelfExtraCount}", in cb);
				RenderPileTab(ui, s, "self:DECK", $"主{s.SelfDeckCount}", in cb);
				RenderPileTab(ui, s, "oppo:GY", $"敌墓{s.OppGraveCount}", in cb);
				RenderPileTab(ui, s, "oppo:BAN", $"敌除{s.OppBanishedCount}", in cb);
				RenderPileTab(ui, s, "oppo:EX", $"敌额{s.OppExtraCount}", in cb);
			}

			using (ui.Scroll("pm_scroll").Grow(1f).Gap(6f))
			{
				if (s.PileItems.Count == 0)
				{
					string emptyMsg = s.ActivePileKey == "oppo:EX"
						? "对手额外卡组暂无表侧公开卡片（战争迷雾保护）。"
						: "该区域当前没有卡片。";
					ui.Label("pm_empty", emptyMsg).FontSize(13f).Color(ColorMuted);
				}
				else
				{
					// MDPro3 CardList renders Graveyard/Banished newest-on-top; Extra/Deck in order
					bool reverseOrder = s.ActivePileKey.EndsWith(":GY", StringComparison.Ordinal) ||
										s.ActivePileKey.EndsWith(":BAN", StringComparison.Ordinal);
					var cols = s.PileThreeCol ? EgoGridTemplate.RepeatFr(3) : EgoGridTemplate.RepeatFr(1);
					bool isSelfActionablePile = s.ActivePileKey is "self:EX" or "self:GY" or "self:BAN";
					using (ui.Grid("pm_grid", cols).Gap(6f))
					{
						for (int n = 0; n < s.PileItems.Count; n++)
						{
							int idx = reverseOrder ? (s.PileItems.Count - 1 - n) : n;
							var item = s.PileItems[idx];
							int cardCode = item.CardData.ContainsKey("code") ? item.CardData["code"].AsInt32() : 0;
							List<DuelHudState.ContextAction>? cardActs = null;
							bool hasActions = isSelfActionablePile && cardCode > 0 && s.PileActionsByCode.TryGetValue(cardCode, out cardActs) && cardActs is { Count: > 0 };

							EgoColor cardBg = DuelHudPrompts.GetCardFrameBg(item.CardType, item.IsHidden);
							EgoColor cardBorder = hasActions
								? ColorLime
								: DuelHudPrompts.GetCardFrameBorder(item.CardType, item.IsHidden);

							using (ui.Key(idx))
							using (var cardTile = ui.Column("pile_card").Pad(5f).Gap(4f).Align(EgoAlign.Center).Interactive()
								.Bg(cardBg).Border(hasActions ? 2.5f : 1.6f, cardBorder).Radius(7f))
							{
								bool imgHovered = false;
								bool imgClicked = false;
								if (item.TextureId != 0)
								{
									bool isSq = item.TextureAspect >= 0.85f;
									float cw = s.PileThreeCol ? (isSq ? 102f : 90f) : (isSq ? 132f : 112f);
									float ch = s.PileThreeCol ? (isSq ? 102f : 130f) : (isSq ? 132f : 160f);
									using (ui.Div("pile_art_bg").Size(cw + 4f, ch + 4f).Pad(2f)
										.Bg(EgoColor.FromRgba(6, 10, 18, 232)).Border(1.1f, cardBorder).Radius(4f))
									{
										var ih = ui.Image("art", item.TextureId).Size(cw, ch).Interactive();
										imgHovered = ih.Hovered();
										imgClicked = ih.Clicked();
									}
								}

								// Clean borderless nameplate integrated directly into card frame (NO ugly dark button box!)
								float lblW = s.PileThreeCol ? 104f : 138f;
								using (ui.Column("pile_name_band").Width(lblW).Pad(3f, 3f).Gap(2f).Align(EgoAlign.Center)
									.Bg(EgoColor.FromRgba(6, 10, 18, 118)).Radius(4f))
								{
									ui.Label("card_name", item.Name).Bold().Width(lblW - 4f).FontSize(s.PileThreeCol ? 12.5f : 14f).Color(EgoColor.White);
									if (!string.IsNullOrEmpty(item.Meta))
										ui.Label("meta", item.Meta).Bold().Width(lblW - 4f).FontSize(11.5f).Color(EgoColor.FromHex("#FFE89C"));
								}

								bool hoveredAnywhere = cardTile.ContainsPointer() || imgHovered;
								bool clickedAnywhere = imgClicked || cardTile.Clicked();
								if (hoveredAnywhere || clickedAnywhere)
								{
									s.InspectorOpen = true;
									cb.InspectCard(item.CardData);
								}

								if (hasActions && cardActs is not null)
								{
									for (int a = 0; a < cardActs.Count; a++)
									{
										var act = cardActs[a];
										using (ui.Key(act.ActionIndex))
										{
											bool isAct = act.Kind == "activate";
											EgoColor actBg = isAct ? EgoColor.FromHex("#9B6C12") : PrimaryBtnBg;
											EgoColor actBd = isAct ? ColorLime : PrimaryBtnBorder;
											if (ui.Button("pile_act", act.Verb).Bold().Bg(actBg).Border(1.5f, actBd).Color(ColorLime).Pad(4f).Clicked())
											{
												s.PileModalOpen = false;
												cb.SubmitSingle(s.PileActionPromptId, act.ActionIndex);
											}
										}
									}
								}
							}
						}
					}
				}
			}
		}
	}

	private static void RenderPileTab(EgoUi ui, DuelHudState s, string zoneKey, string label, in Callbacks cb)
	{
		bool active = string.Equals(s.ActivePileKey, zoneKey, StringComparison.Ordinal);
		var btn = ui.Button(zoneKey, label).Pad(4f)
			.Bg(active ? EgoColor.FromHex("#1D6F9E") : BtnSurface)
			.Border(1.3f, active ? ColorLime : BtnBorder)
			.Color(active ? EgoColor.White : EgoColor.FromHex("#DDE9FA"));
		if (active) btn.Bold();
		if (btn.Clicked()) cb.EmitHudAction("open_pile:" + zoneKey);
	}

	/// <summary>
	/// MDPro3 DuelLog drawer: controller blue/red side stripe, Turn/Phase bands, chain indentation, and card art thumbnails.
	/// </summary>
	private static void RenderLogDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.LogSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float targetX = vpW - 356f;
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;
		using (ui.Column("log_drawer")
			.Position(EgoPosition.Fixed).Inset(62f, leftX).Width(342f).Height(MathF.Max(280f, vpH - 180f)).Pad(10f).Gap(8f).ZIndex(60)
			.Bg(BgGlass).Border(1.5f, BorderCyan).Radius(10f).Chamfer(12f, 0f, 0f, 0f).CapturePointer())
		{
			using (ui.Row("log_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("log_title", $"决斗战报 ({s.LogItems.Count})").Bold().FontSize(15f).Color(BorderGold).Grow(1f);
				if (ui.Button("log_x", "X").Pad(4f).Clicked()) s.LogOpen = false;
			}

			EgoVirtualList.Render(ui, "log_vlist", s.LogItems.Count, 54f, MathF.Max(180f, vpH - 246f), (s.LogItems, cb.InspectCard, s), static (u, idx, st) =>
			{
				var item = st.LogItems[idx];
				if (item.IsHeader)
				{
					using (u.Row("lh").Height(28f).Pad(4f, 8f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(44, 54, 72, 230)).Border(1f, BorderGold).Radius(6f))
					{
						u.Label("lht", item.CardTitle).Bold().FontSize(12f).Color(BorderGold);
					}
					return;
				}

				bool isSelf = string.Equals(item.Side, "self", StringComparison.OrdinalIgnoreCase);
				EgoColor stripeCol = isSelf ? ColorSelf : ColorOpp;
				float indentPad = item.IsChainIndent ? 16f : 0f;

				using (u.Row("lr").Height(50f).Gap(6f).Align(EgoAlign.Center))
				{
					if (indentPad > 0f)
						u.Div("ind").Width(indentPad).Dispose();

					u.Div("stripe").Width(4f).Height(44f).Bg(stripeCol).Radius(2f).Dispose();

					if (item.TextureId != 0)
					{
						bool isSq = item.TextureAspect >= 0.85f;
						u.Image("lart", item.TextureId).Size(isSq ? 44f : 32f, isSq ? 44f : 46f);
					}

					string line = string.IsNullOrEmpty(item.ZoneTag)
						? $"{item.CardTitle} · {item.Summary}"
						: $"[{item.ZoneTag}] {item.CardTitle} · {item.Summary}";
					var btn = u.Button("l", line).Pad(4f).Grow(1f);
					if (btn.Clicked() && item.CardData.Count > 0)
					{
						st.s.InspectorOpen = true;
						st.InspectCard(item.CardData);
					}
				}
			});
		}
	}
}
