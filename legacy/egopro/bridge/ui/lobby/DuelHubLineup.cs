using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

public static partial class MainLobbyViews
{
	private static void RenderDuelLineup(EgoUi ui, MainLobbyState s, float w, float h, bool large, in Callbacks cb)
	{
		bool watch = s.SelectedDuelModeIdx == 3;
		bool tag = s.SelectedDuelModeIdx == 2 || watch && s.SpectateTag;
		bool compact = h < 480;
		bool tall = h > 1050;
		float gap = compact ? 8 : tall ? 24 : 14;
		float controlH = compact ? 46 : tall ? 88 : large ? 68 : 54;
		float startH = compact ? 54 : tall ? 128 : large ? 88 : 74;
		float teamH = (h - controlH - startH - 3 * gap) / 2;
		using var board = ui.Column("lineup").Size(w, h).Gap(gap);
		if (watch)
			RenderSpectateFormat(ui, s, w, controlH);
		else
		{
			string time = s.TurnTimerSeconds <= 0 ? ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.tm_txt") :
				ViewText.Format("ui.lobby.main_lobby.duel_mode_hub_screen.tm_txt.2", ("turn_timer_seconds", s.TurnTimerSeconds));
			if (CyberPrimitives.SubmenuRow(ui, "dh_cfg", ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_cfg"), w, controlH, rightHint: time))
				cb.OpenSettings();
		}
		float seatW = tag ? (w - gap) * 0.5f : w;
		using (ui.Row("team_a").Size(w, teamH).Gap(gap).Shrink(0))
		{
			string first = watch ? AiSeat(1) : ViewText.Get("ui.lobby.duel_hub.player");
			RenderDuelSeat(ui, s, "player", first, GetSelectedPlayerDeck(s), seatW, teamH, false, large, in cb);
			if (tag)
			{
				string partner = watch ? AiSeat(2) : ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_pt");
				RenderDuelSeat(ui, s, "partner", partner, PartnerDeck(s), seatW, teamH, false, large, in cb);
			}
		}
		using (ui.Row("team_b").Size(w, teamH).Gap(gap).Shrink(0))
		{
			string opponent = watch ? AiSeat(tag ? 3 : 2) : tag ? ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_bot1") :
				ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_bot1.2");
			RenderDuelSeat(ui, s, "bot1", opponent, GetSelectedBotDeck(s), seatW, teamH, true, large, in cb);
			if (tag)
			{
				string extra = watch ? AiSeat(4) : ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_bot2");
				RenderDuelSeat(ui, s, "bot2", extra, OpponentTwoDeck(s), seatW, teamH, true, large, in cb);
			}
		}
		using var start = ui.Row("dh_start_duel").Size(w, startH).Shrink(0).Align(EgoAlign.Center)
			.Justify(EgoJustify.Center).Gap(14).Bg(CyberTokens.Accent).HoverBg(CyberTokens.AccentHover)
			.Chamfer(12, 12, 24, 12).Interactive();
		if (ui.FocusRingVisible && start.Result().Focused) start.Border(3, Ink);
		CyberIcons.Render(ui, "icon", watch ? CyberIcon.Eye : CyberIcon.Swords, compact ? 24 : tall ? 46 : 30, CyberTokens.TextOnAccent);
		ui.Label("start", watch ? ViewText.Get("ui.lobby.duel_hub.watch") : ViewText.Get("ui.lobby.duel_hub.start"))
			.Bold().FontSize(compact ? 17 : tall ? 32 : 23).Color(CyberTokens.TextOnAccent).Ellipsis(1);
		if (start.Clicked()) LaunchCurrentModeDuel(s, in cb);
	}

	private static void RenderSpectateFormat(EgoUi ui, MainLobbyState s, float w, float h)
	{
		using var row = ui.Row("dh_format").Size(w, h).Shrink(0).Bg(Glass).Radius(8)
			.Pad(0, 6, 0, 14).Gap(6).Align(EgoAlign.Center);
		ui.Label("label", ViewText.Get("ui.lobby.duel_hub.formation")).Bold().FontSize(15).Grow(1).MinWidth(0).Ellipsis(1).Color(Ink);
		for (int i = 0; i < 2; i++)
		{
			bool tag = i == 1;
			bool active = tag == s.SpectateTag;
			using var button = ui.Row(tag ? "tag" : "single").Size(Math.Clamp(w * 0.24f, 64, 112), h - 2)
				.Align(EgoAlign.Center).Justify(EgoJustify.Center).Bg(active ? Navy : Glass)
				.HoverBg(active ? NavyHover : HoverIce).Radius(7).Interactive();
			if (ui.FocusRingVisible && button.Result().Focused) button.Border(3, CyberTokens.Accent);
			ui.Label("code", tag ? "2v2" : "1v1").DisplayFace().FontSize(18).Color(active ? Highlight : Ink);
			if (button.Clicked()) s.SpectateTag = tag;
		}
	}

	private static void RenderDuelSeat(EgoUi ui, MainLobbyState s, string seat, string role, DuelHudState.DeckItem? deck,
		float w, float h, bool opponent, bool large, in Callbacks cb)
	{
		bool tight = h < (large ? 158 : 110);
		float pad = w < 220 ? 9 : 16;
		bool tall = h > 450;
		float previewH = MathF.Min(tall ? MathF.Min(h * 0.68f, w * 0.72f) : 184, h - (large ? 142 : 92));
		string name = deck is null ? ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_bot1.3") :
			CyberDeckBoxCard.CleanDeckLabel(deck.Name);
		using var slot = ui.Column(seat).Size(w, h).Shrink(0).Pad(0, pad).Gap(tight ? 0 : tall ? 14 : 5)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Bg(Glass).HoverBg(HoverIce)
			.Chamfer(8, 8, 16, 8).Overflow(EgoOverflow.Hidden).Interactive();
		var state = slot.Result();
		if (state.Hovered || ui.FocusRingVisible && state.Focused) slot.Border(3, CyberTokens.Accent);
		using (ui.Div("stripe").Position(EgoPosition.Absolute).Inset(0, 0).Size(5, h)
			.Bg(opponent ? CyberTokens.CrimsonStripe : CyberTokens.Accent)) { }
		using (ui.Row("head").Width(w - pad * 2).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween))
		{
			ui.Label("role", role).Bold().FontSize(tight ? 13 : tall ? 25 : 16).Color(Ink).MaxWidth(w - pad * 2 - 22).Ellipsis(1);
			CyberIcons.Render(ui, "arrow", CyberIcon.ChevronRight, 18, CyberTokens.CyanBright);
		}
		if (previewH >= 42)
			CyberDeckBoxCard.RenderShowcaseGraphic(ui, "preview", w - pad * 2, previewH,
				CyberDeckBoxCard.ResolveDeckCaseColor(cb.GetCosmetics(), deck?.Id ?? "default"),
				deck?.PickupCodes ?? [], cb.ResolveCardArt);
		ui.Label("deck", name).Bold().FontSize(tight ? 14 : tall ? 26 : 18).MaxWidth(w - pad * 2).Ellipsis(1).Color(CyberTokens.CyanBright);
		if (slot.Clicked()) OpenEmbeddedDeckPicker(s, seat);
	}

	private static string AiSeat(int number) => ViewText.Format("ui.lobby.duel_hub.ai", ("seat", number));

	private static DuelHudState.DeckItem? PartnerDeck(MainLobbyState s) =>
		s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPartnerDeckIdx, 0, s.PlayerDecks.Count - 1)] : null;

	private static DuelHudState.DeckItem? OpponentTwoDeck(MainLobbyState s) =>
		s.BotDecks.Count > 0 ? s.BotDecks[Math.Clamp(s.SelectedOpp2DeckIdx, 0, s.BotDecks.Count - 1)] : null;
}
