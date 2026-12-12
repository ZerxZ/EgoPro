using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

public static partial class MainLobbyViews
{
	private readonly record struct DuelModeDescriptor(string Key, string Code, string Title, string Desc, string Tab);

	private const int DuelModeCount = 4;
	private static DuelModeDescriptor GetDuelMode(int index) => index switch
	{
		1 => new("match_bo3", "BO3", ViewText.Get("ui.lobby.main_lobby.duel_mode.3"),
			ViewText.Get("ui.lobby.main_lobby.duel_mode.4"), ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.short_title.2")),
		2 => new("tag_2v2", "2v2", ViewText.Get("ui.lobby.main_lobby.duel_mode.5"),
			ViewText.Get("ui.lobby.main_lobby.duel_mode.6"), ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.short_title.3")),
		3 => new("spectate", "AI", ViewText.Get("ui.lobby.main_lobby.duel_mode.7"),
			ViewText.Get("ui.lobby.main_lobby.duel_mode.8"), ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.short_title.4")),
		_ => new("single_1v1", "1v1", ViewText.Get("ui.lobby.main_lobby.duel_mode"),
			ViewText.Get("ui.lobby.main_lobby.duel_mode.2"), ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.short_title")),
	};

	private static void RenderDuelModeHubScreen(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		var vp = ui.Input.ViewportSize;
		float pad = vp.X < 900 ? 12 : 24;
		float top = s.SafeTop + 8;
		float left = s.SafeLeft + pad;
		float width = MathF.Min(1760, vp.X - left - s.SafeRight - pad);
		float y = top + 60 + pad;
		float h = vp.Y - y - pad - s.SafeBottom;
		bool stack = h > width || (width < 760 && h > 590);
		bool large = host.UiFontScale >= 1.5f;
		float x = left + (vp.X - left - s.SafeRight - pad - width) / 2;
		float artW = stack ? width : MathF.Floor((width - pad) * 0.56f);
		float artH = stack ? MathF.Min(width * 0.96f, h * 0.51f) : h;

		using var root = ui.Column("duel_hub_root").Position(EgoPosition.Fixed).Inset(0, 0).Size(vp.X, vp.Y)
			.ZIndex(70).Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f).CapturePointer();
		CyberTokens.RenderCyberBackdrop(ui, vp.X, vp.Y, "dh_bg");
		var actions = cb;
		RenderSubscreenHeader(ui, "dh", ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen"), vp.X, left, top,
			onBack: () => s.NavigateBack(), rightExtra: () =>
			{
				string engine = DuelEngineOptions.Label(s.OcgEngine);
				string caption = large || width < 900 ? engine :
					ViewText.Format("ui.lobby.main_lobby.duel_mode_hub_screen.dh_lc2", ("eng_lbl", engine));
				if (CyberPrimitives.OvalPillButton(ui, "dh_eng", caption, 0, 44, fontSize: 13, icon: CyberIcon.ChevronDown))
					actions.EmitLobbyAction("open_engine_picker");
				string label = width < 720 || large ? "" : ViewText.Get("ui.lobby.main_lobby.duel_mode_hub_screen.dh_set");
				if (CyberLobbyWidgets.TopIconAction(ui, "dh_set", CyberIcon.Settings, label, 56))
					actions.OpenSettings();
			});
		s.SelectedDuelModeIdx = Math.Clamp(s.SelectedDuelModeIdx, 0, DuelModeCount - 1);
		using (ui.Div("dh_left").Position(EgoPosition.Absolute).Inset(y, x).Size(artW, artH))
			RenderDuelShowcase(ui, s, artW, artH, large, host.ReducedMotion || host.LowEffectsMode, in cb);
		float boardW = stack ? width : width - artW - pad;
		float boardH = stack ? h - artH - pad : h;
		using (ui.Div("dh_right").Position(EgoPosition.Absolute).Inset(stack ? y + artH + pad : y, stack ? x : x + artW + pad)
			.Size(boardW, boardH))
			RenderDuelLineup(ui, s, boardW, boardH, large, in cb);
	}

	private static void RenderDuelShowcase(EgoUi ui, MainLobbyState s, float w, float h, bool large, bool still, in Callbacks cb)
	{
		bool compact = h < 450;
		bool tall = h > 1050;
		float tabs = compact ? 62 : tall ? 134 : large ? 106 : 86;
		float artH = h - tabs - 14;
		var mode = GetDuelMode(s.SelectedDuelModeIdx);
		using (ui.Div("dh_hero").Position(EgoPosition.Absolute).Inset(0, 0).Size(w, artH)
			.Bg(Navy).Chamfer(12, 12, 32, 12).Overflow(EgoOverflow.Hidden))
		{
			Cover(ui, "stage", Entry("duel_showcase." + mode.Key)?.Art ?? Entry("duel_showcase")?.Art ?? "bg:duel_partners", w, artH, in cb);
			bool detail = artH > (large ? 390 : 230) && w > (large ? 620 : 380);
			float band = (detail ? 106 : 62) * (large || tall ? 1.42f : 1);
			using var caption = ui.Column("caption").Position(EgoPosition.Absolute).Inset(artH - band, 0)
				.Size(w, band).Justify(EgoJustify.Center).Pad(0, 22).Gap(3).Bg(Navy.WithAlpha(0.91f));
			using (ui.Row("name").Align(EgoAlign.Center).Gap(14))
			{
				ui.Label("code", mode.Code).DisplayFace().FontSize(large ? 21 : tall ? 40 : 30).Color(Highlight);
				ui.Label("title", mode.Title).Bold().FontSize(large ? 19 : tall ? 32 : 25).Color(EgoColor.White).Ellipsis(1);
			}
			if (detail)
				ui.Label("description", mode.Desc).FontSize(tall ? 24 : 16).Color(EgoColor.White).MaxWidth(w - 44).Ellipsis(1);
		}
		float gap = w < 640 ? 6 : 12;
		float itemW = (w - gap * (DuelModeCount - 1)) / DuelModeCount;
		using (ui.Row("dh_modes").Position(EgoPosition.Absolute).Inset(h - tabs, 0).Size(w, tabs).Gap(gap))
		{
			for (int i = 0; i < DuelModeCount; i++)
			{
				var item = GetDuelMode(i);
				bool selected = s.SelectedDuelModeIdx == i;
				using var tab = ui.Column($"dhm_{i}").Size(itemW, tabs - 7).Shrink(0).Align(EgoAlign.Center)
					.Justify(EgoJustify.Center).Chamfer(6, 6, 14, 6).Bg(selected ? Navy : Glass)
					.HoverBg(selected ? NavyHover : HoverIce).Interactive();
				if (ui.FocusRingVisible && tab.Result().Focused) tab.Border(3, CyberTokens.Accent);
				bool codeOnly = itemW < (large ? 145 : 80);
				if (!codeOnly && !compact && (!large || itemW > 190))
					ui.Label("code", item.Code).DisplayFace().FontSize(large ? 16 : tall ? 30 : 22).Color(selected ? Highlight : CyberTokens.CyanBright);
				var label = ui.Label("title", codeOnly ? item.Code : item.Tab).Bold().FontSize(tall ? 24 : 16)
					.MaxWidth(itemW - 8).Ellipsis(1).Color(selected ? EgoColor.White : Ink);
				if (codeOnly) label.DisplayFace();
				if (tab.Clicked()) s.SelectedDuelModeIdx = i;
			}
		}
		float indicator = still ? s.SelectedDuelModeIdx : s.DuelModeIndicator;
		using (ui.Div("dh_indicator").Position(EgoPosition.Absolute).Inset(h - 4, indicator * (itemW + gap))
			.Size(itemW, 4).Bg(CyberTokens.Accent).Radius(2)) { }
	}
}
