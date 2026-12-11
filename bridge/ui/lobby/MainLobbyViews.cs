using EgoGui.Core;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 赛博电竞风主界面组件化视图集：
/// 覆盖标题页（图 1）、主大厅（图 2）、任务与进度墙（图 3）、决斗模式与备战台（图 4）、右侧滑出副菜单与嵌入式 3D 卡盒选择墙。
/// 100% 复用 <see cref="CyberTokens"/> / <see cref="CyberPrimitives"/> / <see cref="CyberDeckBoxCard"/> / <see cref="CyberLobbyWidgets"/>。
/// </summary>
public static class MainLobbyViews
{
	public readonly record struct Callbacks(
		Action<string, string, string, string, string, bool, bool> StartDuel,
		Action OpenDeckEditor,
		Action OpenCharacterEditor,
		Action OpenSettings,
		Action<string> StartSolitairePractice,
		Action<string> EmitLobbyAction,
		Func<int, CyberDeckBoxCard.CardVisual> ResolveCardArt,
		Func<int, NamedCard?> LookupCard,
		Func<int, EraGender> ResolveMonsterGender,
		Func<DeckCosmeticsCatalog?> GetCosmetics,
		Func<SpineAssetCatalog> GetSpineCatalog,
		Action<SpineAssetDescriptor> SelectSpineDescriptor,
		Action RefreshWorldSaves,
		Action QuickContinueWorld,
		Action<WorldNewGameOptions> StartNewWorldGame,
		Action<int> LoadWorldSaveSlot,
		Action<int> DeleteWorldSaveSlot,
		Action<string>? ClaimMission = null,
		Action? ClaimAllMissions = null,
		Action<string>? NotifySoloNodeLaunched = null,
		Action<string>? NotifyMissionProgress = null,
		Func<string?, IReadOnlyList<PlayerPortraitOption>>? ListPlayerPortraits = null,
		Func<string?, EraGender, (ulong TexId, float Aspect)>? ResolvePlayerPortrait = null,
		Action<string>? ImportCustomPlayerPortrait = null,
		Action<string?>? RefreshWorldSavesForCharacter = null,
		Action<string, int, bool>? LoadWorldCharacterSlot = null,
		Action<string, int, bool>? DeleteWorldCharacterSlot = null,
		Action<string>? DeleteWorldCharacter = null,
		Action<string>? QuickContinueCharacter = null,
		Action? RefreshCgGallery = null,
		Action<string>? ToggleCgFavorite = null,
		Action? UnlockAllCgs = null,
		Func<string, bool, (ulong TextureId, float Aspect)>? ResolveCgTexture = null,
		Func<string, (ulong TextureId, float Aspect)>? ResolveStaticArt = null,
		Action<string>? PlaySfx = null);

	private readonly record struct DuelModeDescriptor(string Key, string Title, string EnTitle, string Desc, EgoColor AccentTop, EgoColor AccentBot, EgoColor RingCol);
	private readonly record struct CarouselSlideDescriptor(CyberIcon Icon, string Title, string Body, EgoColor Accent);

	private const int DuelModeCount = 4;
	private const int CarouselSlideCount = 5;

	private static DuelModeDescriptor GetDuelMode(int index) => Math.Clamp(index, 0, DuelModeCount - 1) switch
	{
		0 => new("single_1v1", "标准 1v1 决斗", "STANDARD 1v1", "经典 8000 LP 单局对战 · 与自定义 AI 对手切磋展开与连锁博弈",
			CyberTokens.IsLight ? EgoColor.FromRgba(219, 234, 254, 248) : EgoColor.FromRgba(12, 46, 54, 244),
			CyberTokens.IsLight ? EgoColor.FromRgba(239, 246, 255, 252) : EgoColor.FromRgba(6, 18, 28, 248),
			CyberTokens.LimeBright),
		1 => new("match_bo3", "Match Bo3 换备赛", "MATCH BO3", "三局两胜竞技赛制 · 每局结束后自动进入副卡组换备与对手亮卡情报分析",
			CyberTokens.IsLight ? EgoColor.FromRgba(254, 243, 199, 248) : EgoColor.FromRgba(52, 38, 12, 244),
			CyberTokens.IsLight ? EgoColor.FromRgba(255, 251, 235, 252) : EgoColor.FromRgba(20, 14, 8, 248),
			CyberTokens.Gold),
		2 => new("tag_2v2", "2v2 搭档双打", "TAG DUEL 2v2", "共享 16000 LP 与场面 · 与 AI 搭档轮流执子对抗敌方双人组",
			CyberTokens.IsLight ? EgoColor.FromRgba(209, 250, 229, 248) : EgoColor.FromRgba(12, 46, 44, 244),
			CyberTokens.IsLight ? EgoColor.FromRgba(236, 253, 245, 252) : EgoColor.FromRgba(6, 20, 26, 248),
			CyberTokens.Mint),
		_ => new("spectate", "AI 观战演示", "AI SPECTATE", "全自动 AI 对弈观战 · 随时自由切换 2x 加速、3D/2D 视角与暂停检视",
			CyberTokens.IsLight ? EgoColor.FromRgba(237, 233, 254, 248) : EgoColor.FromRgba(34, 20, 62, 244),
			CyberTokens.IsLight ? EgoColor.FromRgba(245, 243, 255, 252) : EgoColor.FromRgba(12, 10, 26, 248),
			CyberTokens.Violet),
	};

	private static CarouselSlideDescriptor GetCarouselSlide(int index) =>
		(((index % CarouselSlideCount) + CarouselSlideCount) % CarouselSlideCount) switch
	{
		0 => new(CyberIcon.Sparkles, "开放 BYOD 外部素材生态", "支持只读挂载 YGOMobile / MDPro3 / YGOPro 卡库、高清卡图、音效与 .ypk 扩展包，零版权耦合。", CyberTokens.CyanBright),
		1 => new(CyberIcon.Swords, "2v2 搭档双打 & Match Bo3", "现已内置 1v1 单局、三局两胜换副卡组（Bo3）与 16000 LP 四人双打模式，随时在决斗台一键切换。", CyberTokens.LimeBright),
		2 => new(CyberIcon.BookOpen, "外部 EraScript 剧本热重载", "通过外置 5 目录（scripts/ data/ localization/ package/ mods/）驱动 Gal 剧情与口上，按 F5 实时热载。", CyberTokens.Violet),
		3 => new(CyberIcon.Layers, "3D 卡盒构筑与单人展开试手", "全卡库高速筛选、超几何起手概率计算与零对手干扰的单人展开试手，随时打磨牌组。", CyberTokens.Gold),
		_ => new(CyberIcon.Scale, "关于与许可 · EDOPro License", "灵感源自《游戏王》（原作：高桥和希），无官方关联，零官方素材；点击查阅完整原作标注、开源许可与致谢。", CyberTokens.Mint),
	};

	public static void RenderAll(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		s.DeckPickerSearchRect = default;

		switch (s.CurrentScreen)
		{
			case LobbyScreen.Title:
				RenderTitleScreen(ui, s, in cb);
				break;
			case LobbyScreen.Home:
				RenderHomeScreen(ui, s, in cb);
				break;
			case LobbyScreen.DuelModeHub:
				RenderDuelModeHubScreen(ui, s, in cb);
				break;
			case LobbyScreen.MissionBoard:
				RenderMissionBoardScreen(ui, host, s, in cb);
				break;
			case LobbyScreen.SoloHub:
				MainLobbySoloViews.RenderSoloHub(ui, s, in cb);
				break;
			case LobbyScreen.SoloGateList:
				MainLobbySoloViews.RenderSoloGateList(ui, host, s, in cb);
				break;
			case LobbyScreen.SoloGateDetail:
				MainLobbySoloViews.RenderSoloGateDetail(ui, host, s, in cb);
				break;
			case LobbyScreen.FeaturedCards:
				MainLobbySoloViews.RenderFeaturedCardsScreen(ui, host, s, in cb);
				break;
			case LobbyScreen.Credits:
				RenderCreditsScreen(ui, host, s, in cb);
				break;
			case LobbyScreen.SpineGallery:
				MainLobbySpineGalleryViews.Render(
					ui,
					host,
					s,
					cb.GetSpineCatalog(),
					cb.SelectSpineDescriptor,
					cb.LookupCard,
					goBack: () => s.NavigateBack(),
					toggleSubmenu: () => s.SubmenuOpen = !s.SubmenuOpen);
				break;
			case LobbyScreen.WorldEntry:
				MainLobbyWorldEntryViews.RenderWorldEntry(ui, s, in cb);
				break;
			case LobbyScreen.WorldNewGame:
				MainLobbyWorldEntryViews.RenderWorldNewGame(ui, host, s, in cb);
				break;
			case LobbyScreen.WorldLoadGame:
				MainLobbyWorldEntryViews.RenderWorldLoadGame(ui, host, s, in cb);
				break;
			case LobbyScreen.CgGallery:
			{
				EgoVec2 vp = ui.Input.ViewportSize;
				var cbLocal = cb;
				var cgCb = new CyberCgGalleryView.Callbacks
				{
					OnClose = () => s.NavigateBack(),
					OnToggleFavorite = id => cbLocal.ToggleCgFavorite?.Invoke(id),
					OnUnlockAll = () => cbLocal.UnlockAllCgs?.Invoke(),
					OnShowOnStage = null,
					OnPlaySfx = sfx => cbLocal.PlaySfx?.Invoke(sfx),
					ResolveCgTexture = (path, fullRes) => cbLocal.ResolveCgTexture?.Invoke(path, fullRes) ?? (0UL, 16f / 9f),
				};
				s.CgGalleryDrawer.Configure(ui, s.CgGallery, s.CgGallerySnapshot, in cgCb, baseZ: 92);
				using (ui.Div("lobby_cg_gallery_root")
					.Position(EgoPosition.Fixed).Inset(0f, 0f)
					.Size(vp.X, vp.Y).ZIndex(92).CapturePointer())
				{
					ui.CustomDraw("lobby_cg_gallery_drawer", s.CgGalleryDrawer).Size(vp.X, vp.Y);
				}
				break;
			}
		}

		// Right Slide-Out Submenu Drawer (Matches Image 2 top-right ≡ + earlier Submenu Reference!)
		if (s.SubmenuOpen)
			RenderLobbySubmenuDrawer(ui, s, in cb);

		// Embedded Visual 3D Deck Box Picker (Exact Deck Hub aesthetic!)
		if (!string.IsNullOrEmpty(s.ActiveDeckPickerSeat))
			RenderEmbeddedDeckPicker(ui, host, s, in cb);

		// Tech Corner Notice Dialog
		if (s.NoticeDialogOpen)
		{
			CyberPrimitives.RenderConfirmDialog(
				ui, "lobby_notice_dlg", s.NoticeDialogTitle, s.NoticeDialogBody,
				"知道了", null, out bool ok, out _, zIndex: 112);
			if (ok) s.NoticeDialogOpen = false;
		}

		// Destructive Character-Delete Confirmation Dialog (H5 Error Prevention)
		if (!string.IsNullOrEmpty(s.PendingDeleteWorldCharacterId))
		{
			CyberPrimitives.RenderConfirmDialog(
				ui,
				"lobby_del_char_dlg",
				"确认永久删除整个角色存档？",
				$"角色：{s.PendingDeleteWorldCharacterName}\n\n删除后将永久清除该角色下的全部手动存档、自动存档及故事模式独立卡组，无法恢复！",
				primaryLabel: "永久删除角色",
				secondaryLabel: "取消",
				out bool confirmed,
				out bool cancelled,
				isErrorAlert: true,
				zIndex: 117);
			if (confirmed)
			{
				string cid = s.PendingDeleteWorldCharacterId;
				s.PendingDeleteWorldCharacterId = "";
				s.PendingDeleteWorldCharacterName = "";
				cb.DeleteWorldCharacter?.Invoke(cid);
			}
			else if (cancelled)
			{
				s.PendingDeleteWorldCharacterId = "";
				s.PendingDeleteWorldCharacterName = "";
			}
		}

		// Destructive Save-Delete Confirmation Dialog (H5 Error Prevention)
		if (s.PendingDeleteWorldSaveSlotId > 0)
		{
			CyberPrimitives.RenderConfirmDialog(
				ui,
				"lobby_del_save_dlg",
				"确认永久删除世界存档？",
				$"{s.PendingDeleteWorldSaveSummary}\n\n删除后无法恢复，确定永久清除该存档位置吗？",
				primaryLabel: "永久删除",
				secondaryLabel: "取消",
				out bool confirmed,
				out bool cancelled,
				isErrorAlert: true,
				zIndex: 116);
			if (confirmed)
			{
				int slotToDelete = s.PendingDeleteWorldSaveSlotId;
				bool isAuto = s.PendingDeleteWorldSaveIsAuto;
				string charId = s.PendingDeleteWorldSaveCharacterId;
				s.PendingDeleteWorldSaveSlotId = 0;
				s.PendingDeleteWorldSaveIsAuto = false;
				s.PendingDeleteWorldSaveCharacterId = "";
				s.PendingDeleteWorldSaveSummary = "";
				if (cb.DeleteWorldCharacterSlot is not null && !string.IsNullOrWhiteSpace(charId))
					cb.DeleteWorldCharacterSlot(charId, slotToDelete, isAuto);
				else
					cb.DeleteWorldSaveSlot(slotToDelete);
			}
			else if (cancelled)
			{
				s.PendingDeleteWorldSaveSlotId = 0;
				s.PendingDeleteWorldSaveIsAuto = false;
				s.PendingDeleteWorldSaveCharacterId = "";
				s.PendingDeleteWorldSaveSummary = "";
			}
		}

		// Full Open-Source License Text Inspector Modal
		if (s.CreditsPanel.HasModalOpen)
			CyberCreditsPanel.RenderLicenseDetailModal(ui, host, s.CreditsPanel, "lob_lic_dlg", zIndex: 115);
	}

	// =========================================================================
	// Screen 0: Title Splash Screen (Reference Image 1)
	// =========================================================================

	private static void RenderTitleScreen(EgoUi ui, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 28f + s.SafeLeft;
		float padR = 28f + s.SafeRight;
		float padT = 18f + s.SafeTop;
		float padB = 22f + s.SafeBottom;

		using (ui.Div("title_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ttl_bg");

			// Clickable background canvas to enter Home immediately
			using (var tapAny = ui.Div("ttl_tap_any").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(vpW, vpH).Interactive())
			{
				if (tapAny.Clicked() && !s.SubmenuOpen && !s.NoticeDialogOpen)
					s.NavigateTo(LobbyScreen.Home);
			}

			// Top-Left Version & Player Info
			using (ui.Column("ttl_ver").Position(EgoPosition.Absolute).Inset(padT, padL).Gap(3f))
			{
				ui.Label("ttl_v1", "Ver: 0.9.0  ·  EgoPro Dual Engine").Bold().FontSize(13.5f).Color(CyberTokens.TextPrimary);
				string mountTag = s.HasExternalData ? $"{s.ExternalClientKind} ({s.TotalCardCount} 卡)" : $"内置原创星光卡包 ({s.TotalCardCount} 卡)";
				ui.Label("ttl_v2", $"Player: {s.PlayerName} [{s.PlayerGenderLabel}]  ·  {mountTag}").FontSize(12.5f).Color(CyberTokens.CyanBright);
			}

			// Top-Right Quick Theme Switcher Pill on Title Splash
			using (ui.Row("ttl_theme_wrap").Position(EgoPosition.Absolute).Inset(padT, vpW - padR - 148f).Justify(EgoJustify.End))
			{
				if (CyberPrimitives.ThemeQuickPill(ui, "ttl_theme_pill", 34f))
				{
					string nextId = EgoProThemes.CycleNext(showToast: true);
					cb.EmitLobbyAction($"set_ui_theme:{nextId}");
				}
			}

			// Center Composition: Left Radiant EGOPRO Logo + Right Holographic Active Deck Fan
			float centerY = vpH * 0.25f;
			float logoW = MathF.Min(560f, vpW * 0.48f);
			using (ui.Column("ttl_logo_col")
				.Position(EgoPosition.Absolute).Inset(centerY, MathF.Max(padL + 20f, vpW * 0.08f))
				.Width(logoW).Gap(10f).Align(EgoAlign.Center))
			{
				// Original Geometric Cyber Crest above Title
				using (ui.Row("ttl_crest").Size(74f, 74f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.PanelGlass)
					.Border(2.2f, CyberTokens.CyanBright).Chamfer(18f, 18f, 18f, 18f)
					.Shadow(0f, 0f, 24f, CyberTokens.CyanGlow))
				{
					CyberIcons.Render(ui, "ttl_cg", CyberIcon.Gem, 36f, CyberTokens.LimeBright);
				}

				ui.Label("ttl_brand", "E G O P R O").Bold().FontSize(58f).Color(CyberTokens.TextPrimary);
				CyberPrimitives.CyanGlowDivider(ui, "ttl_div", MathF.Min(420f, logoW - 20f));
				ui.Label("ttl_sub", "ERA × OCG  DUAL ENGINE LAUNCHER").Bold().FontSize(15f).Color(CyberTokens.CyanBright);

				float pulse = 0.68f + 0.32f * MathF.Abs(MathF.Sin(s.PulseClock * 2.6f));
				ui.Div("ttl_sp").Height(18f).Dispose();
				using (ui.Row("ttl_press_pill").Pad(8f, 22f).Gap(10f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.LimeSelectedTint.WithAlpha(0.88f * pulse))
					.Border(1.5f, CyberTokens.LimeBright.WithAlpha(pulse))
					.Chamfer(10f, 10f, 10f, 10f))
				{
					CyberIcons.Render(ui, "ttl_pi", CyberIcon.Sparkles, 16f, CyberTokens.LimeBright.WithAlpha(pulse));
					ui.Label("ttl_press", "点击任意处进入主大厅").Bold().FontSize(15.5f)
						.Color(CyberTokens.LimeBright.WithAlpha(pulse));
					CyberPrimitives.KeyCap(ui, "ttl_enter_kbd", "Enter", EgoSize.Sm);
				}
			}

			// Right Side: Floating Active Deck 3-Card Showcase Stage (100% Dynamic from Player's Actual Deck!)
			if (vpW >= 900f)
			{
				DuelHudState.DeckItem? activeDeck = GetSelectedPlayerDeck(s);
				float stageW = MathF.Min(420f, vpW * 0.36f);
				float stageH = MathF.Min(340f, vpH * 0.46f);
				float stageX = vpW - stageW - MathF.Max(padR + 24f, vpW * 0.07f);
				float stageY = (vpH - stageH) * 0.44f;

				using (ui.Column("ttl_stage")
					.Position(EgoPosition.Absolute).Inset(stageY, stageX).Size(stageW, stageH)
					.Pad(16f).Gap(10f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.PanelGlass)
					.Border(1.4f, CyberTokens.CyanHairline).Chamfer(22f, 6f, 22f, 6f)
					.Shadow(0f, 0f, 36f, CyberTokens.CyanGlow.WithAlpha(0.45f)))
				{
					CyberPrimitives.TechCornerBrackets(ui, "ttl_st_br", stageW, stageH, CyberTokens.CyanBright);
					EgoColor caseCol = CyberDeckBoxCard.ResolveDeckCaseColor(cb.GetCosmetics(), activeDeck?.Id ?? "default");
					CyberDeckBoxCard.RenderShowcaseGraphic(
						ui, "ttl_st_gfx", stageW - 40f, stageH - 86f, caseCol,
						activeDeck?.PickupCodes ?? [], cb.ResolveCardArt);
					string deckNm = activeDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(activeDeck.Name) : "星光原创牌组";
					ui.Label("ttl_st_nm", $"当前主战牌组 · {deckNm}").Bold().FontSize(13.5f).Color(CyberTokens.LimeBright);
				}
			}

			bool compactTitle = vpW < 920f;

			// Bottom-Left Attribution & License Notice (Clickable -> About & Licenses Screen)
			using (var footL = ui.Column("ttl_foot_l")
				.Position(EgoPosition.Absolute).Inset(vpH - padB - (compactTitle ? 86f : 46f), padL).Gap(2f).Interactive())
			{
				bool hovFoot = footL.Result().Hovered;
				ui.Label("ttl_c1", "灵感源自《游戏王》（原作：高桥和希）· 无官方关联 · EDOPro License · 仅供学习与免费体验，严禁商用")
					.FontSize(11.4f).Color(hovFoot ? CyberTokens.LimeBright : CyberTokens.TextMuted);
				ui.Label("ttl_c2", "零第三方版权素材 · 点击查阅完整关于说明、原作归属、开源许可与致谢 ▸")
					.FontSize(11.2f).Color(hovFoot ? CyberTokens.TextPrimary : CyberTokens.CyanBright);
				if (footL.Clicked())
				{
					s.CreditsPanel.ActiveSectionIdx = 0;
					s.CreditsScroll.ResetScroll();
					s.NavigateTo(LobbyScreen.Credits);
				}
			}

			// Bottom-Right Chamfered Action Buttons (Exact Reference Image 1 + Quick About/Licenses Button!)
			float credBtnW = compactTitle ? 138f : 156f;
			float dataBtnW = compactTitle ? 188f : 226f;
			float footRW = credBtnW + dataBtnW + 68f + 20f;
			using (ui.Row("ttl_foot_r")
				.Position(EgoPosition.Absolute).Inset(vpH - padB - 46f, MathF.Max(padL, vpW - padR - footRW)).Gap(10f).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "ttl_cred", "关于与许可", credBtnW, 44f, primary: false, fontSize: compactTitle ? 13f : 14f, icon: CyberIcon.Scale))
				{
					s.CreditsPanel.ActiveSectionIdx = 0;
					s.CreditsScroll.ResetScroll();
					s.NavigateTo(LobbyScreen.Credits);
				}

				if (CyberPrimitives.ChamferSlashButton(ui, "ttl_data", "数据与外部素材", dataBtnW, 44f, primary: false, fontSize: compactTitle ? 13.2f : 14.5f, icon: CyberIcon.FolderOpen))
					cb.OpenSettings();

				using (var menuBtn = ui.Row("ttl_menu").Size(68f, 44f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1.4f, CyberTokens.SilverBorder)
					.Chamfer(10f, 10f, 10f, 10f).Interactive())
				{
					CyberIcons.Render(ui, "ttl_mi", CyberIcon.Menu, 22f, menuBtn.Result().Hovered ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
					if (menuBtn.Clicked())
						s.SubmenuOpen = !s.SubmenuOpen;
				}
			}
		}
	}

	// =========================================================================
	// Screen 1: Main Lobby Home (Reference Image 2)
	// =========================================================================

	private static void RenderHomeScreen(EgoUi ui, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool compact = vpW < 1040f;
		float padL = 22f + s.SafeLeft;
		float padR = 22f + s.SafeRight;
		float padT = 12f + s.SafeTop;
		float padB = 18f + s.SafeBottom;

		using (ui.Div("home_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "hm_bg");

			// 1. Top Profile & Utility Header Bar (Exact Image 2!)
			RenderHomeTopBar(ui, s, in cb, vpW, padL, padR, padT, compact);

			// 2. Left Column: DUEL / DECK / SOLO / BYOD Hero Nav + Carousel Banner + MISSION Card
			float leftColW = compact ? MathF.Min(360f, vpW * 0.46f) : Math.Clamp(vpW * 0.30f, 360f, 440f);
			float bodyTop = padT + 78f;
			float bodyH = MathF.Max(320f, vpH - bodyTop - padB);

			using (ui.Column("hm_left")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(leftColW, bodyH).Gap(10f).Justify(EgoJustify.SpaceBetween))
			{
				// Hero Vertical Navigation Stack (WORLD 拆分为独立【继续游戏】与【开始游戏】双流程!)
				using (ui.Column("hm_nav_stack").Width(leftColW).Gap(6f).Shrink(0f))
				{
					bool hasSave = s.WorldSaveCatalog is { HasAnySave: true, LatestSlot: not null };
					WorldSaveSlotMeta? latestSave = s.WorldSaveCatalog?.LatestSlot;

					// 1. 继续游戏流程：主按钮一键续玩最新进度（无档则进读档页）+ 右侧直达 [读档] 100槽位浏览器
					const float loadBtnW = 78f;
					float contBtnW = MathF.Max(200f, leftColW - loadBtnW - 6f);
					string continueSub = hasSave && latestSave is not null
						? $"第 {latestSave.Day} 日 · {latestSave.LocationLabel}"
						: "尚无存档 · 浏览存槽";
					using (ui.Row("hm_world_cont_row").Width(leftColW).Gap(6f).Align(EgoAlign.Center).Shrink(0f))
					{
						if (CyberLobbyWidgets.HeroNavButton(
							ui, "nav_continue_world", "继续游戏", continueSub, contBtnW,
							emphasized: hasSave, customHeight: 52f,
							accentOverride: hasSave ? CyberTokens.Gold : CyberTokens.SilverBorder))
						{
							cb.RefreshWorldSaves();
							if (hasSave)
							{
								cb.QuickContinueWorld();
							}
							else
							{
								s.LoadSaveAreaTab = 0;
								s.WorldSaveListScroll.ResetScroll();
								s.NavigateTo(LobbyScreen.WorldLoadGame);
							}
						}

						if (CyberPrimitives.ChamferSlashButton(
							ui, "nav_load_saves", "读档", loadBtnW, 52f,
							primary: false, fontSize: 13.0f, icon: CyberIcon.FolderOpen))
						{
							cb.RefreshWorldSaves();
							s.LoadSaveAreaTab = 0;
							s.WorldSaveListScroll.ResetScroll();
							s.NavigateTo(LobbyScreen.WorldLoadGame);
						}
					}

					// 2. 开始游戏流程：直达 4 步星辉物语全新周目启程向导 (WorldNewGame)
					if (CyberLobbyWidgets.HeroNavButton(
						ui, "nav_new_world", "开始游戏", "创建星辉物语新周目 · 4步启程向导", leftColW,
						emphasized: !hasSave, customHeight: 52f,
						accentOverride: !hasSave ? CyberTokens.LimeBright : CyberTokens.CyanBright))
					{
						MainLobbyWorldEntryViews.EnterNewGameWizard(s, in cb);
					}

					if (CyberLobbyWidgets.HeroNavButton(ui, "nav_duel", "DUEL", "自由决斗 · 1v1 / Bo3 / 2v2", leftColW, customHeight: 42f))
						s.NavigateTo(LobbyScreen.DuelModeHub);

					if (CyberLobbyWidgets.HeroNavButton(ui, "nav_deck", "DECK", "我的牌组 · 卡组编辑器", leftColW, customHeight: 42f))
					{
						s.MarkMissionProgress("open_deck_editor", 1);
						cb.OpenDeckEditor();
					}

					if (CyberLobbyWidgets.HeroNavButton(ui, "nav_solo", "SOLO", "单人剧本 · 练习与挑战", leftColW,
						alertBadge: s.SoloGates.Any(static g => g.HasNewAlert) ? "!" : null, customHeight: 42f))
						s.NavigateTo(LobbyScreen.SoloHub);

					if (CyberLobbyWidgets.HeroNavButton(ui, "nav_chara", "STUDIO", "游戏与 Mod 工作台 · 清单管理", leftColW, customHeight: 42f))
						cb.OpenCharacterEditor();

					if (CyberLobbyWidgets.HeroNavButton(ui, "nav_byod", "BYOD", "外部素材 · 模组与设置", leftColW,
						alertBadge: !s.HasExternalData ? "!" : null, customHeight: 42f))
						cb.OpenSettings();
				}

				// Bottom-Left: Carousel Feature Banner + Glowing Indigo MISSION Card
				using (ui.Column("hm_left_bot").Width(leftColW).Gap(10f).Shrink(0f))
				{
					RenderHomeCarouselCard(ui, s, leftColW, in cb);
					RenderHomeMissionCard(ui, s, leftColW);
				}
			}

			// 3. Center-Right Hero Showcase: Dynamic Active Deck Holographic Pedestal
			float rightAreaX = padL + leftColW + 24f;
			float rightAreaW = MathF.Max(260f, vpW - rightAreaX - padR);
			DuelHudState.DeckItem? activeDeck = GetSelectedPlayerDeck(s);
			float heroW = MathF.Min(540f, rightAreaW - 12f);
			float heroH = MathF.Min(380f, bodyH - 148f);
			if (heroH >= 180f)
			{
				float heroX = rightAreaX + (rightAreaW - heroW) * 0.5f;
				float heroY = bodyTop + MathF.Max(6f, (bodyH - 138f - heroH) * 0.45f);
				using (var heroBox = ui.Column("hm_hero_stage")
					.Position(EgoPosition.Absolute).Inset(heroY, heroX).Size(heroW, heroH)
					.Pad(16f).Gap(8f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.PanelGlass)
					.Border(1.2f, CyberTokens.CyanHairline).Chamfer(24f, 8f, 24f, 8f)
					.Shadow(0f, 0f, 34f, CyberTokens.CyanGlow.WithAlpha(0.42f))
					.Interactive())
				{
					CyberPrimitives.TechCornerBrackets(ui, "hm_h_br", heroW, heroH, CyberTokens.CyanBright);
					EgoColor caseCol = CyberDeckBoxCard.ResolveDeckCaseColor(cb.GetCosmetics(), activeDeck?.Id ?? "default");
					CyberDeckBoxCard.RenderShowcaseGraphic(
						ui, "hm_h_gfx", heroW - 44f, heroH - 90f, caseCol,
						activeDeck?.PickupCodes ?? [], cb.ResolveCardArt);

					string deckTitle = activeDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(activeDeck.Name) : "星光原创卡组";
					string deckSub = activeDeck is not null && (activeDeck.MainCount + activeDeck.ExtraCount) > 0
						? $"主卡组 {activeDeck.MainCount} · 额外 {activeDeck.ExtraCount} · 副卡组 {activeDeck.SideCount}  |  点击切换"
						: "点击打开 3D 卡盒墙切换主战卡组";
					ui.Label("hm_h_t", deckTitle).Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary);
					ui.Label("hm_h_s", deckSub).FontSize(12.2f).Color(heroBox.Result().Hovered ? CyberTokens.LimeBright : CyberTokens.CyanBright);

					if (heroBox.Clicked())
						OpenEmbeddedDeckPicker(s, "player");
				}
			}

			// 4. Bottom-Right Glowing Accent Featured Quick-Duel CTA Card
			float ctaW = MathF.Min(360f, rightAreaW);
			const float ctaH = 114f;
			float ctaX = vpW - padR - ctaW;
			float ctaY = vpH - padB - ctaH;
			DuelModeDescriptor mode = GetDuelMode(s.SelectedDuelModeIdx);

			using (var quickCta = ui.Column("hm_quick_cta")
				.Position(EgoPosition.Absolute).Inset(ctaY, ctaX).Size(ctaW, ctaH)
				.Pad(12f, 16f).Gap(4f).Justify(EgoJustify.SpaceBetween)
				.Bg(CyberTokens.LimeTileTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(2.4f, CyberTokens.LimeBright).Chamfer(12f, 12f, 12f, 12f)
				.Shadow(0f, 0f, 22f, CyberTokens.LimeGlow)
				.Interactive())
			{
				bool hov = quickCta.Result().Hovered;
				if (hov)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(quickCta.NodeIndex).Style;
					st.Background = CyberTokens.LimeSelectedTint;
					st.Shadow = new EgoShadow(0f, 0f, 30f, 0f, CyberTokens.LimeGlow);
				}

				using (ui.Row("hq_top").Width(ctaW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("hq_t", mode.Title).Bold().FontSize(18f).Color(CyberTokens.LimeBright);
					bool showEgo = s.DeveloperMode && string.Equals(s.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
					ui.Label("hq_en", showEgo ? "EgoOCG [实验性]" : "OCGCore").Bold().FontSize(12f).Color(showEgo ? CyberTokens.Gold : CyberTokens.CyanBright);
				}

				using (ui.Row("hq_mid").Width(ctaW - 32f).Gap(12f).Align(EgoAlign.Center))
				{
					using (ui.Row("hq_crest").Size(48f, 48f).Shrink(0f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(CyberTokens.LimeSelectedTint).Border(1.8f, CyberTokens.LimeBright)
						.Chamfer(12f, 12f, 12f, 12f))
					{
						CyberIcons.Render(ui, "hq_cg", CyberIcon.Swords, 24f, CyberTokens.LimeBright);
					}
					using (ui.Column("hq_info").Grow(1f).Gap(2f))
					{
						DuelHudState.DeckItem? botDeck = GetSelectedBotDeck(s);
						string vsName = botDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(botDeck.Name) : "AI 试作对手";
						ui.Label("hq_vs", $"对手：{vsName}").Bold().FontSize(13f).Color(CyberTokens.TextPrimary);
						ui.Label("hq_go", "点击立即进入 3D 决斗场 ▸").Bold().FontSize(12.5f).Color(CyberTokens.LimeBright);
					}
				}

				if (quickCta.Clicked())
					LaunchCurrentModeDuel(s, in cb);
			}
		}
	}

	private static void RenderHomeTopBar(
		EgoUi ui, MainLobbyState s, in Callbacks cb, float vpW, float padL, float padR, float padT, bool compact)
	{
		float barW = vpW - padL - padR;
		using (ui.Row("hm_topbar")
			.Position(EgoPosition.Absolute).Inset(padT, padL).Size(barW, 60f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			// Left: Player Octagonal Avatar + Chamfered Nameplate + Active Engine Crest
			using (var prof = ui.Row("hm_prof").Height(56f).Pad(4f, 12f).Gap(10f).Align(EgoAlign.Center)
				.Bg(CyberTokens.PanelGlass)
				.Border(1.4f, CyberTokens.SilverBorder).Chamfer(14f, 10f, 10f, 14f)
				.Interactive())
			{
				using (ui.Div("hp_av").Size(44f, 44f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.8f, CyberTokens.CyanBright)
					.Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
				{
					if (s.PlayerAvatarTexId != 0UL)
						ui.Image("hp_avi", s.PlayerAvatarTexId).Size(40f, 40f);
				}
				using (ui.Column("hp_txt").Gap(2f))
				{
					ui.Label("hp_nm", $"{s.PlayerName}  [{s.PlayerGenderLabel}]").Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);
					bool showEgoTop = s.DeveloperMode && string.Equals(s.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
					string engStr = showEgoTop ? "EgoOCG [实验性]" : "OCGCore 原生";
					ui.Label("hp_sub", $"已载入 {s.TotalCardCount} 卡 · {engStr}").FontSize(11.5f).Color(showEgoTop ? CyberTokens.Gold : CyberTokens.CyanBright);
				}
				if (prof.Clicked())
					cb.OpenSettings();
			}

			// Right: Utility Icon Bar (Theme Quick Switch / Deck Count / Missions / Characters / Hot-Reload / Spectate / Credits / Settings / Submenu)
			using (ui.Row("hm_util").Gap(8f).Align(EgoAlign.Center))
			{
				if (!compact)
				{
					if (CyberPrimitives.ThemeQuickPill(ui, "hm_theme_pill", 36f))
					{
						string nextId = EgoProThemes.CycleNext(showToast: true);
						cb.EmitLobbyAction($"set_ui_theme:{nextId}");
					}

					using (var cardPill = ui.Row("hm_cards_pill").Height(36f).Pad(0f, 14f).Gap(8f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1.2f, CyberTokens.CyanRule).Chamfer(8f, 8f, 8f, 8f).Interactive())
					{
						CyberIcons.Render(ui, "hcp_i", CyberIcon.Layers, 16f, CyberTokens.CyanBright);
						ui.Label("hcp_v", $"{s.PlayerDecks.Count} 牌组").Bold().FontSize(13.5f).Color(CyberTokens.TextPrimary);
						CyberIcons.Render(ui, "hcp_a", CyberIcon.ChevronRight, 14f, CyberTokens.TextMuted);
						if (cardPill.Clicked())
						{
							s.MarkMissionProgress("open_deck_editor", 1);
							cb.OpenDeckEditor();
						}
					}
				}

				int claimable = s.CountClaimableMissions();
				if (CyberLobbyWidgets.TopIconAction(ui, "top_mis", CyberIcon.Star, "任务", 64f,
					badgeText: claimable > 0 ? claimable.ToString() : null))
					s.NavigateTo(LobbyScreen.MissionBoard);

				string? cgBadge = s.CgGallerySnapshot is { TotalCount: > 0 } cgs ? $"{cgs.UnlockedCount}/{cgs.TotalCount}" : null;
				if (CyberLobbyWidgets.TopIconAction(ui, "top_cg", CyberIcon.Sparkles, "CG", 58f, badgeText: cgBadge))
				{
					cb.RefreshCgGallery?.Invoke();
					s.CgGallery.GridScrollY = 0f;
					s.NavigateTo(LobbyScreen.CgGallery);
				}

				if (CyberLobbyWidgets.TopIconAction(ui, "top_chr", CyberIcon.Pencil, "工坊", 62f))
					cb.OpenCharacterEditor();

				if (CyberLobbyWidgets.TopIconAction(ui, "top_rel", CyberIcon.RefreshCw, "热载", 62f))
					cb.EmitLobbyAction("hot_reload_project");

				if (CyberLobbyWidgets.TopIconAction(ui, "top_spec", CyberIcon.Eye, "观战", 62f))
					LaunchSpectateDuel(s, in cb);

				if (CyberLobbyWidgets.TopIconAction(ui, "top_cred", CyberIcon.Scale, "关于", 62f))
				{
					s.CreditsPanel.ActiveSectionIdx = 0;
					s.CreditsScroll.ResetScroll();
					s.NavigateTo(LobbyScreen.Credits);
				}

				if (CyberLobbyWidgets.TopIconAction(ui, "top_set", CyberIcon.Settings, "设置", 62f))
					cb.OpenSettings();

				if (CyberLobbyWidgets.TopIconAction(ui, "top_sub", CyberIcon.Menu, "副菜单", 68f, active: s.SubmenuOpen))
					s.SubmenuOpen = !s.SubmenuOpen;
			}
		}
	}

	private static void RenderHomeCarouselCard(EgoUi ui, MainLobbyState s, float w, in Callbacks cb)
	{
		CarouselSlideDescriptor slide = GetCarouselSlide(s.CarouselIndex);
		const float h = 112f;

		using (ui.Column("hm_caro_wrap").Width(w).Gap(6f).Shrink(0f).Align(EgoAlign.Center))
		{
			using (var box = ui.Row("hm_caro").Size(w, h).Pad(10f, 10f).Gap(8f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
				.Border(1.8f, slide.Accent).Chamfer(8f, 8f, 8f, 8f)
				.Shadow(0f, 0f, 14f, slide.Accent.WithAlpha(0.35f)))
			{
				if (CyberPrimitives.CompactIconButton(ui, "caro_l", CyberIcon.ChevronLeft, 26f, 44f, iconSize: 16f))
				{
					s.CarouselIndex = (s.CarouselIndex - 1 + CarouselSlideCount) % CarouselSlideCount;
					s.CarouselTimer = 0f;
				}

				using (var mid = ui.Column("caro_mid").Grow(1f).Gap(4f).Interactive())
				{
					using (ui.Row("caro_tr").Gap(6f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "caro_ic", slide.Icon, 15f, slide.Accent);
						ui.Label("caro_t", slide.Title).Bold().FontSize(14f).Color(slide.Accent);
					}
					ui.Label("caro_b", slide.Body).Width(w - 92f).FontSize(11.8f).Color(CyberTokens.TextPrimary);
					if (mid.Clicked())
					{
						int idx = ((s.CarouselIndex % CarouselSlideCount) + CarouselSlideCount) % CarouselSlideCount;
						if (idx == 0) cb.OpenSettings();
						else if (idx == 1) s.NavigateTo(LobbyScreen.DuelModeHub);
						else if (idx == 2) s.NavigateTo(LobbyScreen.SoloHub);
						else if (idx == 3) cb.OpenDeckEditor();
						else
						{
							s.CreditsPanel.ActiveSectionIdx = 0;
							s.CreditsScroll.ResetScroll();
							s.NavigateTo(LobbyScreen.Credits);
						}
					}
				}

				if (CyberPrimitives.CompactIconButton(ui, "caro_r", CyberIcon.ChevronRight, 26f, 44f, iconSize: 16f))
				{
					s.CarouselIndex = (s.CarouselIndex + 1) % CarouselSlideCount;
					s.CarouselTimer = 0f;
				}
			}

			// Pagination Dots
			using (ui.Row("caro_dots").Gap(6f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				for (int i = 0; i < CarouselSlideCount; i++)
				{
					bool on = i == ((s.CarouselIndex % CarouselSlideCount) + CarouselSlideCount) % CarouselSlideCount;
					using (var d = ui.Div($"cdot_{i}").Size(on ? 18f : 7f, 7f)
						.Bg(on ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim).Radius(4f).Interactive())
					{
						if (d.Clicked()) { s.CarouselIndex = i; s.CarouselTimer = 0f; }
					}
				}
			}
		}
	}

	private static void RenderHomeMissionCard(EgoUi ui, MainLobbyState s, float w)
	{
		int openCnt = s.CountOpenMissions();
		int claimCnt = s.CountClaimableMissions();
		using var card = ui.Row("hm_mission").Size(w, 68f).Shrink(0f).Pad(10f, 16f).Gap(12f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.IsLight ? EgoColor.FromRgba(237, 233, 254, 248) : EgoColor.FromRgba(34, 20, 86, 238))
			.Grad(ui, CyberTokens.IsLight ? EgoColor.FromRgba(245, 243, 255, 252) : EgoColor.FromRgba(16, 12, 46, 246), 135f)
			.Border(1.4f, claimCnt > 0 ? CyberTokens.LimeBright : CyberTokens.Violet)
			.Chamfer(8f, 8f, 8f, 8f)
			.Interactive();

		if (card.Result().Hovered)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.BorderColor = CyberTokens.LimeBright;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, CyberTokens.LimeGlow);
		}

		using (ui.Column("hm_mis_l").Grow(1f).Gap(2f))
		{
			ui.Label("hm_mis_en", "MISSION").Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
			ui.Label("hm_mis_cn", claimCnt > 0 ? $"有 {claimCnt} 项探索里程碑可确认" : "查看决斗与构筑探索任务")
				.FontSize(12.2f).Color(claimCnt > 0 ? CyberTokens.LimeBright : CyberTokens.CyanBright);
		}

		if (openCnt > 0)
			CyberLobbyWidgets.AlertBadge(ui, "hm_mis_bdg", openCnt.ToString(), 24f);

		if (card.Clicked())
			s.NavigateTo(LobbyScreen.MissionBoard);
	}

	// =========================================================================
	// Screen 2: Duel Mode Hub & Match Setup (Reference Image 4)
	// =========================================================================

	private static void RenderDuelModeHubScreen(EgoUi ui, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 22f + s.SafeLeft;
		float padR = 22f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 20f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		s.SelectedDuelModeIdx = Math.Clamp(s.SelectedDuelModeIdx, 0, DuelModeCount - 1);
		DuelModeDescriptor mode = GetDuelMode(s.SelectedDuelModeIdx);

		using (ui.Column("duel_hub_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "dh_bg");

			// Top Bar
			var cbLocal = cb;
			RenderSubscreenHeader(ui, "dh", "自由决斗 · 模式选择", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					int c = s.CountClaimableMissions();
					if (CyberLobbyWidgets.TopIconAction(ui, "dh_mis", CyberIcon.Star, "任务", 62f, badgeText: c > 0 ? c.ToString() : null))
						s.NavigateTo(LobbyScreen.MissionBoard);
					if (CyberLobbyWidgets.TopIconAction(ui, "dh_set", CyberIcon.Settings, "设置", 62f))
						cbLocal.OpenSettings();
				});

			float bodyTop = padT + topBarH + 22f;
			float bodyH = MathF.Max(320f, vpH - bodyTop - padB);
			float leftW = MathF.Floor(usableW * 0.58f);
			float rightW = MathF.Max(260f, usableW - leftW - 24f);

			using (ui.Row("dh_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(usableW, bodyH).Gap(24f).Align(EgoAlign.Stretch))
			{
				// LEFT: Featured Mode Showcase Panel + Bottom 4-Mode Selector Track (Exact Image 4!)
				using (ui.Column("dh_left").Size(leftW, bodyH).Pad(0f).Gap(0f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
					.Border(1.5f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
					.Overflow(EgoOverflow.Hidden))
				{
					// Top steel caption bar
					using (ui.Row("dh_l_cap").Size(leftW, 38f).Pad(0f, 16f).Shrink(0f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgSubmenuRow))
					{
						ui.Label("dh_lc1", $"EgoPro {mode.EnTitle}").Bold().FontSize(14f).Color(CyberTokens.LimeBright);
						bool showEgoCap = s.DeveloperMode && string.Equals(s.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
						string engLbl = showEgoCap ? "EgoOCG [实验性]" : "OCGCore 原生";
						ui.Label("dh_lc2", $"规则核心：{engLbl}").Bold().FontSize(13f).Color(showEgoCap ? CyberTokens.Gold : CyberTokens.TextMuted);
					}

					// Center Big Mode Emblem Stage
					using (ui.Column("dh_l_hero").Grow(1f).Width(leftW).Pad(22f).Gap(12f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(mode.AccentTop).Grad(ui, mode.AccentBot, 135f))
					{
						using (ui.Row("dh_crest").Size(112f, 112f).Shrink(0f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.PanelGlass)
							.Border(3f, mode.RingCol).Chamfer(26f, 26f, 26f, 26f)
							.Shadow(0f, 0f, 28f, mode.RingCol.WithAlpha(0.55f)))
						{
							string emblem = s.SelectedDuelModeIdx switch { 1 => "Bo3", 2 => "2v2", 3 => "AI", _ => "1v1" };
							ui.Label("dh_cg", emblem).Bold().FontSize(34f).Color(mode.RingCol);
						}

						ui.Label("dh_mt", mode.Title).Bold().FontSize(28f).Color(CyberTokens.TextPrimary);
						ui.Label("dh_md", mode.Desc).Width(leftW - 60f).FontSize(14f).Color(CyberTokens.TextMuted);
					}

					// Bottom Mode Selector Strip
					using (ui.Column("dh_l_strip").Width(leftW).Height(112f).Shrink(0f).Pad(12f, 16f).Gap(8f)
						.Justify(EgoJustify.Center)
						.Bg(CyberTokens.BgHeaderBar))
					{
						float cardGap = 10f;
						float itemW = MathF.Floor((leftW - 32f - cardGap * (DuelModeCount - 1)) / DuelModeCount);
						using (ui.Row("dh_m_row").Width(leftW - 32f).Gap(cardGap).Justify(EgoJustify.Center).Align(EgoAlign.Center))
						{
							for (int i = 0; i < DuelModeCount; i++)
							{
								DuelModeDescriptor dm = GetDuelMode(i);
								bool sel = i == s.SelectedDuelModeIdx;
								using var tile = ui.Column($"dhm_{i}").Size(itemW, 64f).Shrink(0f).Pad(6f).Gap(3f)
									.Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
									.Border(sel ? 2.2f : 1.2f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
									.Chamfer(8f, 8f, 8f, 8f).Interactive();
								if (sel)
								{
									ref EgoNodeStyle st = ref ui.Arena.Get(tile.NodeIndex).Style;
									st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow);
								}
								ui.Label($"dhm_e_{i}", dm.EnTitle).Bold().FontSize(11f).Color(sel ? CyberTokens.LimeBright : CyberTokens.CyanBright);
								ui.Label($"dhm_t_{i}", dm.Title).Bold().FontSize(12.5f).Color(EgoColor.White);
								if (tile.Clicked())
									s.SelectedDuelModeIdx = i;
							}
						}
						using (ui.Div("dh_m_bar").Size(leftW - 32f, 3f).Bg(CyberTokens.LimeBright)
							.Shadow(0f, 0f, 8f, CyberTokens.LimeGlow))
						{ }
					}
				}

				// RIGHT: Match Config Rows + Active Deck 3D Box Card + Massive Lime DUEL CTA (Exact Image 4!)
				using (ui.Column("dh_right").Size(rightW, bodyH).Justify(EgoJustify.SpaceBetween).Gap(12f))
				{
					using (ui.Column("dh_r_top").Width(rightW).Gap(8f))
					{
						if (s.DeveloperMode)
						{
							bool isEgo = string.Equals(s.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
							if (CyberPrimitives.SubmenuRow(ui, "dh_eng", "规则核心切换 [实验性]", rightW, 46f,
								rightHint: isEgo ? "EgoOCG [实验性]" : "OCGCore (原生)"))
							{
								s.OcgEngine = isEgo ? "native" : "ego_ocg";
								cb.EmitLobbyAction("set_ocg_engine:" + s.OcgEngine);
							}
						}

						DuelHudState.DeckItem? bot1 = GetSelectedBotDeck(s);
						if (CyberPrimitives.SubmenuRow(ui, "dh_bot1", s.SelectedDuelModeIdx == 2 ? "对手 1 卡组" : "对手 AI 卡组", rightW, 46f,
							rightHint: bot1 is not null ? CyberDeckBoxCard.CleanDeckLabel(bot1.Name) : "默认"))
							OpenEmbeddedDeckPicker(s, "bot1");

						if (s.SelectedDuelModeIdx == 2)
						{
							DuelHudState.DeckItem? pt = s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPartnerDeckIdx, 0, s.PlayerDecks.Count - 1)] : null;
							if (CyberPrimitives.SubmenuRow(ui, "dh_pt", "2v2 AI 搭档卡组", rightW, 46f,
								rightHint: pt is not null ? CyberDeckBoxCard.CleanDeckLabel(pt.Name) : "默认"))
								OpenEmbeddedDeckPicker(s, "partner");

							DuelHudState.DeckItem? bot2 = s.BotDecks.Count > 0 ? s.BotDecks[Math.Clamp(s.SelectedOpp2DeckIdx, 0, s.BotDecks.Count - 1)] : null;
							if (CyberPrimitives.SubmenuRow(ui, "dh_bot2", "对手 2 卡组", rightW, 46f,
								rightHint: bot2 is not null ? CyberDeckBoxCard.CleanDeckLabel(bot2.Name) : "默认"))
								OpenEmbeddedDeckPicker(s, "bot2");
						}
						else
						{
							string tmTxt = s.TurnTimerSeconds <= 0 ? "无限思考" : $"{s.TurnTimerSeconds} 秒";
							if (CyberPrimitives.SubmenuRow(ui, "dh_cfg", "完整游戏与规则设置", rightW, 46f, rightHint: tmTxt))
								cb.OpenSettings();
						}
					}

					// Bottom Right: Active Player Deck 3D Box Card + Giant Acid-Lime DUEL Button!
					using (ui.Column("dh_r_bot").Width(rightW).Gap(12f).Shrink(0f))
					{
						DuelHudState.DeckItem? pDeck = GetSelectedPlayerDeck(s);
						using (var dCard = ui.Column("dh_pdeck_card").Width(rightW).Height(150f).Pad(10f, 14f).Gap(6f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(16, 22, 34, 232))
							.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
							.Interactive())
						{
							if (dCard.Result().Hovered)
							{
								ref EgoNodeStyle st = ref ui.Arena.Get(dCard.NodeIndex).Style;
								st.BorderColor = CyberTokens.LimeBright;
								st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow);
							}

							EgoColor caseCol = CyberDeckBoxCard.ResolveDeckCaseColor(cb.GetCosmetics(), pDeck?.Id ?? "default");
							CyberDeckBoxCard.RenderShowcaseGraphic(
								ui, "dh_pd_gfx", rightW - 40f, 88f, caseCol,
								pDeck?.PickupCodes ?? [], cb.ResolveCardArt);

							string nm = pDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(pDeck.Name) : "星光原创卡组";
							ui.Label("dh_pd_nm", $"{nm}  (点击更换出战牌组 ›)").Bold().FontSize(13.5f)
								.Color(dCard.Result().Hovered ? CyberTokens.LimeBright : CyberTokens.TextPrimary);

							if (dCard.Clicked())
								OpenEmbeddedDeckPicker(s, "player");
						}

						string ctaTxt = s.SelectedDuelModeIdx == 3 ? "START SPECTATE" : "D U E L";
						if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "dh_start_duel", ctaTxt, rightW, 58f, 24f))
							LaunchCurrentModeDuel(s, in cb);
					}
				}
			}
		}
	}

	// =========================================================================
	// Screen 3: Mission & Progress Board (Reference Image 3)
	// =========================================================================

	private static void RenderMissionBoardScreen(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 20f + s.SafeLeft;
		float padR = 20f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 14f + s.SafeBottom;
		const float topBarH = 56f;
		float sideW = vpW < 960f ? 200f : 254f;

		using (ui.Div("mis_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ms_bg");

			RenderSubscreenHeader(ui, "ms", "任务与探索进度", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					if (CyberPrimitives.OvalPillButton(ui, "ms_info", "说明", 96f, 34f, borderOverride: CyberTokens.Lime, fontSize: 13f))
					{
						s.NoticeDialogTitle = "探索任务说明";
						s.NoticeDialogBody = "任务面板记录当前本地对局、牌组构筑、单人演练与外部素材挂载进度，完全离线运行、无商业内购与抽卡。";
						s.NoticeDialogOpen = true;
					}
				});

			float bodyTop = padT + topBarH + 14f;
			float bodyH = MathF.Max(240f, vpH - bodyTop - padB);
			float rightX = padL + sideW + 20f;
			float rightW = MathF.Max(280f, vpW - rightX - padR);

			// Left Category Sidebar (Matches Image 3!)
			(string Key, string Label)[] cats =
			[
				("all", "所有任务"),
				("daily", "日常热身"),
				("milestone", "决斗里程碑"),
				("deck", "构筑探索"),
				("guide", "系统指引"),
			];

			using (ui.Column("ms_side")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(sideW, bodyH).Gap(8f))
			{
				for (int i = 0; i < cats.Length; i++)
				{
					string ck = cats[i].Key;
					int openCnt = ck == "all"
						? s.Missions.Count(static m => !m.Claimed)
						: s.Missions.Count(m => !m.Claimed && m.Category == ck);

					using (ui.Div($"ms_cat_w_{i}").Size(sideW, 46f).Shrink(0f))
					{
						if (CyberPrimitives.SidebarCategoryButton(ui, $"ms_cat_{i}", cats[i].Label, sideW, 46f, active: s.MissionCategoryIdx == i))
						{
							s.MissionCategoryIdx = i;
							s.MissionScroll.ResetScroll();
						}
						if (openCnt > 0)
						{
							using (ui.Div($"ms_cat_bw_{i}").Position(EgoPosition.Absolute).Inset(-5f, sideW - 18f).Size(22f, 22f))
								CyberLobbyWidgets.AlertBadge(ui, $"ms_cat_b_{i}", openCnt.ToString(), 22f);
						}
					}
				}
			}

			// Right Clamped Scrollable Mission Milestone List
			string activeCatKey = cats[Math.Clamp(s.MissionCategoryIdx, 0, cats.Length - 1)].Key;
			var visibleMissions = activeCatKey == "all"
				? s.Missions
				: s.Missions.Where(m => m.Category == activeCatKey).ToList();

			float listH = MathF.Max(180f, bodyH - 64f);
			var cbLocal = cb;
			using (ui.Column("ms_right")
				.Position(EgoPosition.Absolute).Inset(bodyTop, rightX).Size(rightW, listH))
			{
				EgoClampedScroll.Render(ui, host, "ms_scr", s.MissionScroll, rightW, listH, (u, cw) =>
				{
					using (u.Column("ms_list").Width(cw).Gap(12f).Pad(4f, 4f))
					{
						float rowW = cw - 8f;
						for (int i = 0; i < visibleMissions.Count; i++)
						{
							var m = visibleMissions[i];
							if (CyberLobbyWidgets.ProgressMilestoneRow(
								u, $"ms_row_{m.Id}", m.Title, m.Current, m.Target,
								m.RewardGlyph, m.RewardText, m.RightMeta, rowW, claimed: m.Claimed))
							{
								if (cbLocal.ClaimMission is not null)
									cbLocal.ClaimMission(m.Id);
								else
									m.Claimed = true;
							}
						}
					}
				}, wheelStepPx: 54f, allowScroll: !s.HasAnyModalOverlay);
			}

			// Bottom-Right Angled Chamfered "全部确认" Footer Bar (Matches Image 3!)
			int claimableAll = s.CountClaimableMissions();
			float footW = 300f;
			using (ui.Row("ms_foot")
				.Position(EgoPosition.Absolute).Inset(vpH - 60f - s.SafeBottom, vpW - footW - padR).Size(footW, 50f)
				.Justify(EgoJustify.End).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(
					ui, "ms_claim_all",
					claimableAll > 0 ? $"确认全部 ({claimableAll})" : "暂无可确认项",
					240f, 44f, primary: claimableAll > 0, fontSize: 14.5f) && claimableAll > 0)
				{
					if (cb.ClaimAllMissions is not null)
					{
						cb.ClaimAllMissions();
					}
					else
					{
						foreach (var m in s.Missions)
							if (m.IsClaimable) m.Claimed = true;
					}
				}
			}
		}
	}

	// =========================================================================
	// Shared Subscreen Header + Submenu Drawer + Embedded Visual Deck Picker
	// =========================================================================

	internal static void RenderSubscreenHeader(
		EgoUi ui, string prefix, string title, float vpW, float padL, float padT, Action onBack, Action? rightExtra = null)
	{
		const float topBarH = 56f;
		using (ui.Column($"{prefix}_hdr_wrap")
			.Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, topBarH + 2f))
		{
			using (ui.Row($"{prefix}_hdr")
				.Size(vpW, topBarH).Pad(6f, padL)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				using (ui.Row($"{prefix}_hl").Gap(14f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CircleBackButton(ui, $"{prefix}_back", 38f))
						onBack();
					ui.Label($"{prefix}_ht", title).Bold().FontSize(20f).Color(CyberTokens.TextPrimary);
				}

				if (rightExtra is not null)
				{
					using (ui.Row($"{prefix}_hr").Gap(10f).Align(EgoAlign.Center))
						rightExtra();
				}
			}
			CyberPrimitives.CyanGlowDivider(ui, $"{prefix}_hdiv", vpW);
		}
	}

	private static void RenderLobbySubmenuDrawer(EgoUi ui, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float drawerW = MathF.Min(420f, vpW * 0.42f);

		using (var scrim = ui.Div("lsub_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(105).Interactive().CapturePointer())
		{
			if (scrim.Clicked())
				s.SubmenuOpen = false;
		}

		using (ui.Column("lsub_drawer")
			.Position(EgoPosition.Fixed).Inset(0f, vpW - drawerW).Size(drawerW, vpH).ZIndex(106)
			.Pad(20f + s.SafeTop, 20f).Gap(10f)
			.Bg(CyberTokens.BgSubmenuPanel)
			.Border(1.4f, CyberTokens.CyanHairline)
			.Shadow(-12f, 0f, 36f, EgoColor.FromRgba(0, 0, 0, 220))
			.CapturePointer())
		{
			float rowW = drawerW - 40f;

			using (ui.Row("lsub_hdr").Width(rowW).Height(42f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("lsub_t", "副菜单 · 系统导航").Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary);
				if (CyberPrimitives.CircleCloseButton(ui, "lsub_x", 32f))
					s.SubmenuOpen = false;
			}
			CyberPrimitives.CyanGlowDivider(ui, "lsub_div", rowW);

			ui.Label("lsub_g1", "玩法与设置").FontSize(12.5f).Color(CyberTokens.TextMuted);
			if (CyberPrimitives.SubmenuRow(ui, "lsub_theme", "切换界面主题外观", rowW, 46f, rightHint: EgoProThemes.Current.Name, accentPrimary: true))
			{
				string nextId = EgoProThemes.CycleNext(showToast: true);
				cb.EmitLobbyAction($"set_ui_theme:{nextId}");
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_set", "游戏设置", rowW, 46f))
			{
				s.SubmenuOpen = false;
				cb.OpenSettings();
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_dk", "我的牌组 / 卡组编辑器", rowW, 48f))
			{
				s.SubmenuOpen = false;
				cb.OpenDeckEditor();
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_ch", "游戏与 Mod 创作工作台 (剧本/角色/Mod/清单)", rowW, 48f, rightHint: "Studio"))
			{
				s.SubmenuOpen = false;
				cb.OpenCharacterEditor();
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_solo", "单人剧本与展开演练", rowW, 48f))
			{
				s.SubmenuOpen = false;
				s.NavigateTo(LobbyScreen.SoloHub);
			}
			string cgHint = s.CgGallerySnapshot is { TotalCount: > 0 } cgSnap
				? $"{cgSnap.UnlockedCount}/{cgSnap.TotalCount}"
				: "画廊";
			if (CyberPrimitives.SubmenuRow(ui, "lsub_cg", "CG 鉴赏室 · 事件插画图鉴", rowW, 48f, rightHint: cgHint))
			{
				s.SubmenuOpen = false;
				cb.RefreshCgGallery?.Invoke();
				s.CgGallery.GridScrollY = 0f;
				s.NavigateTo(LobbyScreen.CgGallery);
			}
			int spineCount = cb.GetSpineCatalog().Count;
			if (CyberPrimitives.SubmenuRow(ui, "lsub_spine", "Spine 动态演出鉴赏廊", rowW, 48f, rightHint: spineCount > 0 ? $"{spineCount} 套" : "BYOD"))
			{
				s.SubmenuOpen = false;
				s.NavigateTo(LobbyScreen.SpineGallery);
			}

			ui.Label("lsub_g2", "外置资源与热重载").FontSize(12.5f).Color(CyberTokens.TextMuted);
			if (CyberPrimitives.SubmenuRow(ui, "lsub_ygo", "一键扫描 / 挂载外部素材", rowW, 48f, rightHint: s.HasExternalData ? "已挂载" : "BYOD"))
			{
				s.SubmenuOpen = false;
				cb.EmitLobbyAction("scan_mobile_ygomobile");
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_rel", "热重载外置脚本与本地化", rowW, 48f, rightHint: "F5"))
			{
				s.SubmenuOpen = false;
				cb.EmitLobbyAction("hot_reload_project");
			}

			ui.Label("lsub_g3", "关于、许可与致谢").FontSize(12.5f).Color(CyberTokens.TextMuted);
			if (CyberPrimitives.SubmenuRow(ui, "lsub_credits", "关于 EgoPro · 原作归属、开源许可与致谢", rowW, 48f, rightHint: "关于"))
			{
				s.SubmenuOpen = false;
				s.CreditsPanel.ActiveSectionIdx = 0;
				s.CreditsScroll.ResetScroll();
				s.NavigateTo(LobbyScreen.Credits);
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_notice", "快速查阅原作标注与非商用声明", rowW, 48f))
			{
				s.SubmenuOpen = false;
				s.NoticeDialogTitle = "关于 EgoPro / EgoAlterSphere · 版权与许可声明";
				s.NoticeDialogBody = OpenSourceCreditsCatalog.About.PlainTextNotice;
				s.NoticeDialogOpen = true;
			}
			if (s.CurrentScreen != LobbyScreen.Title && CyberPrimitives.SubmenuRow(ui, "lsub_ttl", "返回标题画面", rowW, 48f))
			{
				s.SubmenuOpen = false;
				s.History.Clear();
				s.CurrentScreen = LobbyScreen.Title;
			}
		}
	}

	internal static void OpenEmbeddedDeckPicker(MainLobbyState s, string seat)
	{
		s.ActiveDeckPickerSeat = seat;
		s.DeckPickerFilter = "all";
		s.DeckPickerSearch = "";
		s.DeckPickerScroll.ResetScroll();
	}

	private static void RenderEmbeddedDeckPicker(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		string seat = s.ActiveDeckPickerSeat;
		bool isPlayerList = seat is "player" or "partner";
		List<DuelHudState.DeckItem> list = isPlayerList ? s.PlayerDecks : s.BotDecks;
		int curIdx = seat switch
		{
			"player" => s.SelectedPlayerDeckIdx,
			"partner" => s.SelectedPartnerDeckIdx,
			"bot2" => s.SelectedOpp2DeckIdx,
			_ => s.SelectedBotDeckIdx,
		};
		string title = seat switch
		{
			"player" => "选择我方出战牌组",
			"partner" => "选择 2v2 AI 搭档牌组",
			"bot2" => "选择对手 2 牌组",
			_ => "选择对手 AI 牌组",
		};

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool isCompact = vpW < 960f || EgoGuiCanvasHost.IsMobilePlatform;
		float padL = 18f + s.SafeLeft;
		float padR = 18f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 12f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		using (ui.Div("lb_dp_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(108)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "lbdp_bg");
			var cbHdr = cb;
			RenderSubscreenHeader(ui, "lbdp", title, vpW, padL, padT,
				onBack: () => s.ActiveDeckPickerSeat = "",
				rightExtra: () =>
				{
					using (ui.Row("lbdp_cnt_r").Gap(5f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "lbdp_cnt_ic", CyberIcon.Layers, 15f, CyberTokens.CyanBright);
						ui.Label("lbdp_cnt", $"{list.Count} 套").Bold().FontSize(15f).Color(CyberTokens.CyanBright);
					}
					if (CyberPrimitives.OvalPillButton(ui, "lbdp_ed", "打开编辑器", 118f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.Layers))
					{
						s.ActiveDeckPickerSeat = "";
						cbHdr.OpenDeckEditor();
					}
				});

			float contentTop = padT + topBarH + 14f;
			float bodyH = MathF.Max(200f, vpH - contentTop - padB);
			using (ui.Column("lbdp_body")
				.Position(EgoPosition.Absolute).Inset(contentTop, padL).Size(usableW, bodyH).Gap(12f))
			{
				using (ui.Row("lbdp_flt").Width(usableW).Height(38f).Shrink(0f).Gap(10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					float searchW = isCompact ? MathF.Min(210f, usableW * 0.45f) : Math.Clamp(usableW * 0.28f, 240f, 360f);
					using (ui.Row("lbdp_sw").Size(searchW, 34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var slot = ui.Div("lbdp_ss").Grow(1f).Height(34f)
							.Bg(CyberTokens.BgInputDark).Border(1.2f, CyberTokens.SilverBorderDim).Radius(6f))
						{
							s.DeckPickerSearchRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
						}
						if (!string.IsNullOrEmpty(s.DeckPickerSearch) &&
							CyberPrimitives.CompactIconButton(ui, "lbdp_sc", CyberIcon.X, 30f, 32f, borderColor: CyberTokens.SilverBorder, iconColor: CyberTokens.TextMuted, iconSize: 14f, radius: 5f))
						{
							s.DeckPickerSearch = "";
							s.DeckPickerScroll.ResetScroll();
						}
					}

					using (ui.Row("lbdp_tabs").Grow(1f).Height(34f).Gap(6f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
					{
						(string Id, string Lbl)[] tabs = isPlayerList
							? [("all", "全部牌组"), ("local", "★ 本地/决斗者"), ("ai", "AI 预组"), ("builtin", "内置原创")]
							: [("all", "全部对手"), ("ai", "AI 预组"), ("builtin", "内置原创")];
						foreach ((string fid, string flbl) in tabs)
						{
							if (CyberPrimitives.OvalPillButton(ui, $"lbdpt_{fid}", flbl, isCompact ? 80f : 104f, 30f, activeLime: s.DeckPickerFilter == fid, fontSize: 12.5f))
							{
								s.DeckPickerFilter = fid;
								s.DeckPickerScroll.ResetScroll();
							}
						}
					}
				}

				var filtered = new List<(int OrigIdx, DuelHudState.DeckItem Deck)>(list.Count);
				string q = (s.DeckPickerSearch ?? "").Trim();
				for (int i = 0; i < list.Count; i++)
				{
					var d = list[i];
					string src = (d.SourceKind ?? "").Trim().ToLowerInvariant();
					bool okSrc = s.DeckPickerFilter switch
					{
						"local" => src is "local" or "external_user",
						"ai" => src == "external_ai",
						"builtin" => src == "builtin",
						_ => true,
					};
					if (!okSrc) continue;
					if (!string.IsNullOrEmpty(q) && !d.Name.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
					filtered.Add((i, d));
				}

				float gridH = MathF.Max(180f, bodyH - 50f);
				int cols = usableW >= 1160f ? 5 : (usableW >= 880f ? 4 : (usableW >= 600f ? 3 : 2));
				float gap = isCompact ? 12f : 18f;
				float cellW = MathF.Floor((usableW - 14f - gap * (cols - 1)) / cols);
				float cellH = Math.Clamp(MathF.Floor(cellW * 0.94f), 168f, 232f);
				DeckCosmeticsCatalog? cos = cb.GetCosmetics();
				int picked = -1;
				var cbLocal = cb;

				EgoVirtualGrid.Render(
					ui, host, "lbdp_vg", s.DeckPickerScroll,
					totalItemCount: filtered.Count, columnCount: cols,
					cellHeight: cellH, rowGap: gap, colGap: gap,
					viewportWidth: usableW, viewportHeight: gridH,
					renderCell: (u, idx, cw, ch) =>
					{
						if ((uint)idx >= (uint)filtered.Count) return;
						(int origIdx, DuelHudState.DeckItem d) = filtered[idx];
						bool isSel = origIdx == curIdx;
						if (CyberDeckBoxCard.RenderTile(
							u, "lbdp_t", d.Id, d.Name, d.SourceKind,
							d.MainCount, d.ExtraCount, d.SideCount,
							d.PickupCodes ?? [], cos, cbLocal.ResolveCardArt, cw, ch,
							isSelected: isSel, topLeftTag: isSel ? "◆ 当前出战" : null))
							picked = origIdx;
					});

				if (picked >= 0)
				{
					switch (seat)
					{
						case "player":
							s.SelectedPlayerDeckIdx = picked;
							cb.EmitLobbyAction("select_player_deck:" + list[picked].Id);
							break;
						case "partner": s.SelectedPartnerDeckIdx = picked; break;
						case "bot1": s.SelectedBotDeckIdx = picked; break;
						case "bot2": s.SelectedOpp2DeckIdx = picked; break;
					}
					s.ActiveDeckPickerSeat = "";
				}
			}
		}

		host.ScrollConsumedThisFrame = true;
	}

	// =========================================================================
	// Screen 8: Open-Source Licenses, Reference Projects & Acknowledgments
	// =========================================================================

	private static void RenderCreditsScreen(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool compact = vpW < 960f;
		float padL = 22f + s.SafeLeft;
		float padR = 22f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 18f + s.SafeBottom;
		float sideW = compact ? 186f : 238f;
		const float topBarH = 56f;

		using (ui.Div("credits_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(70)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "cr_bg");

			var cbLocal = cb;
			RenderSubscreenHeader(ui, "cr", "关于 EgoPro / EgoAlterSphere · 原作归属与开源许可", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					if (CyberLobbyWidgets.TopIconAction(ui, "cr_set", CyberIcon.Settings, "设置", 62f))
						cbLocal.OpenSettings();
					if (CyberLobbyWidgets.TopIconAction(ui, "cr_sub", CyberIcon.Menu, "副菜单", 68f, active: s.SubmenuOpen))
						s.SubmenuOpen = !s.SubmenuOpen;
				});

			float bodyTop = padT + topBarH + 14f;
			float bodyH = MathF.Max(220f, vpH - bodyTop - padB);
			float rightX = padL + sideW + 20f;
			float rightW = MathF.Max(260f, vpW - rightX - padR);

			// Left Category Sidebar (Matches MissionBoard & Settings Dual-Column Aesthetic!)
			using (ui.Column("cr_side")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(sideW, bodyH).Gap(8f))
			{
				for (int i = 0; i < CyberCreditsPanel.SectionTabs.Length; i++)
				{
					if (CyberPrimitives.SidebarCategoryButton(
						ui, $"cr_cat_{i}", CyberCreditsPanel.SectionTabs[i].Label, sideW, 46f,
						active: s.CreditsPanel.ActiveSectionIdx == i))
					{
						s.CreditsPanel.ActiveSectionIdx = i;
						s.CreditsPanel.ToastFeedback = "";
						s.CreditsScroll.ResetScroll();
					}
				}

				ui.Div("cr_side_grow").Grow(1f).Dispose();

				using (ui.Column("cr_side_note").Width(sideW).Shrink(0f).Pad(12f, 14f).Gap(5f)
					.Bg(EgoColor.FromRgba(8, 16, 28, 224))
					.Border(1.2f, CyberTokens.CyanHairline)
					.Chamfer(8f, 8f, 8f, 8f))
				{
					ui.Label("crs_h", "提示").Bold().FontSize(13f).Color(CyberTokens.LimeBright);
					ui.Label("crs_b", "点击右侧任意开源组件卡片，即可展开阅读完整的标准许可证条款并支持一键复制。")
						.Width(sideW - 28f).FontSize(11.8f).Color(CyberTokens.TextMuted);
				}
			}

			// Right Clamped Scrollable Credits & Licenses Stream
			using (ui.Column("cr_right")
				.Position(EgoPosition.Absolute).Inset(bodyTop, rightX).Size(rightW, bodyH))
			{
				EgoClampedScroll.Render(
					ui,
					host,
					"cr_scr",
					s.CreditsScroll,
					rightW,
					bodyH,
					(u, cw) =>
					{
						using (u.Column("cr_inner").Width(cw).Pad(4f, 6f).Gap(12f))
						{
							CyberCreditsPanel.RenderContent(
								u,
								"lob_cred",
								s.CreditsPanel,
								MathF.Max(220f, cw - 12f),
								showInlineSectionTabs: false,
								onResetParentScroll: () => s.CreditsScroll.ResetScroll());
						}
					},
					wheelStepPx: 54f,
					allowScroll: !s.HasAnyModalOverlay);
			}
		}
	}

	internal static DuelHudState.DeckItem? GetSelectedPlayerDeck(MainLobbyState s) =>
		s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPlayerDeckIdx, 0, s.PlayerDecks.Count - 1)] : null;

	internal static DuelHudState.DeckItem? GetSelectedBotDeck(MainLobbyState s) =>
		s.BotDecks.Count > 0 ? s.BotDecks[Math.Clamp(s.SelectedBotDeckIdx, 0, s.BotDecks.Count - 1)] : null;

	private static void LaunchCurrentModeDuel(MainLobbyState s, in Callbacks cb)
	{
		DuelModeDescriptor mode = GetDuelMode(s.SelectedDuelModeIdx);
		bool spectate = mode.Key == "spectate";
		string modeKey = spectate ? "single_1v1" : mode.Key;
		string pid = GetSelectedPlayerDeck(s)?.Id ?? "builtin:starlight_aria";
		string bid = GetSelectedBotDeck(s)?.Id ?? "builtin:vanguard_leon";
		string ptId = s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPartnerDeckIdx, 0, s.PlayerDecks.Count - 1)].Id : pid;
		string b2Id = s.BotDecks.Count > 0 ? s.BotDecks[Math.Clamp(s.SelectedOpp2DeckIdx, 0, s.BotDecks.Count - 1)].Id : bid;
		s.SessionDuelsPlayed++;
		s.MarkMissionProgress("play_duel", s.SessionDuelsPlayed);
		cb.StartDuel(modeKey, pid, bid, ptId, b2Id, spectate, false);
	}

	private static void LaunchSpectateDuel(MainLobbyState s, in Callbacks cb)
	{
		string pid = GetSelectedPlayerDeck(s)?.Id ?? "builtin:starlight_aria";
		string bid = GetSelectedBotDeck(s)?.Id ?? "builtin:vanguard_leon";
		cb.StartDuel("single_1v1", pid, bid, pid, bid, true, false);
	}
}
