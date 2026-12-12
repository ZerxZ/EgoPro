using EgoGui.Core;
using EgoPro.Backend.Content;

namespace EgoPro.GodotBridge.UI;

public static partial class MainLobbyViews
{
	// 标题与大厅共用明亮的舞台。仅背景出血，所有交互控件按安全区排版。
	internal static EgoColor Ink => EgoProThemes.Color("LobbyInk", CyberTokens.TextPrimary);
	internal static EgoColor Ocean => EgoProThemes.Color("LobbyOcean", CyberTokens.Accent);
	internal static EgoColor Sky => EgoProThemes.Color("LobbySky", EgoColor.FromHex("#ADD8E6"));
	internal static EgoColor Glass => EgoProThemes.Color("LobbyGlass", CyberTokens.PanelGlass);
	internal static EgoColor Navy => EgoProThemes.Color("LobbyNavy", EgoColor.FromHex("#153552F7"));
	private static EgoColor NavyHover => EgoColor.Lerp(Navy, Sky, 0.12f);
	internal static EgoColor Shade => EgoProThemes.Color("LobbyShade", EgoColor.FromHex("#123D6638"));
	internal static EgoColor HoverIce => EgoProThemes.Color("LobbyHoverIce", CyberTokens.PanelGlassHover);

	internal static EgoColor Highlight => EgoProThemes.Color("Highlight", EgoColor.FromHex("#FFE575"));

	private static void Cover(EgoUi ui, string id, string key, float w, float h, in Callbacks cb)
	{
		var (tex, aspect) = cb.ResolveStaticArt?.Invoke(key) ?? default;
		if (tex == 0 || aspect <= 0f) return;
		float dw = MathF.Max(w, h * aspect);
		float dh = dw / aspect;
		using (ui.Div(id).Position(EgoPosition.Absolute).Inset(0f, 0f).Size(w, h).Overflow(EgoOverflow.Hidden))
			using (ui.Div("frame").Position(EgoPosition.Absolute).Inset((h - dh) / 2f, (w - dw) / 2f).Size(dw, dh))
				ui.Image("art", tex).Size(dw, dh);
	}

	private static bool LobbyButton(EgoUi ui, string id, CyberIcon icon, string label, float w, float h,
		bool vertical = false, int badge = 0, bool primary = false)
	{
		using var button = (vertical ? ui.Column(id) : ui.Row(id)).Size(w, h).Shrink(0f)
			.Align(EgoAlign.Center).Justify(EgoJustify.Center).Gap(vertical ? 2f : 7f)
			.Bg(primary ? Highlight : Glass).HoverBg(primary ? EgoColor.Lerp(Highlight, EgoColor.White, 0.4f) : HoverIce)
			.Radius(9f).Shadow(0f, 3f, 6f, Shade).Interactive();
		CyberIcons.Render(ui, "icon", icon, vertical ? MathF.Min(32f, h * 0.41f) : 22f, primary ? Navy : CyberTokens.CyanBright);
		if (label.Length > 0)
			ui.Label("label", label).Bold().FontSize(primary ? 16f : 13.5f).Color(primary ? Navy : Ink).Ellipsis(1);
		if (badge > 0)
		{
			using var mark = ui.Row("badge").Position(EgoPosition.Absolute).Inset(-6f, w - 19f)
				.Size(26f, 24f).Radius(12f).Bg(CyberTokens.CrimsonStripe).Border(2f, EgoColor.White)
				.Align(EgoAlign.Center).Justify(EgoJustify.Center);
			ui.Label("count", badge > 99 ? "!" : badge.ToString()).Bold().FontSize(11f).Color(EgoColor.White);
		}
		return button.Clicked();
	}

	private static void RenderTitleScreen(EgoUi ui, MainLobbyState s, in Callbacks cb)
	{
		var vp = ui.Input.ViewportSize;
		var area = ui.Input.SafeViewportRect.Deflate(new EgoEdges(20, 28, 22, 28));
		using var root = ui.Div("title_root").Position(EgoPosition.Fixed).Inset(0, 0).Size(vp.X, vp.Y)
			.ZIndex(70).Bg(Ink).CapturePointer();

		Cover(ui, "title_scene", Entry("title")?.Art ?? "bg:observatory", vp.X, vp.Y, in cb);
		using (var tap = ui.Div("ttl_tap_any").Position(EgoPosition.Absolute).Inset(0, 0).Size(vp.X, vp.Y)
			.Bg(EgoColor.FromRgba(17, 54, 96, 16)).Grad(ui, EgoColor.FromRgba(7, 27, 62, 110), 90f).Interactive())
		{
			if (tap.Clicked() && !s.HasAnyModalOverlay) s.NavigateTo(LobbyScreen.Home);
		}

		using (ui.Row("ttl_top").Position(EgoPosition.Absolute).Inset(area.Y, area.X).Size(area.Width, 52)
			.Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween))
		{
			using (ui.Row("build").Height(42).Pad(0, 16).Align(EgoAlign.Center).Gap(10)
				.Bg(Navy).Chamfer(0, 10, 0, 10))
			{
				CyberIcons.Render(ui, "gem", CyberIcon.Gem, 22, Sky);
				ui.Label("name", "EgoPro").Bold().FontSize(18).Color(EgoColor.White);
				ui.Label("ver", "v0.9.0").FontSize(12).Color(Sky);
			}
			using (ui.Row("tools").Gap(12))
			{
				if (LobbyButton(ui, "ttl_data", CyberIcon.FolderOpen, "外部素材", 160, 50))
					cb.EmitLobbyAction("open_external_settings");
				if (LobbyButton(ui, "ttl_settings", CyberIcon.Settings, "设置", 114, 50))
					cb.OpenSettings();
				if (LobbyButton(ui, "ttl_menu", CyberIcon.Menu, "", 56, 50))
					s.SubmenuOpen = !s.SubmenuOpen;
			}
		}

		var (logo, aspect) = cb.ResolveStaticArt?.Invoke(Entry("title_logo")?.Art ?? "brand:title") ?? default;
		float lw = MathF.Min(area.Width * 0.82f, MathF.Min(area.Height * 1.12f, 994f));
		float lh = lw / (aspect > 0f ? aspect : 1.78f);
		using (ui.Row("ttl_mark").Position(EgoPosition.Absolute).Inset(area.Center.Y - lh * 0.64f, area.Center.X - lw / 2f)
			.Size(lw, lh).Justify(EgoJustify.Center).Align(EgoAlign.Center))
		{
			if (logo != 0) ui.Image("logo", logo).Size(lw, lh);
			else ui.Label("brand", "E G O P R O").Bold().FontSize(62).Color(EgoColor.White);
		}
		using (var start = ui.Row("ttl_enter").Position(EgoPosition.Absolute)
			.Inset(area.Center.Y + lh * 0.39f, area.Center.X - 168f).Size(336f, 64f)
			.Bg(Glass).HoverBg(HoverIce).Shadow(0, 5, 14, Shade).Chamfer(16, 2, 16, 2)
			.Align(EgoAlign.Center).Justify(EgoJustify.Center).Gap(20).Interactive().InitialFocus())
		{
			CyberIcons.Render(ui, "go", CyberIcon.Play, 24, CyberTokens.CyanBright);
			ui.Label("prompt", "点击进入大厅").Bold().FontSize(21).Color(Ink);
			CyberIcons.Render(ui, "chev", CyberIcon.ChevronRight, 24, CyberTokens.CyanBright);
			if (start.Clicked()) s.NavigateTo(LobbyScreen.Home);
		}
		using var footer = ui.Row("ttl_footer").Position(EgoPosition.Absolute).Inset(area.Bottom - 50, area.X)
			.Size(area.Width, 50).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center);
		using (var notice = ui.Row("ttl_credits").Height(48).Pad(0, 16).Gap(10).Align(EgoAlign.Center)
			.Bg(Navy).Radius(8).Interactive())
		{
			CyberIcons.Render(ui, "about", CyberIcon.Info, 20, Sky);
			ui.Label("text", "仅供学习与免费游玩   ·   关于与许可").FontSize(13).Color(EgoColor.White);
			if (notice.Clicked()) OpenCredits(s);
		}
		if (CyberPrimitives.ThemeQuickPill(ui, "ttl_theme", 42f)) CycleTheme(in cb);
	}

	private static void CycleTheme(in Callbacks cb)
	{
		string next = EgoProThemes.CycleNext(showToast: true);
		cb.EmitLobbyAction($"set_ui_theme:{next}");
	}

	private static void OpenCredits(MainLobbyState s)
	{
		s.CreditsPanel.ActiveSectionIdx = 0;
		s.CreditsScroll.ResetScroll();
		s.NavigateTo(LobbyScreen.Credits);
	}

	private static void RenderHomeScreen(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		var vp = ui.Input.ViewportSize;
		var safe = ui.Input.SafeViewportRect;
		bool compact = safe.Height < 690f || safe.Width < 1150f;
		bool portrait = safe.Height > safe.Width * 1.15f;
		float margin = compact ? 16f : 28f;
		var area = safe.Deflate(new EgoEdges(margin, margin, margin, margin));
		bool large = host.UiFontScale > 1.5f;
		float gap = compact ? 10f : 14f;
		float rail = compact ? 70f : 86f;
		float dockH = compact && !large ? 76f : 94f;
		float rightW = Math.Clamp(area.Width * 0.305f, compact ? 326f : 394f, 474f);
		float rightX = area.Right - rightW;
		float baseY = area.Bottom - dockH;
		float topH = compact ? 60f : 72f;
		using var root = ui.Div("home_root").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vp.X, vp.Y)
			.ZIndex(70).Bg(EgoColor.FromHex("#8AC9F5")).CapturePointer();
		Cover(ui, "hm_scene", Entry("home")?.Art ?? "bg:academy", vp.X, vp.Y, in cb);
		using (ui.Div("hm_floor").Position(EgoPosition.Absolute).Inset(vp.Y * 0.6f, 0).Size(vp.X, vp.Y * 0.4f)
			.Bg(EgoColor.FromRgba(15, 59, 107, 0)).Grad(ui, EgoColor.FromRgba(14, 51, 91, 158), 90)) { }

		// 值班立绘独立于玩家档案，按原图比例摆放。竖屏时将人像留在快捷区上方。
		int count = s.LobbyPortraits.Length;
		for (int i = 0; i < count; i++)
		{
			var (sprite, ratio) = cb.ResolveStaticArt?.Invoke(s.LobbyPortraits[i]) ?? default;
			if (sprite == 0 || ratio <= 0) continue;
			float heroH = portrait ? MathF.Min(area.Width * 1.80f, area.Height - topH - gap)
				: MathF.Min(area.Width * 0.88f, area.Height * 1.32f);
			float centerX = portrait ? area.Center.X : area.X + area.Width * 0.435f;
			float top = portrait ? area.Bottom - heroH : area.Y + topH * 0.30f;
			if (count > 1)
			{
				float left = area.X + rail + gap;
				float span = (portrait ? area.Right : rightX) - left - gap;
				float step = span / count;
				centerX = left + step * (i + 0.5f);
				heroH = MathF.Min(heroH, step * 1.17f / ratio);
				top = area.Y + topH + MathF.Max(0, (baseY - area.Y - topH - heroH) * 0.52f);
			}
			float heroW = heroH * ratio;
			using (ui.Div($"hm_host_{i}").Position(EgoPosition.Absolute).Inset(top, centerX - heroW * 0.5f).Size(heroW, heroH))
				ui.Image($"portrait_{i}", sprite).Size(heroW, heroH);
		}

		RenderHomeHeader(ui, s, area, topH, gap, compact, large, in cb);

		using (ui.Column("hm_tools").Position(EgoPosition.Absolute).Inset(area.Y + topH + 2 * gap, area.X).Gap(gap))
		{
			if (LobbyButton(ui, "top_mis", CyberIcon.Award, "任务", rail, rail, true, s.CountClaimableMissions()))
				s.NavigateTo(LobbyScreen.MissionBoard);
			if (LobbyButton(ui, "top_cg", CyberIcon.Sparkles, "画廊", rail, rail, true))
			{
				cb.RefreshCgGallery?.Invoke();
				s.CgGallery.GridScrollY = 0f;
				s.NavigateTo(LobbyScreen.CgGallery);
			}
			if (s.CanChoosePortraits && LobbyButton(ui, "hm_swap", CyberIcon.Users, "换人", rail, rail, true))
			{
				cb.OpenPortraitPicker?.Invoke();
				cb.PlaySfx?.Invoke("button");
			}
		}

		float bannerW = MathF.Min(420f, area.Width * (compact ? 0.32f : 0.295f));
		float bannerH = compact ? 92f : 126f;
		float bannerY = baseY - bannerH - gap;
		if (HighlightCount > 0 && bannerY >= area.Y + topH + 3 * rail + 5 * gap)
			RenderHomeBanner(ui, s, area.X, bannerY, bannerW, bannerH, in cb);

		float dockW = MathF.Min(rightX - gap - area.X, 930f);
		using (ui.Row("hm_dock").Position(EgoPosition.Absolute).Inset(baseY, area.X)
			.Size(dockW, dockH).Bg(Glass).Radius(12f).Shadow(0, 4, 10, Shade).Align(EgoAlign.Center))
		{
			float itemW = (dockW - 4f) / 5f;
			bool shortLabels = itemW < (large ? 142f : 96f);
			if (DockItem(ui, "nav_deck", CyberIcon.Layers, shortLabels ? "卡组" : "卡组编辑", itemW, dockH))
			{
				s.MarkMissionProgress("open_deck_editor", 1);
				cb.OpenDeckEditor();
			}
			if (DockItem(ui, "nav_solo", CyberIcon.BookOpen, shortLabels ? "单人" : "单人挑战", itemW, dockH, s.SoloGates.Any(static g => g.HasNewAlert)))
				s.NavigateTo(LobbyScreen.SoloHub);
			if (DockItem(ui, "top_spec", CyberIcon.Eye, "观战", itemW, dockH))
				LaunchSpectateDuel(s, in cb);
			if (DockItem(ui, "nav_chara", CyberIcon.Pencil, shortLabels ? "工坊" : "创作工坊", itemW, dockH))
				cb.OpenCharacterEditor();
			if (DockItem(ui, "nav_byod", CyberIcon.Package, shortLabels ? "素材" : "外部素材", itemW, dockH, last: true))
				cb.EmitLobbyAction("open_external_settings");
		}

		RenderHomeActions(ui, s, rightX, area.Bottom, rightW, gap, compact, large, in cb);
	}

	private static void RenderHomeHeader(EgoUi ui, MainLobbyState s, EgoRect area, float h, float gap,
		bool compact, bool large, in Callbacks cb)
	{
		float profileW = compact ? 244f : 306f;
		using var bar = ui.Row("hm_top").Position(EgoPosition.Absolute).Inset(area.Y, area.X)
			.Size(area.Width, h).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween);
		using (var profile = ui.Row("hm_prof").Size(profileW, h).Pad(0, 12).Gap(12)
			.Align(EgoAlign.Center).Bg(Navy).HoverBg(NavyHover).Chamfer(3, 14, 3, 14)
			.Shadow(0, 3, 8, Shade).Interactive())
		{
			float avatar = h - 16;
			using (ui.Row("avatar").Size(avatar, avatar).Shrink(0).Align(EgoAlign.Center).Justify(EgoJustify.Center)
				.Bg(Navy).Border(2, Sky).Radius(10).Overflow(EgoOverflow.Hidden))
			{
				if (s.PlayerAvatarTexId != 0) ui.Image("face", s.PlayerAvatarTexId).Size(avatar - 4, avatar - 4);
				else CyberIcons.Render(ui, "user", CyberIcon.UserRound, 28, Sky);
			}
			using (ui.Column("identity").Width(profileW - avatar - 42).Gap(1))
			{
				ui.Label("name", s.PlayerName).Bold().FontSize(18).Color(EgoColor.White).Ellipsis(1);
				if (!large)
					ui.Label("role", $"决斗者  /  {s.PlayerGenderLabel}").FontSize(12).Color(Sky).Ellipsis(1);
			}
			if (profile.Clicked()) cb.OpenSettings();
		}
		using (ui.Row("tools").Gap(gap).Align(EgoAlign.Center))
		{
			if (area.Width >= (large ? 1080 : 880))
			{
				if (Counter(ui, "hm_library", CyberIcon.SquareStack, $"{s.TotalCardCount:N0} 卡"))
					cb.EmitLobbyAction("open_external_settings");
				if (Counter(ui, "hm_cards_pill", CyberIcon.Layers, $"{s.PlayerDecks.Count} 牌组"))
					OpenEmbeddedDeckPicker(s, "player");
			}
			if (LobbyButton(ui, "top_rel", CyberIcon.RefreshCw, compact || large ? "" : "热载", compact || large ? 54 : 108, 50))
				cb.EmitLobbyAction("hot_reload_project");
			if (LobbyButton(ui, "top_set", CyberIcon.Settings, compact || large ? "" : "设置", compact || large ? 54 : 108, 50))
				cb.OpenSettings();
			if (LobbyButton(ui, "top_sub", CyberIcon.Menu, "", 60, 50))
			{
				s.SubmenuScroll.ResetScroll();
				s.SubmenuOpen = !s.SubmenuOpen;
			}
		}
	}

	private static bool Counter(EgoUi ui, string id, CyberIcon icon, string value)
	{
		using var pill = ui.Row(id).Height(44).Pad(0, 16).Gap(10)
			.Align(EgoAlign.Center).Bg(Navy).HoverBg(NavyHover).Radius(22).Interactive();
		CyberIcons.Render(ui, "icon", icon, 22, Sky);
		ui.Label("value", value).Bold().FontSize(15).Color(EgoColor.White);
		return pill.Clicked();
	}

	private static bool DockItem(EgoUi ui, string id, CyberIcon icon, string title,
		float w, float h, bool alert = false, bool last = false)
	{
		bool clicked;
		using (var item = ui.Column(id).Size(w, h).Shrink(0).Gap(3)
			.Align(EgoAlign.Center).Justify(EgoJustify.Center).Radius(10).HoverBg(HoverIce).Interactive())
		{
			CyberIcons.Render(ui, "icon", icon, h * 0.39f, CyberTokens.CyanBright);
			ui.Label("text", title).Bold().FontSize(14.5f).Color(Ink).Ellipsis(1);
			if (alert)
			{
				using var dot = ui.Div("alert").Position(EgoPosition.Absolute).Inset(9, w / 2 + 14)
					.Size(13, 13).Bg(CyberTokens.CrimsonStripe).Border(2, EgoColor.White).Radius(7);
			}
			clicked = item.Clicked();
		}
		if (!last)
		{
			using var rule = ui.Div("sep_" + id).Size(1f, h * 0.54f).Bg(CyberTokens.SilverBorderDim);
		}
		return clicked;
	}

	private static void RenderHomeActions(EgoUi ui, MainLobbyState s, float x, float bottom,
		float w, float gap, bool compact, bool large, in Callbacks cb)
	{
		var latest = s.WorldSaveCatalog?.LatestSlot;
		bool resume = s.WorldSaveCatalog is { HasAnySave: true } && latest is not null;
		float h = compact ? 86f : 110f;
		float auxH = compact ? 50f : 58f;
		float rowW = (w - gap) / 2;
		float top = bottom - (2 * auxH + h + 2 * gap + (compact ? 56f : 68f) + gap);

		using var actions = ui.Column("hm_actions").Position(EgoPosition.Absolute).Inset(top, x).Width(w).Gap(gap);
		using (var deck = ui.Row("hm_hero_stage").Size(w, auxH).Pad(0, 14).Gap(10)
			.Align(EgoAlign.Center).Bg(Navy).HoverBg(NavyHover).Radius(9).Interactive())
		{
			CyberIcons.Render(ui, "cards", CyberIcon.Layers, 23, Sky);
			var active = GetSelectedPlayerDeck(s);
			string title = active is null ? "选择出战卡组" : CyberDeckBoxCard.CleanDeckLabel(active.Name);
			ui.Label("title", title).Width(w - 96).Bold().FontSize(14).Color(EgoColor.White).Ellipsis(1);
			CyberIcons.Render(ui, "switch", CyberIcon.ArrowLeftRight, 22, Sky);
			if (deck.Clicked()) OpenEmbeddedDeckPicker(s, "player");
		}
		using (ui.Row("modes").Gap(gap))
		{
			float modeH = compact ? 56 : 68;
			if (LobbyButton(ui, "nav_duel", CyberIcon.Swords, large && compact ? "模式" : "决斗模式", rowW, modeH))
				s.NavigateTo(LobbyScreen.DuelModeHub);
			if (LobbyButton(ui, "hm_quick_cta", CyberIcon.Zap, s.SelectedDuelModeIdx == 3 ? "观战" : large && compact ? "决斗" : "快速决斗",
				rowW, modeH, primary: true))
				LaunchCurrentModeDuel(s, in cb);
		}
		using (var play = ui.Row(resume ? "nav_continue_world" : "nav_new_world")
			.Size(w, h).Pad(0, compact ? 16 : 22).Gap(16).Align(EgoAlign.Center)
			.Bg(Ocean).Grad(ui, CyberTokens.AccentDark, 115)
			.HoverBg(CyberTokens.AccentHover).Border(2, EgoColor.White)
			.Chamfer(18, 3, 18, 3).Shadow(0, 5, 12, Shade).Interactive().InitialFocus())
		{
			CyberIcons.Render(ui, "world", CyberIcon.Compass, compact ? 46 : 58, CyberTokens.TextOnAccent);
			using (ui.Column("worldText").Width(w - (compact ? 140 : 166)).Gap(1))
			{
				ui.Label("play", resume ? "继续游戏" : "开始游戏").Bold().FontSize(compact ? 24 : 30).Color(CyberTokens.TextOnAccent).Ellipsis(1);
				if (!large)
				{
					string detail = resume ? $"第 {latest!.Day} 日  ·  {latest.LocationLabel}" : "新建角色  ·  星辉城";
					ui.Label("detail", detail).Bold().FontSize(13).Color(CyberTokens.TextOnAccent).Ellipsis(1);
				}
			}
			CyberIcons.Render(ui, "next", CyberIcon.ChevronRight, 30, CyberTokens.TextOnAccent);
			if (play.Clicked())
			{
				if (resume) { cb.RefreshWorldSaves(); cb.QuickContinueWorld(); }
				else MainLobbyWorldEntryViews.EnterNewGameWizard(s, in cb);
			}
		}
		using (ui.Row("world_tools").Gap(gap))
		{
			if (resume && LobbyButton(ui, "nav_new_world", CyberIcon.Plus, "新游戏", rowW, auxH))
				MainLobbyWorldEntryViews.EnterNewGameWizard(s, in cb);
			if (LobbyButton(ui, "nav_load_saves", CyberIcon.FolderOpen, large && compact ? "读档" : "读取存档", resume ? rowW : w, auxH))
			{
				cb.RefreshWorldSaves();
				s.LoadSaveAreaTab = 0;
				s.WorldSaveListScroll.ResetScroll();
				s.NavigateTo(LobbyScreen.WorldLoadGame);
			}
		}
	}

	private static EraUiEntryDef[] Highlights = [];
	internal static string[] Portraits { get; private set; } = [];
	private static Dictionary<string, EraUiEntryDef> Entries = new(StringComparer.OrdinalIgnoreCase);
	internal static EraUiEntryDef[] StageDock { get; private set; } = [];
	internal static EraUiEntryDef? Entry(string key) => Entries.GetValueOrDefault(key);

	internal static void LoadCatalog(EraGameContentSnapshot content)
	{
		StageDock = content.UiEntries.Where(e => e.Kind == "stage_dock").ToArray();
		Entries = content.UiEntries.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
		Highlights = content.UiEntries.Where(e => e.Kind == "banner" &&
			e.Action is "world" or "duo" or "solo" or "deck" or "credits").ToArray();
		Portraits = content.UiEntries.Where(e => e.Kind is "portrait" or "guide" && e.Art.Length > 0)
			.Select(e => e.Art).Distinct(StringComparer.Ordinal).ToArray();
	}
	internal static string? PortraitLabel(string key) =>
		Entries.Values.FirstOrDefault(e => e.Art == key && !string.IsNullOrWhiteSpace(e.Label))?.Label;
	internal static int HighlightCount => Highlights.Length;

	private static void RenderHomeBanner(EgoUi ui, MainLobbyState s, float x, float y, float w, float h, in Callbacks cb)
	{
		int index = s.CarouselIndex % HighlightCount;
		var slide = Highlights[index];
		using var banner = ui.Row("hm_banner").Position(EgoPosition.Absolute).Inset(y, x).Size(w, h)
			.Radius(10).Shadow(0, 4, 8, Shade).Bg(Navy);
		Cover(ui, "scene", slide.Art, w, h, in cb);
		using (ui.Div("tint").Position(EgoPosition.Absolute).Inset(0, 0).Size(w, h)
			.Bg(EgoColor.FromRgba(6, 32, 66, 236)).Grad(ui, EgoColor.FromRgba(12, 38, 71, 108), 0)
			.Border(2, Glass).Radius(8)) { }
		if (BannerStep(ui, "caro_l", CyberIcon.ChevronLeft, h))
		{
			s.CarouselIndex = (index + HighlightCount - 1) % HighlightCount;
			s.CarouselTimer = 0;
		}
		using (var body = ui.Column("caro_mid").Size(w - 92, h).Justify(EgoJustify.Center).Gap(3).Interactive())
		{
			ui.Label("title", slide.Label).Bold().FontSize(20).Color(EgoColor.White).Ellipsis(1);
			ui.Label("detail", slide.Detail).FontSize(13).Color(EgoColor.White).Ellipsis(1);
			using (ui.Row("pages").Gap(5).Height(9).Align(EgoAlign.End))
				for (int i = 0; i < HighlightCount; i++)
				{
					using var dot = ui.Div($"p{i}").Size(i == index ? 26 : 8, 4)
						.Bg(i == index ? Sky : EgoColor.White.WithAlpha(0.7f)).Radius(2);
				}
			if (body.Clicked())
			{
				switch (slide.Action)
				{
					case "world": cb.RefreshWorldSaves(); s.NavigateTo(LobbyScreen.WorldEntry); break;
					case "duo": s.SelectedDuelModeIdx = 2; s.NavigateTo(LobbyScreen.DuelModeHub); break;
					case "solo": s.NavigateTo(LobbyScreen.SoloHub); break;
					case "deck": cb.OpenDeckEditor(); break;
					case "credits": OpenCredits(s); break;
				}
			}
		}
		if (BannerStep(ui, "caro_r", CyberIcon.ChevronRight, h))
		{
			s.CarouselIndex = (index + 1) % HighlightCount;
			s.CarouselTimer = 0;
		}
	}

	private static bool BannerStep(EgoUi ui, string id, CyberIcon icon, float h)
	{
		using var btn = ui.Row(id).Size(46, h).Align(EgoAlign.Center).Justify(EgoJustify.Center)
			.HoverBg(Shade).Interactive();
		CyberIcons.Render(ui, "arrow", icon, 24, EgoColor.White);
		return btn.Clicked();
	}
}
