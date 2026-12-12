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
public static partial class MainLobbyViews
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
		Action<string>? PlaySfx = null,
		Action? OpenPortraitPicker = null);

	private readonly record struct DuelModeDescriptor(string Key, string Title, string EnTitle, string Desc, EgoColor AccentTop, EgoColor AccentBot, EgoColor RingCol);

	private const int DuelModeCount = 4;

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

	public static void RenderAll(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		s.DeckPickerSearchRect = default;

		switch (s.CurrentScreen)
		{
			case LobbyScreen.Title:
				RenderTitleScreen(ui, s, in cb);
				break;
			case LobbyScreen.Home:
				RenderHomeScreen(ui, host, s, in cb);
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
				MainLobbyWorldEntryViews.RenderWorldEntry(ui, host, s, in cb);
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
			RenderLobbySubmenuDrawer(ui, host, s, in cb);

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
		bool compact = usableW < 1160f || vpH - padT - padB < 620f;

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
						ui.Label("dh_lc1", compact ? mode.EnTitle : $"EgoPro {mode.EnTitle}").Ellipsis(1).Bold().FontSize(14f).Color(CyberTokens.LimeBright);
						bool showEgoCap = s.DeveloperMode && string.Equals(s.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
						string engLbl = showEgoCap ? "EgoOCG [实验性]" : "OCGCore 原生";
						ui.Label("dh_lc2", compact ? engLbl : $"规则核心：{engLbl}").Ellipsis(1).Bold().FontSize(13f).Color(showEgoCap ? CyberTokens.Gold : CyberTokens.TextMuted);
					}

					// Center Big Mode Emblem Stage
					using (ui.Column("dh_l_hero").Grow(1f).Width(leftW).Pad(compact ? 12 : 22).Gap(compact ? 6 : 12)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(mode.AccentTop).Grad(ui, mode.AccentBot, 135f))
					{
						float emblemSize = compact ? 84f : 112f;
						using (ui.Row("dh_crest").Size(emblemSize, emblemSize).Shrink(0f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.PanelGlass)
							.Border(3f, mode.RingCol).Chamfer(26f, 26f, 26f, 26f)
							.Shadow(0f, 0f, 28f, mode.RingCol.WithAlpha(0.55f)))
						{
							string emblem = s.SelectedDuelModeIdx switch { 1 => "Bo3", 2 => "2v2", 3 => "AI", _ => "1v1" };
							ui.Label("dh_cg", emblem).Bold().FontSize(compact ? 25 : 34).Color(mode.RingCol);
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
								string shortMode = i switch { 0 => "1v1", 1 => "BO3", 2 => "2v2", _ => "AI" };
								string shortTitle = i switch { 0 => "标准决斗", 1 => "换备赛", 2 => "搭档双打", _ => "观战" };
								ui.Label($"dhm_e_{i}", compact ? shortMode : dm.EnTitle).Bold().FontSize(11f).Color(sel ? CyberTokens.LimeBright : CyberTokens.CyanBright).Ellipsis(1);
								ui.Label($"dhm_t_{i}", compact ? shortTitle : dm.Title).Bold().FontSize(12.5f).Color(CyberTokens.TextPrimary).Ellipsis(1);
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
							if (CyberPrimitives.SubmenuRow(ui, "dh_eng", compact ? "规则核心" : "规则核心切换 [实验性]", rightW, 46f,
								rightHint: isEgo ? "EgoOCG [实验性]" : "OCGCore (原生)"))
							{
								s.OcgEngine = isEgo ? "native" : "ego_ocg";
								cb.EmitLobbyAction("set_ocg_engine:" + s.OcgEngine);
							}
						}

						DuelHudState.DeckItem? bot1 = GetSelectedBotDeck(s);
						if (CyberPrimitives.SubmenuRow(ui, "dh_bot1", s.SelectedDuelModeIdx == 2 ? "对手 1 卡组" : "对手卡组", rightW, 46f,
							rightHint: bot1 is not null ? CyberDeckBoxCard.CleanDeckLabel(bot1.Name) : "默认"))
							OpenEmbeddedDeckPicker(s, "bot1");

						if (s.SelectedDuelModeIdx == 2)
						{
							DuelHudState.DeckItem? pt = s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPartnerDeckIdx, 0, s.PlayerDecks.Count - 1)] : null;
							if (CyberPrimitives.SubmenuRow(ui, "dh_pt", "搭档卡组", rightW, 46f,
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
							if (CyberPrimitives.SubmenuRow(ui, "dh_cfg", "规则设置", rightW, 46f, rightHint: tmTxt))
								cb.OpenSettings();
						}
					}

					// Bottom Right: Active Player Deck 3D Box Card + Giant Acid-Lime DUEL Button!
					using (ui.Column("dh_r_bot").Width(rightW).Gap(12f).Shrink(0f))
					{
						DuelHudState.DeckItem? pDeck = GetSelectedPlayerDeck(s);
						using (var dCard = ui.Column("dh_pdeck_card").Width(rightW).Height(compact ? 108 : 150).Pad(10f, 14f).Gap(6f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgModalBot)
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
								ui, "dh_pd_gfx", rightW - 40f, compact ? 48f : 86f, caseCol,
								pDeck?.PickupCodes ?? [], cb.ResolveCardArt);

							string nm = pDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(pDeck.Name) : "星光原创卡组";
							ui.Label("dh_pd_nm", $"切换出战牌组  ›  {nm}").Bold().FontSize(13.5f).MaxWidth(rightW - 30f).Ellipsis(1)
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
				.Size(vpW, topBarH).Pad(6f, padL - ui.Input.SafeArea.Left + ui.Input.SafeArea.Right, 6f, padL)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				using (CyberPrimitives.SectionRibbon(ui, $"{prefix}_hl", 50f))
				{
					if (CyberPrimitives.CircleBackButton(ui, $"{prefix}_back", 44f))
						onBack();
					ui.Label($"{prefix}_ht", title).MinWidth(0).Ellipsis(1).Bold().FontSize(20f).Color(EgoColor.White);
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

	private static void RenderLobbySubmenuDrawer(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		var safe = ui.Input.SafeViewportRect;
		float drawerW = MathF.Min(host.UiFontScale > 1.5f ? 510f : 420f, safe.Width);

		using (var scrim = ui.Div("lsub_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(105).Interactive().CapturePointer())
		{
			if (scrim.Clicked())
				s.SubmenuOpen = false;
		}

		using (ui.Column("lsub_drawer")
			.Position(EgoPosition.Fixed).Inset(0f, safe.Right - drawerW).Size(vpW - safe.Right + drawerW, vpH).ZIndex(106)
			.Pad(16f + ui.Input.SafeArea.Top, 20f + ui.Input.SafeArea.Right, 16f + ui.Input.SafeArea.Bottom, 20f).Gap(10f)
			.Bg(CyberTokens.BgSubmenuPanel)
			.Border(1.4f, CyberTokens.CyanHairline)
			.Shadow(-12f, 0f, 36f, MainLobbyViews.Shade)
			.CapturePointer())
		{
			float rowW = drawerW - 40f;

			using (ui.Row("lsub_hdr").Width(rowW).Height(42f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("lsub_t", "系统菜单").Bold().FontSize(19f).Color(CyberTokens.TextPrimary);
				if (CyberPrimitives.CircleCloseButton(ui, "lsub_x", 42f))
					s.SubmenuOpen = false;
			}
			CyberPrimitives.CyanGlowDivider(ui, "lsub_div", rowW);
			var callbacks = cb;
			EgoClampedScroll.Render(ui, host, "lsub_scroll", s.SubmenuScroll, rowW, MathF.Max(48, safe.Height - 106f),
				(u, w) => RenderSubmenuItems(u, s, w, in callbacks), allowScroll: !s.NoticeDialogOpen);
		}
	}

	private static void RenderSubmenuItems(EgoUi ui, MainLobbyState s, float rowW, in Callbacks cb)
	{
		using (ui.Column("items").Width(rowW).Gap(9f).Shrink(0f))
		{
			ui.Label("lsub_g1", "玩法与设置").FontSize(12.5f).Color(CyberTokens.TextMuted);
			if (CyberPrimitives.SubmenuRow(ui, "lsub_theme", "界面配色", rowW, 46f, rightHint: EgoProThemes.Current.Name, accentPrimary: true))
			{
				string nextId = EgoProThemes.CycleNext(showToast: true);
				cb.EmitLobbyAction($"set_ui_theme:{nextId}");
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_set", "游戏设置", rowW, 46f))
			{
				s.SubmenuOpen = false;
				cb.OpenSettings();
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_dk", "卡组编辑", rowW, 48f))
			{
				s.SubmenuOpen = false;
				cb.OpenDeckEditor();
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_ch", "创作工坊", rowW, 48f, rightHint: "Studio"))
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
			if (CyberPrimitives.SubmenuRow(ui, "lsub_cg", "CG 事件画廊", rowW, 48f, rightHint: cgHint))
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
			if (CyberPrimitives.SubmenuRow(ui, "lsub_ygo", "扫描外部素材", rowW, 48f, rightHint: s.HasExternalData ? "已挂载" : "BYOD"))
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
			if (CyberPrimitives.SubmenuRow(ui, "lsub_credits", "关于 EgoPro 与开源许可", rowW, 48f))
			{
				s.SubmenuOpen = false;
				s.CreditsPanel.ActiveSectionIdx = 0;
				s.CreditsScroll.ResetScroll();
				s.NavigateTo(LobbyScreen.Credits);
			}
			if (CyberPrimitives.SubmenuRow(ui, "lsub_notice", "原作与非商用声明", rowW, 48f))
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
				s.HistoryReturnFocus.Clear();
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
					.Bg(CyberTokens.BgSettingCard)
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
