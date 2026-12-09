using EgoGui.Core;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 赛博电竞风主界面 / 大厅 Godot 4.7 <c>[Tool]</c> EgoGui 宿主控件：
/// 承载标题页、主大厅、决斗模式台、任务墙、单人训练/外置 EraScript 篇章、登场卡片画廊、右侧滑出副菜单与嵌入式 3D 卡盒选择墙。
/// </summary>
[Tool]
[GlobalClass]
public partial class MainLobbyEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void StartDuelFromLobbyRequestedEventHandler(
		string modeKey, string playerDeckId, string botDeckId, string partnerDeckId, string opp2DeckId, bool spectate, bool startVnStory);
	[Signal] public delegate void OpenDeckEditorRequestedEventHandler();
	[Signal] public delegate void OpenCharacterEditorRequestedEventHandler();
	[Signal] public delegate void OpenSettingsRequestedEventHandler();
	[Signal] public delegate void StartSolitairePracticeRequestedEventHandler(string deckId);
	[Signal] public delegate void LobbyActionRequestedEventHandler(string action);
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);

	private int _editorPreviewScreen = (int)LobbyScreen.Home;

	[Export(PropertyHint.Enum, "Title,Home,DuelModeHub,MissionBoard,SoloHub,SoloGateList,SoloGateDetail,FeaturedCards,Credits,SpineGallery,WorldEntry,WorldNewGame,WorldLoadGame")]
	public int EditorPreviewScreen
	{
		get => _editorPreviewScreen;
		set
		{
			_editorPreviewScreen = Math.Clamp(value, 0, (int)LobbyScreen.WorldLoadGame);
			if (Engine.IsEditorHint())
			{
				_state.CurrentScreen = (LobbyScreen)_editorPreviewScreen;
				ApplyEditorPreviewState();
			}
		}
	}

	private readonly MainLobbyState _state = new();
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;

	protected override bool NeedsContinuousRedraw => !ReducedMotion && !LowEffectsMode;
	private string _playerGenderKey = "male";
	private string _playerAvatarPath = "";

	public override void _Ready()
	{
		MainLobbyViews.Callbacks callbacks = BuildCallbacks();
		RenderCallback = ui => MainLobbyViews.RenderAll(ui, this, _state, in callbacks);

		if (Engine.IsEditorHint())
		{
			_state.CurrentScreen = (LobbyScreen)_editorPreviewScreen;
			ApplyEditorPreviewState();
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				sync_catalog_snapshot(_bridge.get_catalog_snapshot());
				_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			}
			else
			{
				RefreshPlayerAvatarTexture();
				BuildSoloGates();
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_artLoader?.Dispose();
		_artLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		float dt = (float)Math.Clamp(delta, 0.0001, 0.05);
		_state.Tick(dt);

		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			int uploadBudget = IsMobilePlatform ? 2 : 4;
			if (_artLoader?.PumpGpuUploads(this, uploadBudget) == true)
				QueueRedraw();
			else if (_state.CurrentScreen == LobbyScreen.Title)
				QueueRedraw();

			if (_state.CurrentScreen == LobbyScreen.SpineGallery)
			{
				var g = _state.SpineGallery;
				if (g.ActiveInstance is { } inst && !g.Paused)
				{
					inst.TimeScale = g.TimeScale;
					inst.Update(dt);
					QueueRedraw();
				}
			}
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			HandleKeyboardShortcuts();
			SyncLobbyNativeLineEdits();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeShortcut(Key.Escape, allowWhenLineEditFocused: true))
		{
			handle_back_action();
			return;
		}

		if (_state.CurrentScreen == LobbyScreen.Title &&
			!_state.SubmenuOpen && !_state.NoticeDialogOpen &&
			(ConsumeShortcut(Key.Enter) || ConsumeShortcut(Key.KpEnter) || ConsumeShortcut(Key.Space)))
		{
			_state.NavigateTo(LobbyScreen.Home);
			EmitSfx("button");
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_lobby(bool startAtTitle = false)
	{
		if (Engine.IsEditorHint()) return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			UiFontScale = _bridge.UserSettings.UiFontScale;
			if (_artLoader is null)
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
			else
				_artLoader.UpdateMount(svc.Mount);
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
		}

		_state.SubmenuOpen = false;
		_state.ActiveDeckPickerSeat = "";
		_state.NoticeDialogOpen = false;
		_state.SoloNodeDrawerOpen = false;
		_state.InspectedFeaturedCardCode = 0;
		_state.CreditsPanel.CloseOverlayIfOpen();
		_state.History.Clear();
		_state.CurrentScreen = startAtTitle ? LobbyScreen.Title : LobbyScreen.Home;
		Visible = true;
		QueueRedraw();
	}

	public void close_lobby()
	{
		_state.SubmenuOpen = false;
		_state.ActiveDeckPickerSeat = "";
		_state.NoticeDialogOpen = false;
		_state.CreditsPanel.CloseOverlayIfOpen();
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	public bool is_lobby_open() => Visible;

	public bool is_on_title_screen() => Visible && _state.CurrentScreen == LobbyScreen.Title;

	public void open_credits(string inspectLicenseId = "")
	{
		_state.CreditsPanel.ActiveSectionIdx = 0;
		_state.CreditsScroll.ResetScroll();
		_state.NavigateTo(LobbyScreen.Credits);
		if (!string.IsNullOrWhiteSpace(inspectLicenseId))
		{
			_state.CreditsPanel.SelectedLicenseId = inspectLicenseId;
			_state.CreditsPanel.LicenseModalScroll.ResetScroll();
		}
		Visible = true;
		QueueRedraw();
	}

	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		if (_state.NavigateBack())
		{
			EmitSfx("button");
			return true;
		}
		return false;
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, 1.80f);
		QueueRedraw();
	}

	public void select_player_deck_by_id(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId)) return;
		for (int i = 0; i < _state.PlayerDecks.Count; i++)
		{
			if (string.Equals(_state.PlayerDecks[i].Id, deckId, StringComparison.OrdinalIgnoreCase))
			{
				_state.SelectedPlayerDeckIdx = i;
				break;
			}
		}
		QueueRedraw();
	}

	public void notify_duel_completed()
	{
		_state.SessionDuelsPlayed++;
		_state.MarkMissionProgress("play_duel", _state.SessionDuelsPlayed);
	}

	public void notify_deck_editor_visited()
	{
		_state.SessionDeckEdits++;
		_state.MarkMissionProgress("open_deck_editor", _state.SessionDeckEdits);
	}

	public void sync_session_progress(int duelsPlayed, int practiceRuns, int deckEdits)
	{
		if (duelsPlayed > _state.SessionDuelsPlayed)
		{
			_state.SessionDuelsPlayed = duelsPlayed;
			_state.MarkMissionProgress("play_duel", duelsPlayed);
		}
		if (practiceRuns > _state.SessionPracticeRuns)
		{
			_state.SessionPracticeRuns = practiceRuns;
			_state.MarkMissionProgress("solo_practice", practiceRuns);
		}
		if (deckEdits > _state.SessionDeckEdits)
		{
			_state.SessionDeckEdits = deckEdits;
			_state.MarkMissionProgress("open_deck_editor", deckEdits);
		}
		QueueRedraw();
	}

	public void refresh_after_external_data_change()
	{
		if (Engine.IsEditorHint()) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			_artLoader?.ClearPendingQueue();
			_artLoader?.UpdateMount(svc.Mount);
			ClearDynamicLruTextures();
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
		}
		QueueRedraw();
	}

	public void sync_catalog_snapshot(Godot.Collections.Dictionary cat)
	{
		if (cat.Count == 0) return;

		_state.PlayerName = ReadStr(cat, "player_name", EraGenderRules.DefaultPlayerName);
		_playerGenderKey = ReadStr(cat, "player_gender", "male");
		_state.PlayerGenderLabel = ReadStr(cat, "player_gender_label", "男性");
		_state.TotalCardCount = ReadInt(cat, "total_card_count", 0);
		_state.HasExternalData = ReadBool(cat, "has_external_data", false);
		_state.ExternalClientKind = ReadStr(cat, "external_client_kind", "内置原创星光卡包");
		_state.HasExternalEraScript = ReadBool(cat, "has_external_era_script", false);
		_state.LoadedScriptsCount = ReadInt(cat, "loaded_scripts_count", 0);
		_state.ModsCount = ReadInt(cat, "mods_count", 0);
		_state.DeveloperMode = ReadBool(cat, "developer_mode", false);
		_state.OcgEngine = _state.DeveloperMode ? ReadStr(cat, "ocg_engine", "native") : "native";
		_state.TurnTimerSeconds = ReadInt(cat, "turn_timer_seconds", 0);

		string notice = ReadStr(cat, "launcher_notice", "");
		if (!string.IsNullOrWhiteSpace(notice))
			_state.LauncherNotice = notice;

		if (cat.ContainsKey("avatars") && cat["avatars"].VariantType == Variant.Type.Dictionary)
		{
			var av = cat["avatars"].AsGodotDictionary();
			_playerAvatarPath = ReadStr(av, "player", "");
		}
		RefreshPlayerAvatarTexture();

		if (_state.HasExternalData || _state.HasExternalEraScript)
			_state.MarkMissionProgress("byod_mount", 1);

		string prevPlayerId = MainLobbyViews.GetSelectedPlayerDeck(_state)?.Id ?? "";
		string prevBotId = MainLobbyViews.GetSelectedBotDeck(_state)?.Id ?? "";

		_state.PlayerDecks.Clear();
		if (cat.ContainsKey("player_decks") && cat["player_decks"].VariantType == Variant.Type.Array)
		{
			foreach (Variant v in cat["player_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.PlayerDecks.Add(ParseDeckItem(v.AsGodotDictionary()));
		}

		_state.BotDecks.Clear();
		if (cat.ContainsKey("bot_decks") && cat["bot_decks"].VariantType == Variant.Type.Array)
		{
			foreach (Variant v in cat["bot_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.BotDecks.Add(ParseDeckItem(v.AsGodotDictionary()));
		}

		string prefPlayerId = ReadStr(cat, "selected_player_deck_id", prevPlayerId);
		string prefBotId = ReadStr(cat, "selected_bot_deck_id", prevBotId);
		string prefPartnerId = ReadStr(cat, "selected_partner_deck_id", "");
		string prefOpp2Id = ReadStr(cat, "selected_opp2_deck_id", "");

		_state.SelectedPlayerDeckIdx = FindDeckIndex(_state.PlayerDecks, prefPlayerId, _state.SelectedPlayerDeckIdx);
		_state.SelectedBotDeckIdx = FindDeckIndex(_state.BotDecks, prefBotId, _state.SelectedBotDeckIdx);
		_state.SelectedPartnerDeckIdx = FindDeckIndex(_state.PlayerDecks, prefPartnerId, _state.SelectedPartnerDeckIdx);
		_state.SelectedOpp2DeckIdx = FindDeckIndex(_state.BotDecks, prefOpp2Id, _state.BotDecks.Count > 1 ? 1 : 0);

		string duelMode = ReadStr(cat, "duel_mode", "single_1v1");
		if (duelMode == "tag_2v2") _state.SelectedDuelModeIdx = 2;
		else if (duelMode == "match_bo3") _state.SelectedDuelModeIdx = 1;

		if (_bridge?.Service is { } svc && _artLoader is not null)
			_artLoader.UpdateMount(svc.Mount);

		BuildSoloGates();
		QueueRedraw();
	}

	// =========================================================================
	// Callbacks & Art / Data Resolution
	// =========================================================================

	private MainLobbyViews.Callbacks BuildCallbacks() => new(
		StartDuel: (modeKey, pDeck, bDeck, ptDeck, b2Deck, spectate, startVn) =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.StartDuelFromLobbyRequested, modeKey, pDeck, bDeck, ptDeck, b2Deck, spectate, startVn);
		},
		OpenDeckEditor: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenDeckEditorRequested);
		},
		OpenCharacterEditor: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenCharacterEditorRequested);
		},
		OpenSettings: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenSettingsRequested);
		},
		StartSolitairePractice: deckId =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.StartSolitairePracticeRequested, deckId ?? "");
		},
		EmitLobbyAction: action =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, action ?? "");
		},
		ResolveCardArt: ResolveCardArtVisual,
		LookupCard: code =>
		{
			if (code <= 0) return null;
			if (Engine.IsEditorHint())
				return BuildEditorPreviewCard(code);
			DuelBackendService? svc = _bridge?.Service;
			return svc is not null && svc.NamedCards.TryGetCard(code, out NamedCard? nc) ? nc : null;
		},
		ResolveMonsterGender: code =>
			_bridge?.Service?.MonsterGenders.GetMonsterGender(code) ?? EraGenderRules.DefaultMonsterGender,
		GetCosmetics: () => _bridge?.Service?.Cosmetics,
		GetSpineCatalog: () => _bridge?.SpineService?.Catalog ?? SpineAssetCatalog.Empty,
		SelectSpineDescriptor: SelectSpineGalleryDescriptor,
		RefreshWorldSaves: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			QueueRedraw();
		},
		QuickContinueWorld: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.QuickContinueLatestWorld();
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("继续游戏", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		StartNewWorldGame: opts =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.StartNewWorldGame(opts);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("开始新游戏", res.Message, EgoStatusIntent.Danger, 3.0f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("duel_start");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		LoadWorldSaveSlot: slotId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.LoadWorldFromSlot(slotId);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("读取存档", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		DeleteWorldSaveSlot: slotId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.DeleteWorldSaveSlot(slotId);
			_state.WorldSaveCatalog = res.Catalog;
			EgoProThemes.NotifyToast("删除存档", res.Message, res.Success ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.2f);
			EmitSfx(res.Success ? "cancel" : "button");
			QueueRedraw();
		});

	private void SelectSpineGalleryDescriptor(SpineAssetDescriptor desc)
	{
		var g = _state.SpineGallery;
		var svc = _bridge?.SpineService;
		if (svc is null)
		{
			g.StatusMessage = "Spine 服务尚未初始化";
			return;
		}

		int gen = ++g.LoadGeneration;
		g.ActiveKey = desc.Key;
		g.ActiveDescriptor = desc;
		g.ActiveInstance = null;
		g.IsLoading = true;
		g.StatusMessage = $"正在加载 {desc.Key}...";

		svc.RequestDescriptor(desc, gen, (asset, error) =>
		{
			if (g.LoadGeneration != gen)
				return;

			g.IsLoading = false;
			if (asset is null)
			{
				g.StatusMessage = string.IsNullOrWhiteSpace(error) ? $"加载失败: {desc.Key}" : $"加载失败: {error}";
				QueueRedraw();
				return;
			}

			var inst = asset.CreateInstance();
			inst.TimeScale = g.TimeScale;
			if (!string.IsNullOrWhiteSpace(desc.PreferredSkin))
				inst.SetSkin(desc.PreferredSkin);
			string? anim = inst.ResolveDefaultAnimationName(desc.PreferredAnimation);
			if (anim is not null)
				inst.SetAnimation(0, anim, g.Loop, 0f);

			g.ActiveInstance = inst;
			g.Paused = false;
			g.StatusMessage = "";
			QueueRedraw();
		});
		QueueRedraw();
	}

	private CyberDeckBoxCard.CardVisual ResolveCardArtVisual(int code)
	{
		if (code <= 0 || Engine.IsEditorHint())
			return default;

		int cardType = 0;
		int attr = 0;
		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) && nc is not null)
		{
			cardType = nc.Type;
			attr = nc.Attribute;
			alias = nc.Alias;
		}

		if (_artLoader is null && _bridge?.Service is { } svc)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);

		ulong texId = _artLoader is not null
			? _artLoader.RequestOrGetTextureId(this, code, alias, cardType, attr, highRes: false)
			: 0UL;
		return new CyberDeckBoxCard.CardVisual(texId, cardType);
	}

	private void SyncLobbyNativeLineEdits()
	{
		BeginNativeLineEditSync();
		bool showNewGameName = IsVisibleInTree()
			&& _state.CurrentScreen == LobbyScreen.WorldNewGame
			&& _state.NewGameStep == 1
			&& _state.NewGameNameInputRect.Width > 20f;
		if (showNewGameName)
		{
			SyncNativeLineEdit(
				"newgame_player_name",
				_state.NewGameNameInputRect,
				_state.NewGamePlayerName,
				"输入主角姓名（默认：玩家）...",
				onChanged: txt => _state.NewGamePlayerName = txt,
				visible: true,
				fontSize: 14f);
		}
		bool showDeckSearch = IsVisibleInTree()
			&& !string.IsNullOrEmpty(_state.ActiveDeckPickerSeat)
			&& _state.DeckPickerSearchRect.Width > 20f;
		if (showDeckSearch)
		{
			SyncNativeLineEdit(
				"lobby_deck_search",
				_state.DeckPickerSearchRect,
				_state.DeckPickerSearch,
				"输入卡组名关键词筛选...",
				onChanged: txt =>
				{
					_state.DeckPickerSearch = txt;
					_state.DeckPickerScroll.ResetScroll();
				},
				visible: true,
				fontSize: 13.5f);
		}
		bool showSpineSearch = IsVisibleInTree()
			&& _state.CurrentScreen == LobbyScreen.SpineGallery
			&& !_state.SubmenuOpen
			&& _state.SpineGallery.SearchBoxRect.Width > 20f;
		if (showSpineSearch)
		{
			SyncNativeLineEdit(
				"lobby_spine_search",
				_state.SpineGallery.SearchBoxRect,
				_state.SpineGallery.SearchQuery,
				"搜索卡密 / 卡名 / 骨骼 ID...",
				onChanged: txt =>
				{
					_state.SpineGallery.SearchQuery = txt;
					_state.SpineGallery.ListScroll.ResetScroll();
				},
				visible: true,
				fontSize: 13f);
		}
		EndNativeLineEditSync();
	}

	private void RefreshPlayerAvatarTexture()
	{
		Texture2D tex = DuelAvatarRegistry.ResolveAvatarTexture("player", _playerAvatarPath, _playerGenderKey);
		_state.PlayerAvatarTexId = RegisterTexture("lobby_avatar:player", tex);
	}

	private void EmitSfx(string key)
	{
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaySfxRequested, key);
	}

	// =========================================================================
	// Dynamic Solo Gates Builder (100% Original Built-in + External EraScript)
	// =========================================================================

	private void BuildSoloGates()
	{
		_state.SoloGates.Clear();

		string firstPlayerDeck = _state.PlayerDecks.Count > 0 ? _state.PlayerDecks[0].Id : "builtin:starlight_aria";
		string secondPlayerDeck = _state.PlayerDecks.Count > 1 ? _state.PlayerDecks[1].Id : firstPlayerDeck;
		string firstBotDeck = _state.BotDecks.Count > 0 ? _state.BotDecks[0].Id : "builtin:vanguard_leon";
		string secondBotDeck = _state.BotDecks.Count > 1 ? _state.BotDecks[1].Id : firstBotDeck;

		int[] firstDeckCards = CollectFeaturedCards(firstPlayerDeck, _state.PlayerDecks.FirstOrDefault()?.PickupCodes);
		int[] botDeckCards = CollectFeaturedCards(firstBotDeck, _state.BotDecks.FirstOrDefault()?.PickupCodes);
		int[] secondDeckCards = CollectFeaturedCards(secondPlayerDeck, _state.PlayerDecks.Count > 1 ? _state.PlayerDecks[1].PickupCodes : null);

		if (_state.HasExternalEraScript)
		{
			_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
				Id: "external_erascript_gate",
				Title: "外置 EraScript 剧本篇章",
				CategoryTag: "外置剧本 · Gal 联动",
				ShortSubtitle: $"已载入 {_state.LoadedScriptsCount} 个外置 .ers/.erk 剧本 · 支持 F5 热重载",
				Overview: "由外部独立项目目录（scripts/ + data/ + localization/ + mods/）驱动的互动剧情与决斗口上篇章。进入剧情节点即可在决斗中触发 Gal 立绘演出、分支选项与实时数值反馈。",
				AccentTop: EgoColor.FromRgba(62, 24, 96, 244),
				AccentBot: EgoColor.FromRgba(20, 12, 42, 248),
				CoverCardCode: firstDeckCards.Length > 0 ? firstDeckCards[0] : 0,
				PlayerDeckId: firstPlayerDeck,
				BotDeckId: firstBotDeck,
				FeaturedCardCodes: firstDeckCards,
				IsExternalEraScript: true,
				HasNewAlert: true,
				Nodes:
				[
					new("ext_intro", "剧情", "story", "📖", 1, "序章 · 启动外置剧本联动决斗", "以当前已挂载的外部 EraScript 剧本进入互动视觉小说决斗流程，体验实时事件回传与口上分支。", "外置剧本体验", false),
					new("ext_practice", "练习", "practice", "⚔", 1, "单人展开试手 · 热身演练", "先在零干扰单人试手沙盒中检验当前卡组起手与展开路线，随后随时切入正式剧情战。", "展开路线验证", false),
					new("ext_duel", "决斗", "duel", "👑", 3, "剧本首领战 · 决胜切磋", "开启完整规则判定与 Gal 交互事件，与定制 AI 牌组展开 8000 LP 决斗。", "章节通关徽记", false),
				]));
		}

		_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
			Id: "gate_starlight_intro",
			Title: "星光咏叹 · 展开入门",
			CategoryTag: "基础训练 · 单人试手",
			ShortSubtitle: "熟悉 EgoPro 3D/2D 立体决斗盘、手牌扇面与连锁响应节奏",
			Overview: "面向初次体验 EgoPro 的原创引导章节。你将依次体验单人无干扰起手演练、连锁开关（自动/全开/关闭）与阶段切换、以及标准 8000 LP 教学切磋，并可直接预览登场牌组内的全部卡牌。",
			AccentTop: EgoColor.FromRgba(16, 62, 86, 244),
			AccentBot: EgoColor.FromRgba(8, 22, 42, 248),
			CoverCardCode: firstDeckCards.Length > 0 ? firstDeckCards[0] : 0,
			PlayerDeckId: firstPlayerDeck,
			BotDeckId: firstBotDeck,
			FeaturedCardCodes: firstDeckCards,
			IsExternalEraScript: false,
			HasNewAlert: true,
			Nodes:
			[
				new("sl_story_1", "剧情", "story", "📖", 1, "初识双引擎 · 立体决斗盘导览", "进入带交互演出的示范对局，直观熟悉怪兽区、魔陷区、场地魔法格与右键快检操作。", "基础导览完成", false),
				new("sl_prac_1", "练习", "practice", "⚔", 1, "单人试手 · 起手与召唤演练", "使用当前主战牌组启动零对手干扰的单人展开试手，测试起手概率、通召与特殊召唤连段。", "展开熟练度 +1", false),
				new("sl_duel_1", "决斗", "duel", "⚔", 2, "实战演练 · 星光首战", "与标准 AI 展开完整 1v1 8000 LP 对战，实战演练战阶攻击与墓地资源回收。", "入门勋章", false),
				new("sl_duel_2", "决斗", "duel", "👑", 3, "进阶考验 · 连锁攻防", "面对更具进攻性的 AI 卡组，善用速攻魔法、陷阱反制与卡组编辑器优化构筑。", "星光徽记", false),
			]));

		_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
			Id: "gate_vanguard_tactics",
			Title: "苍雷战骑 · 攻防演武",
			CategoryTag: "实战挑战 · AI 切磋",
			ShortSubtitle: "高强度场面压制与解场反击演练 · 检验手坑与打点配置",
			Overview: "以对手 AI 主战构筑为核心的攻防试炼篇章。通过拆解高攻怪兽阵线与后场盖卡，磨炼后手突破能力与连锁排序技巧；你也可以随时点击右上角查看本篇章的登场卡片。",
			AccentTop: EgoColor.FromRgba(72, 48, 16, 244),
			AccentBot: EgoColor.FromRgba(26, 16, 8, 248),
			CoverCardCode: botDeckCards.Length > 0 ? botDeckCards[0] : (firstDeckCards.Length > 0 ? firstDeckCards[0] : 0),
			PlayerDeckId: firstPlayerDeck,
			BotDeckId: firstBotDeck,
			FeaturedCardCodes: botDeckCards.Length > 0 ? botDeckCards : firstDeckCards,
			IsExternalEraScript: false,
			HasNewAlert: false,
			Nodes:
			[
				new("vg_prac_1", "练习", "practice", "⚔", 2, "后手突破模拟 · 单人试手", "在单人试手模式中练习关键解场组件与额外卡组连接展开路线。", "突破演练 +1", false),
				new("vg_duel_1", "决斗", "duel", "⚔", 3, "前哨遭遇战 · 苍雷先锋", "迎战进攻型 AI 卡组，体验高节奏战斗阶段攻防。", "演武印记", false),
				new("vg_duel_2", "决斗", "duel", "👑", 4, "总决演武 · 全力对抗", "以完整构筑挑战对手最强展开路线，检验主/副卡组抗压能力。", "苍雷优胜徽章", false),
			]));

		_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
			Id: "gate_tag_synergy",
			Title: "双打协奏 · 2v2 联合作战",
			CategoryTag: "协同模拟 · 构筑拓展",
			ShortSubtitle: "共享 16000 LP 与场面联动 · 构筑互补卡组与 AI 搭档并肩作战",
			Overview: "探索 EgoPro 原生支持的 2v2 搭档双打机制。了解与搭档共享场地与生命值时的资源留存策略，并可通过决斗模式台自由指定四位席位的出战卡组。",
			AccentTop: EgoColor.FromRgba(14, 62, 54, 244),
			AccentBot: EgoColor.FromRgba(8, 22, 28, 248),
			CoverCardCode: secondDeckCards.Length > 0 ? secondDeckCards[0] : (firstDeckCards.Length > 0 ? firstDeckCards[0] : 0),
			PlayerDeckId: secondPlayerDeck,
			BotDeckId: secondBotDeck,
			FeaturedCardCodes: secondDeckCards.Length > 0 ? secondDeckCards : firstDeckCards,
			IsExternalEraScript: false,
			HasNewAlert: false,
			Nodes:
			[
				new("tag_prac_1", "练习", "practice", "⚔", 2, "搭档卡组熟悉 · 单人演练", "上手体验备选牌组的起手节奏与核心展开终端。", "协同基础", false),
				new("tag_duel_1", "决斗", "duel", "⚔", 3, "双人演习赛 · 联手迎敌", "携带选定牌组进入实战切磋，体验 16000 LP 双人协同作战。", "协奏徽章", false),
			]));

		_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
			Id: "gate_match_bo3",
			Title: "三局两胜 · Bo3 换备试炼",
			CategoryTag: "竞技赛制 · 副卡组",
			ShortSubtitle: "完整 Match Bo3 流程 · 局间自动切入副卡组换备与对手情报面板",
			Overview: "体验竞技级 Match Bo3 赛制：每局结束后自动进入 120 秒换副卡组编辑器，并在右侧展示上一局对手亮出的卡牌情报，演练针对性换备与后手对策。",
			AccentTop: EgoColor.FromRgba(46, 26, 78, 244),
			AccentBot: EgoColor.FromRgba(14, 10, 30, 248),
			CoverCardCode: firstDeckCards.Length > 1 ? firstDeckCards[1] : (firstDeckCards.Length > 0 ? firstDeckCards[0] : 0),
			PlayerDeckId: firstPlayerDeck,
			BotDeckId: secondBotDeck,
			FeaturedCardCodes: firstDeckCards,
			IsExternalEraScript: false,
			HasNewAlert: false,
			Nodes:
			[
				new("bo3_prac_1", "练习", "practice", "⚔", 2, "主/副卡组起手检验", "在单人试手中验证针对卡的上手率与展开稳定性。", "换备预热", false),
				new("bo3_duel_1", "决斗", "duel", "👑", 4, "Bo3 竞技正赛 · 换备对决", "直接开启三局两胜 Match 决斗，检验完整竞技构筑与换备策略。", "竞技优胜徽记", false),
			]));

		_state.SelectedSoloGateIdx = Math.Clamp(_state.SelectedSoloGateIdx, 0, Math.Max(0, _state.SoloGates.Count - 1));
		_state.LastPlayedSoloGateIdx = Math.Clamp(_state.LastPlayedSoloGateIdx, 0, Math.Max(0, _state.SoloGates.Count - 1));
	}

	private int[] CollectFeaturedCards(string deckId, int[]? fallbackPickups)
	{
		var ordered = new List<int>(24);
		var seen = new HashSet<int>();

		if (_bridge?.Service is { } svc && !string.IsNullOrWhiteSpace(deckId))
		{
			try
			{
				DeckPreviewData? preview = svc.DeckWorkspace.QuickLoadDeckPreview(deckId);
				if (preview is not null)
				{
					foreach (int c in preview.PickupCodes)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Extra)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Main)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Side)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
				}
			}
			catch
			{
				// 某些内置/外部只读卡组若预览不可用则平滑回退到 PickupCodes / 全部卡库前若干张
			}
		}

		if (fallbackPickups is not null)
		{
			foreach (int c in fallbackPickups)
				if (c > 0 && seen.Add(c)) ordered.Add(c);
		}

		if (ordered.Count < 8 && _bridge?.Service?.NamedCards is { } repo)
		{
			foreach (NamedCard nc in repo.GetAllCards())
			{
				if (nc.Id > 0 && seen.Add(nc.Id))
				{
					ordered.Add(nc.Id);
					if (ordered.Count >= 24) break;
				}
			}
		}

		return ordered.Count > 36 ? ordered.GetRange(0, 36).ToArray() : ordered.ToArray();
	}

	// =========================================================================
	// Godot Editor WYSIWYG Preview Data (100% Original Mock Samples)
	// =========================================================================

	public void set_preview_screen_for_test(int screenEnum, int newGameStep = 0)
	{
		if (_bridge is not null)
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
		_state.CurrentScreen = (LobbyScreen)screenEnum;
		_state.NewGameStep = Math.Clamp(newGameStep, 0, 3);
		_state.NewGamePlayerName = string.IsNullOrWhiteSpace(_state.PlayerName) ? EraGenderRules.DefaultPlayerName : _state.PlayerName;
		QueueRedraw();
	}

	private void ApplyEditorPreviewState()
	{
		if (!Engine.IsEditorHint()) return;

		_state.PlayerName = "玩家 (预览)";
		_state.PlayerGenderLabel = "男性";
		_state.TotalCardCount = 128;
		_state.HasExternalData = false;
		_state.ExternalClientKind = "内置原创星光卡包";
		_state.HasExternalEraScript = false;
		_state.LoadedScriptsCount = 0;
		_state.ModsCount = 0;
		_state.OcgEngine = "native";
		RefreshPlayerAvatarTexture();

		_state.PlayerDecks.Clear();
		_state.PlayerDecks.Add(new DuelHudState.DeckItem("builtin:starlight_aria", "星光咏叹 · 初始构造", "builtin", 40, 15, 0, [90000001, 90000002, 90000003]));
		_state.PlayerDecks.Add(new DuelHudState.DeckItem("local:cyber_tempest", "苍穹疾风 · 自定义构筑", "local", 42, 15, 15, [90000004, 90000005, 90000006]));
		_state.BotDecks.Clear();
		_state.BotDecks.Add(new DuelHudState.DeckItem("builtin:vanguard_leon", "苍雷战骑 · 试作机", "builtin", 40, 10, 0, [90000007, 90000008, 90000009]));

		BuildSoloGates();

		if (_state.CurrentScreen == LobbyScreen.FeaturedCards && _state.FeaturedCardCodes.Count == 0)
		{
			_state.FeaturedCardsTitle = "星光咏叹 · 登场卡片 (预览)";
			_state.FeaturedCardCodes.AddRange([90000001, 90000002, 90000003, 90000004, 90000005, 90000006, 90000007, 90000008]);
		}

		RequestEditorPreviewRefresh();
	}

	private static NamedCard BuildEditorPreviewCard(int code) => new(
		id: code,
		ot: 3,
		alias: 0,
		setcode: 0,
		type: 0x21,
		level: 7,
		lScale: 0,
		rScale: 0,
		race: 0x2,
		attribute: 0x10,
		attack: 2500,
		defense: 2000,
		linkMarker: 0,
		name: $"星光试作卡牌 #{code % 100}",
		description: "（编辑器预览样本）①：展示 EgoPro 组件化赛博 UI 卡牌详情、光效卡框与自动换行排版效果。");

	// =========================================================================
	// Helpers
	// =========================================================================

	private static DuelHudState.DeckItem ParseDeckItem(Godot.Collections.Dictionary d)
	{
		int[]? pickups = null;
		if (d.ContainsKey("pickup_codes") && d["pickup_codes"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = d["pickup_codes"].AsGodotArray();
			if (arr.Count > 0)
			{
				pickups = new int[arr.Count];
				for (int i = 0; i < arr.Count; i++)
					pickups[i] = arr[i].AsInt32();
			}
		}

		return new DuelHudState.DeckItem(
			ReadStr(d, "id", ""),
			ReadStr(d, "name", ""),
			ReadStr(d, "source", ""),
			ReadInt(d, "main_count", 0),
			ReadInt(d, "extra_count", 0),
			ReadInt(d, "side_count", 0),
			pickups);
	}

	private static int FindDeckIndex(List<DuelHudState.DeckItem> list, string targetId, int fallback)
	{
		if (list.Count == 0) return 0;
		if (!string.IsNullOrWhiteSpace(targetId))
		{
			for (int i = 0; i < list.Count; i++)
				if (string.Equals(list[i].Id, targetId, StringComparison.OrdinalIgnoreCase))
					return i;
		}
		return Math.Clamp(fallback, 0, list.Count - 1);
	}

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;

	private static bool ReadBool(Godot.Collections.Dictionary d, string key, bool fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsBool() : fallback;
}
