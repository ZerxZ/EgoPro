using EgoGui.Core;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Lean <c>[Tool]</c> <see cref="Control"/> host for the Duel HUD, powered 100% by independent <c>C:\RiderProject\EgoGui</c>
/// + pure <c>_Draw()</c> GPU batching (live WYSIWYG preview directly inside the Godot Editor 2D viewport).
/// </summary>
[Tool]
[GlobalClass]
public partial class DuelHudEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void HudActionRequestedEventHandler(string action);
	[Signal] public delegate void PromptActionSubmittedEventHandler(int promptId, int actionIndex);
	[Signal] public delegate void PromptMultiSubmittedEventHandler(int promptId, Godot.Collections.Array indices);
	[Signal] public delegate void StartDuelRequestedEventHandler(string playerDeckId, string botDeckId, bool spectate);
	[Signal] public delegate void InspectCardRequestedEventHandler(Godot.Collections.Dictionary cardData);
	[Signal] public delegate void PromptHoverZoneChangedEventHandler(string zoneKey);
	[Signal] public delegate void AnnounceSearchChangedEventHandler(string query);

	private bool _editorPreviewInspector;
	private bool _editorPreviewCardList;
	private bool _editorPreviewDuelLog;

	[Export]
	public bool EditorPreviewInspector
	{
		get => _editorPreviewInspector;
		set { _editorPreviewInspector = value; ApplyEditorPreviewState(); }
	}

	[Export]
	public bool EditorPreviewCardList
	{
		get => _editorPreviewCardList;
		set { _editorPreviewCardList = value; ApplyEditorPreviewState(); }
	}

	[Export]
	public bool EditorPreviewDuelLog
	{
		get => _editorPreviewDuelLog;
		set { _editorPreviewDuelLog = value; ApplyEditorPreviewState(); }
	}

	protected override bool NeedsContinuousRedraw => (!ReducedMotion && !LowEffectsMode) || _state.HasActiveTransitions(ReducedMotion);

	private readonly DuelHudState _state = new();
	private Node? _cardTexCache;
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _deckCoverArtLoader;

	public override void _Ready()
	{
		if (!Engine.IsEditorHint())
		{
			_cardTexCache = GetNodeOrNull("/root/CardTextureCache");
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			_state.ReducedMotion = EgoProThemes.GlobalReducedMotion;
			EgoProThemes.ReducedMotionChanged += OnGlobalReducedMotionChanged;
			if (_bridge is not null)
			{
				LowEffectsMode = _bridge.GetLowEffectsMode();
				set_ui_font_scale(_bridge.UserSettings.UiFontScale);
			}
		}

		var callbacks = new DuelHudViews.Callbacks(
			EmitHudAction: act => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.HudActionRequested, act); },
			SubmitSingle: (pid, idx) => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.PromptActionSubmitted, pid, idx); },
			SubmitMulti: (pid, indices) =>
			{
				if (Engine.IsEditorHint()) return;
				var arr = new Godot.Collections.Array();
				foreach (int i in indices) arr.Add(i);
				EmitSignal(SignalName.PromptMultiSubmitted, pid, arr);
			},
			StartDuel: (p, b, spec) => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.StartDuelRequested, p, b, spec); },
			InspectCard: data => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.InspectCardRequested, data); },
			HoverPromptZone: zk => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.PromptHoverZoneChanged, zk); },
			ResolveDeckCoverArt: ResolveDeckCoverArt,
			GetDeckCosmetics: () => _bridge?.Service?.Cosmetics,
			LookupCard: code => _bridge?.Service?.NamedCards.TryGetCard(code, out YGOProSharp.Core.Cards.NamedCard? nc) == true ? nc : null,
			ResolveSetcodes: sc => _bridge?.Service?.Setcodes.ResolveSetcodeNames(sc) ?? Array.Empty<string>(),
			ResolveGenesysPoints: (code, alias) => _bridge?.Service?.Banlists.TryGetGenesysPoints(code, alias, out int pts) == true ? pts : 0,
			SaveCardImage: (spec, exportComposite) =>
			{
				CyberProceduralCardRenderer.RequestSaveCardImage(
					this,
					_bridge?.Service?.Mount,
					_bridge?.Workspace?.SavesRoot ?? "",
					in spec,
					exportComposite,
					(ok, msg) =>
					{
						EgoProThemes.NotifyToast(
							ok ? ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.callbacks") : ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.callbacks.2"),
							msg,
							ok ? EgoStatusIntent.Success : EgoStatusIntent.Danger,
							3.2f);
					});
			},
			ResolveCardRarity: code => _bridge?.Service?.Rarities.GetRarity(code) ?? EgoPro.Backend.CardFoilRarity.Normal,
			ToggleCardRarity: (code, targetRarity) =>
			{
				if (_bridge?.Service is null) return;
				EgoPro.Backend.CardFoilRarity next = _bridge.Service.Rarities.ToggleRarity(code, targetRarity);
				string label = next switch
				{
					EgoPro.Backend.CardFoilRarity.Shine => ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.label"),
					EgoPro.Backend.CardFoilRarity.Royal => ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.label.2"),
					EgoPro.Backend.CardFoilRarity.Gold => ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.label.3"),
					EgoPro.Backend.CardFoilRarity.Millennium => ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.label.4"),
					_ => ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.label.5"),
				};
				EgoProThemes.NotifyToast(ViewText.Get("ui.hosts.duel_hud_ego_ui.ready.callbacks.3"), label, EgoStatusIntent.Info, 2.0f);
			});

		RenderCallback = ui => DuelHudViews.RenderAll(ui, this, _state, in callbacks);

		RefreshAllAvatarTextures();

		if (Engine.IsEditorHint())
			ApplyEditorPreviewState();

		base._Ready();
	}

	public override void _ExitTree()
	{
		EgoProThemes.ReducedMotionChanged -= OnGlobalReducedMotionChanged;
		_deckCoverArtLoader?.Dispose();
		_deckCoverArtLoader = null;
		base._ExitTree();
	}

	private void OnGlobalReducedMotionChanged(bool enabled)
	{
		_state.ReducedMotion = enabled;
		MarkDirty(2);
	}

	private CyberDeckBoxCard.CardVisual ResolveDeckCoverArt(int code)
	{
		if (code <= 0 || Engine.IsEditorHint())
			return default;

		int cardType = 0;
		int attr = 0;
		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out YGOProSharp.Core.Cards.NamedCard? nc) && nc is not null)
		{
			cardType = nc.Type;
			attr = nc.Attribute;
			alias = nc.Alias;
		}

		if (_deckCoverArtLoader is null && _bridge?.Service is { } svc)
			_deckCoverArtLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);

		ulong texId = _deckCoverArtLoader is not null
			? _deckCoverArtLoader.RequestOrGetTextureId(this, code, alias, cardType, attr, highRes: false)
			: 0UL;
		return new CyberDeckBoxCard.CardVisual(texId, cardType);
	}

	private void ApplyEditorPreviewState()
	{
		if (!Engine.IsEditorHint()) return;
		_state.SelfName = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state");
		_state.PlayerGender = "male";
		_state.PlayerGenderLabel = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.2");
		_state.OppName = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.3");
		_state.SelfLpTarget = 8000;
		_state.SelfLpDisplay = 8000f;
		_state.OppLpTarget = 8000;
		_state.OppLpDisplay = 8000f;
		_state.TurnCount = 2;
		_state.Phase = "Main1";
		_state.IsSelfTurn = true;
		_state.ActionHintText = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.4");
		_state.SelfDeckCount = 35;
		_state.SelfExtraCount = 15;
		_state.SelfGraveCount = 2;
		_state.SelfBanishedCount = 1;
		_state.InspectorOpen = _editorPreviewInspector;
		_state.InspectorSlide01 = _editorPreviewInspector ? 1f : 0f;
		_state.PileModalOpen = _editorPreviewCardList;
		_state.PileSlide01 = _editorPreviewCardList ? 1f : 0f;
		_state.LogOpen = _editorPreviewDuelLog && !_editorPreviewCardList;
		_state.LogSlide01 = _state.LogOpen ? 1f : 0f;
		if (_editorPreviewInspector)
		{
			_state.CardCode = 90000001;
			_state.CardTitle = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.5");
			_state.CardArtType = 0x21; // Effect Monster
			_state.CardAttribute = 0x10; // Light
			_state.CardRace = 0x2; // Spellcaster
			_state.CardLevel = 7;
			_state.CardBaseLevel = 7;
			_state.CardAtkText = "2600";
			_state.CardDefText = "2100";
			_state.CardGenderLabel = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.6");
			_state.CardLocationBadge = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.7");
			_state.CardIsFaceDownOnField = false;
			_state.CardMeta = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.8");
			_state.CardStatBadge = "ATK 2600 / DEF 2100";
			_state.CardDesc = ViewText.Get("ui.hosts.duel_hud_ego_ui.apply_editor_preview_state.9");
		}
		RequestEditorPreviewRefresh();
	}

	public override void _Input(InputEvent @event)
	{
		// 无输入框焦点时，舞台已在 _unhandled_input 分发 Escape。不能再排队到下一帧，
		// 否则仅按一次返回会先撤回选择再取消整个询问。手柄 B 仍由宿主处理。
		if (@event is InputEventKey { Keycode: Key.Escape } && !HasAnyNativeLineEditFocus())
			return;
		base._Input(@event);
	}

	public override void _Process(double delta)
	{
		_state.TickTimers((float)delta);

		if (!Engine.IsEditorHint() && _state.SettingsOpen && DuelSettingsModal.IsDeckPickerKey(_state.SettingsActivePicker))
		{
			if (_deckCoverArtLoader?.PumpGpuUploads(this, IsMobilePlatform ? 2 : 4) == true)
				MarkDirty(2);
		}

		if (_state.HasActiveTransitions(ReducedMotion))
			MarkDirty(1);

		base._Process(delta);

		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint())
		{
			if (ConsumeCancelAction(allowWhenLineEditFocused: true) && !IsInputBlockedByHigherHost())
				handle_back_action();
			SyncAllNativeLineEdits();
		}
	}

	private void SyncAllNativeLineEdits()
	{
		BeginNativeLineEditSync();

		bool showAnnounce = _state.DecisionIsTopmost && _state.ModalSearchActive && _state.ModalSearchBoxRect.Width > 20f;
		if (showAnnounce)
		{
			SyncNativeLineEdit(
				"announce_card_search",
				_state.ModalSearchBoxRect,
				_state.ModalSearchQuery,
				ViewText.Get("ui.hosts.duel_hud_ego_ui.sync_all_native_line_edits.announce_card_search"),
				onChanged: txt =>
				{
					_state.ModalSearchQuery = txt ?? "";
					MarkDirty(2);
					EmitSignal(SignalName.AnnounceSearchChanged, _state.ModalSearchQuery);
				},
				onSubmitted: _ =>
				{
					if (_state.ModalSearchActive && _state.ModalSinglePickedIdx >= 0)
						trigger_modal_confirm();
				},
				visible: true,
				fontSize: 14.5f);
		}

		bool showSettingsDeck = _state.SettingsOpen
			&& DuelSettingsModal.IsDeckPickerKey(_state.SettingsActivePicker)
			&& _state.SettingsDeckSearchRect.Width > 20f;
		if (showSettingsDeck)
		{
			SyncNativeLineEdit(
				"settings_deck_search",
				_state.SettingsDeckSearchRect,
				_state.SettingsDeckSearch,
				ViewText.Get("ui.hosts.duel_hud_ego_ui.sync_all_native_line_edits.settings_deck_search"),
				onChanged: txt =>
				{
					_state.SettingsDeckSearch = txt;
					_state.SettingsDeckGridScroll.ResetScroll();
					MarkDirty(2);
				},
				visible: true,
				fontSize: 13.5f);
		}

		EndNativeLineEditSync();
	}

	// ==================== Typed & GDScript-Accessible Control API ====================

	public bool wants_capture_mouse() => WantCaptureMouse;
	public bool want_capture_keyboard() => WantCaptureKeyboard || HasAnyNativeLineEditFocus();
	public bool is_focus_ring_visible() => Ui.FocusRingVisible;

	public void clear_announce_search()
	{
		_state.ModalSearchQuery = "";
		MarkDirty(2);
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.AnnounceSearchChanged, "");
	}

	public void request_surrender_confirm()
	{
		_state.RequestConfirm("surrender", ViewText.Get("ui.hosts.duel_hud_ego_ui.request_surrender_confirm.surrender"), ViewText.Get("ui.hosts.duel_hud_ego_ui.request_surrender_confirm.surrender.2"), ViewText.Get("ui.hosts.duel_hud_ego_ui.request_surrender_confirm.surrender.3"), danger: true);
		MarkDirty(2);
	}

	/// <summary>
	/// Unified Escape / Android Back / Gamepad B priority stack for the entire Duel HUD.
	/// Returns true if an overlay, focus state, prompt, or drawer was cleanly handled.
	/// </summary>
	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			MarkDirty(2);
			return true;
		}
		if (_state.HasPendingConfirm)
		{
			_state.ClearConfirm();
			MarkDirty(2);
			return true;
		}
		if (_state.SettingsOpen)
		{
			set_settings_open(false);
			return true;
		}
		if (_state.CardDetailLightboxOpen)
		{
			_state.CardDetailLightboxOpen = false;
			MarkDirty(2);
			return true;
		}
		if (_state.AndroidPermissionModalOpen)
		{
			_state.AndroidPermissionModalOpen = false;
			MarkDirty(2);
			return true;
		}
		if (_state.DuelResultOpen)
		{
			if (_state.LogOpen)
				_state.LogOpen = false;
			else
				_state.DuelResultOpen = false;
			MarkDirty(2);
			return true;
		}
		if (is_reveal_hold_active())
		{
			dismiss_reveal_toast();
			EmitSignal(SignalName.HudActionRequested, "dismiss_reveal_hold");
			return true;
		}
		if (_state.ContextVisible)
		{
			_state.ContextVisible = false;
			MarkDirty(2);
			return true;
		}
		if (_state.PhaseModalOpen)
		{
			_state.PhaseModalOpen = false;
			MarkDirty(2);
			return true;
		}
		if (_state.ModalOpen && _state.ModalPeeking)
		{
			_state.ModalPeeking = false;
			MarkDirty(2);
			return true;
		}
		if (_state.DecisionIsTopmost && DuelModalSelection.Undo(_state))
		{
			MarkDirty(2);
			return true;
		}
		if (_state.DecisionIsTopmost && _state.ModalCancelIdx != -999)
		{
			int pid = _state.ModalPromptId;
			int cidx = _state.ModalCancelIdx;
			close_decision_modal();
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.PromptActionSubmitted, pid, cidx);
			return true;
		}
		if (_state.ModalOpen)
			return true;
		if (_state.PileModalOpen)
		{
			_state.PileModalOpen = false;
			MarkDirty(2);
			return true;
		}
		if (_state.LogOpen)
		{
			_state.LogOpen = false;
			MarkDirty(2);
			return true;
		}
		if (_state.BoardPromptVisible && _state.BoardUndoAvailable)
		{
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.HudActionRequested, "board_undo");
			return true;
		}
		if (_state.BoardPromptVisible && _state.BoardPromptCancelIdx != -999)
		{
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.PromptActionSubmitted, _state.BoardPromptId, _state.BoardPromptCancelIdx);
			MarkDirty(2);
			return true;
		}
		if (FlatDocked && _state.InspectorOverviewMode)
		{
			_state.InspectorOverviewMode = false;
			MarkDirty(2);
			return true;
		}
		if (_state.InspectorOpen && !FlatDocked)
		{
			_state.InspectorOpen = false;
			MarkDirty(2);
			return true;
		}
		return false;
	}
	public bool is_point_over_hud(Vector2 canvasPos) => IsPointOverHud(canvasPos);
	private bool FlatDocked => _state.Is2DView && DuelFlatLayout.Calculate(Size, SafeAreaInsets).Docked;
	public bool is_inspector_visible() => FlatDocked || _state.InspectorOpen;
	public Rect2 get_flat_play_rect() => DuelFlatLayout.Calculate(Size, SafeAreaInsets).Table;
	public Rect2 get_flat_action_rect() => _state.Is2DView && _state.ContextVisible ? _state.FlatActionRect : default;
	public bool is_context_open() => _state.ContextVisible;
	public bool is_card_detail_open() => _state.CardDetailLightboxOpen;
	public bool is_pile_modal_open() => _state.PileModalOpen;
	public bool is_settings_open() => _state.SettingsOpen;
	public void set_fps_cap_ui(int maxFps) => _state.TargetMaxFps = Math.Max(0, maxFps);
	public void set_p1_ux_settings(string summonCutinMode, bool smartAutoSelect, bool autoPlaceZone)
	{
		_state.SummonCutinMode = string.IsNullOrWhiteSpace(summonCutinMode) ? "ace" : summonCutinMode;
		_state.SmartAutoSelect = smartAutoSelect;
		_state.AutoPlaceZone = autoPlaceZone;
	}

	public void set_p2_ux_settings(float uiFontScale, bool confirmHoldPause)
	{
		_state.ConfirmHoldPause = confirmHoldPause;
		set_ui_font_scale(uiFontScale);
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		_state.UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, MaxAccessibleFontScale);
		UiFontScale = _state.UiFontScale;
		MarkDirty(2);
	}

	public bool is_reveal_hold_active() => _state.RevealToastHold && _state.RevealCards.Count > 0;

	public void dismiss_reveal_toast()
	{
		_state.RevealToastHold = false;
		_state.RevealToastTimer = 0f;
	}

	public void toggle_inspector_overview()
	{
		if (!_state.InspectorOpen)
		{
			_state.InspectorOpen = true;
			_state.InspectorOverviewMode = true;
		}
		else
		{
			_state.InspectorOverviewMode = !_state.InspectorOverviewMode;
		}
	}

	public void set_inspector_overview(bool enabled)
	{
		_state.InspectorOverviewMode = enabled;
		if (enabled) _state.InspectorOpen = true;
	}

	public void clear_inspect_history()
	{
		_state.InspectHistory.Clear();
		update_inspected_card("", "", "");
		_state.InspectHistoryIndex = -1;
		_state.RevealToastHold = false;
		_state.RevealToastTimer = 0f;
		_state.OverviewOppExposed.Clear();
	}

	public void push_inspect_history(Godot.Collections.Dictionary cardData)
	{
		int code = ReadInt(cardData, "code", 0);
		if (code <= 0) return;
		if (_state.InspectHistoryIndex >= 0 && _state.InspectHistoryIndex < _state.InspectHistory.Count)
		{
			int curCode = ReadInt(_state.InspectHistory[_state.InspectHistoryIndex], "code", 0);
			if (curCode == code)
			{
				// Refresh runtime tactical stats in-place without adding duplicate history step
				_state.InspectHistory[_state.InspectHistoryIndex] = cardData.Duplicate();
				return;
			}
		}

		// Truncate forward branch when user inspects a brand-new card after stepping back
		if (_state.InspectHistoryIndex >= 0 && _state.InspectHistoryIndex + 1 < _state.InspectHistory.Count)
			_state.InspectHistory.RemoveRange(_state.InspectHistoryIndex + 1, _state.InspectHistory.Count - (_state.InspectHistoryIndex + 1));

		_state.InspectHistory.Add(cardData.Duplicate());
		if (_state.InspectHistory.Count > 300)
			_state.InspectHistory.RemoveAt(0);
		_state.InspectHistoryIndex = _state.InspectHistory.Count - 1;
	}

	public Godot.Collections.Dictionary navigate_inspect_history(int delta)
	{
		if (_state.InspectHistory.Count == 0)
			return new Godot.Collections.Dictionary();
		int nextIdx = Math.Clamp(_state.InspectHistoryIndex + delta, 0, _state.InspectHistory.Count - 1);
		_state.InspectHistoryIndex = nextIdx;
		_state.InspectorOverviewMode = false;
		_state.InspectorOpen = true;
		return _state.InspectHistory[nextIdx];
	}

	public void sync_p2_tactical_overview(
		int selfHand, int selfMon, int selfSpell,
		int oppHand, int oppMon, int oppSpell,
		Godot.Collections.Array selfGy, Godot.Collections.Array selfBan, Godot.Collections.Array selfEx,
		Godot.Collections.Array oppGy, Godot.Collections.Array oppBan, Godot.Collections.Array oppEx,
		Godot.Collections.Array oppExposed)
	{
		_state.SelfHandCount = Math.Max(0, selfHand);
		_state.SelfMonsterCount = Math.Max(0, selfMon);
		_state.SelfSpellCount = Math.Max(0, selfSpell);
		_state.OppHandCount = Math.Max(0, oppHand);
		_state.OppMonsterCount = Math.Max(0, oppMon);
		_state.OppSpellCount = Math.Max(0, oppSpell);

		PopulateOverviewList(_state.OverviewSelfGy, selfGy, isExposed: false);
		PopulateOverviewList(_state.OverviewSelfBan, selfBan, isExposed: false);
		PopulateOverviewList(_state.OverviewSelfEx, selfEx, isExposed: false);
		PopulateOverviewList(_state.OverviewOppGy, oppGy, isExposed: false);
		PopulateOverviewList(_state.OverviewOppBan, oppBan, isExposed: false);
		PopulateOverviewList(_state.OverviewOppEx, oppEx, isExposed: false);
		PopulateOverviewList(_state.OverviewOppExposed, oppExposed, isExposed: true);
	}

	private void PopulateOverviewList(List<DuelHudState.PileItem> dst, Godot.Collections.Array cards, bool isExposed)
	{
		dst.Clear();
		foreach (Variant v in cards)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "code", 0);
			bool hidden = (d.ContainsKey("is_hidden") && d["is_hidden"].AsBool()) || code <= 0;
			int ctype = ReadInt(d, "type", 0);
			string name = hidden ? ViewText.Get("ui.hosts.duel_hud_ego_ui.populate_overview_list.name") : ReadStr(d, "name", $"#{code}");
			string meta = isExposed ? ReadStr(d, "source_note", ViewText.Get("ui.hosts.duel_hud_ego_ui.populate_overview_list.source_note")) : "";
			ulong tid = hidden
				? ResolveSleeveTextureId()
				: ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));
			dst.Add(new DuelHudState.PileItem(name, meta, tid, GetTextureAspect(tid), hidden, d, ctype));
		}
	}

	public bool can_confirm_current_modal()
	{
		// 右键只提交有明确结果的多选、选项标签或“完成”，不得默认发动单卡连锁。
		if (!CanUseDecision() || HasAnyNativeLineEditFocus()) return false;
		if (_state.ModalMulti) return DuelModalSelection.CanConfirmMulti(_state);
		return _state.IsTabbedOption || _state.ModalFinishIdx != -999;
	}

	private bool CanUseDecision() => _state.DecisionIsTopmost && !IsInputBlockedByHigherHost();
	public bool is_android_permission_modal_open() => _state.AndroidPermissionModalOpen;
	public void set_android_storage_status(bool isAndroid, bool hasPermission)
	{
		_state.IsAndroidPlatform = isAndroid;
		_state.AndroidHasStoragePermission = hasPermission;
		if (hasPermission)
		{
			_state.AndroidPermissionModalOpen = false;
			_state.AndroidPermissionStatusNote = "";
		}
	}
	public void open_android_permission_modal(string statusNote = "")
	{
		_state.AndroidPermissionModalOpen = true;
		_state.AndroidPermissionStatusNote = statusNote ?? "";
	}
	public void close_android_permission_modal()
	{
		_state.AndroidPermissionModalOpen = false;
	}
	public bool is_context_or_phase_open() => _state.ContextVisible || _state.PhaseModalOpen;
	public string get_active_pile_key() => _state.ActivePileKey;
	public bool is_any_modal_open() => _state.IsAnyModalOpen;
	public void set_view_mode_2d(bool is2d)
	{
		_state.Is2DView = is2d;
		_state.ContextVisible = false;
		_state.FlatActionRect = default;
		_state.InspectorOverviewMode = false;
		MarkDirty(2);
	}
	public void set_inspector_visible(bool visible) { _state.InspectorOpen = visible; MarkDirty(2); }
	public void open_card_detail_lightbox() { _state.CardDetailLightboxOpen = true; MarkDirty(2); }
	public void close_card_detail_lightbox() { _state.CardDetailLightboxOpen = false; MarkDirty(2); }
	public void close_pile_viewer() { _state.PileModalOpen = false; MarkDirty(2); }
	public void set_action_hint(string text) { _state.ActionHintText = text ?? ""; MarkDirty(1); }
	public void set_chain_hold_override(string label) { _state.ChainHoldOverride = label ?? ""; MarkDirty(2); }
	public void set_player_gender_ui(string genderKey, string genderLabel)
	{
		_state.PlayerGender = string.IsNullOrWhiteSpace(genderKey) ? "male" : genderKey;
		_state.PlayerGenderLabel = string.IsNullOrWhiteSpace(genderLabel) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.set_player_gender_ui") : genderLabel;
		RefreshAvatarTexture("player");
	}
	public void set_duel_mode_setting(bool isTag)
	{
		_state.SettingsTagMode = isTag;
		if (isTag) _state.SettingsMatchMode = false;
	}
	public bool get_duel_mode_is_tag() => _state.SettingsTagMode;
	public void set_match_mode_setting(bool isMatch)
	{
		_state.SettingsMatchMode = isMatch;
		if (isMatch) _state.SettingsTagMode = false;
	}
	public bool get_duel_mode_is_match() => _state.SettingsMatchMode;
	public void set_active_match_duel(bool isMatch) => _state.IsMatchDuel = isMatch;
	public void set_developer_mode_ui(bool enabled)
	{
		_state.DeveloperMode = enabled;
		_state.SettingsOcgEngine = DuelBackendService.ResolveOcgEngine(_state.SettingsOcgEngine, enabled);
	}
	public void set_external_sources_ui(Godot.Collections.Array sources, string byodGuidePath = "")
	{
		_state.ByodGuidePath = byodGuidePath ?? "";
		_state.ExternalSources.Clear();
		foreach (Variant v in sources)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var sd = v.AsGodotDictionary();
			_state.ExternalSources.Add(new DuelHudState.ExternalSourceUiItem(
				ReadStr(sd, "id", ""),
				ReadStr(sd, "path", ""),
				ReadStr(sd, "kind", "folder"),
				ReadStr(sd, "label", ""),
				ReadStr(sd, "detected_kind", ""),
				ReadBool(sd, "enabled", true),
				ReadBool(sd, "available", true),
				ReadStr(sd, "status_note", "")));
		}
	}
	public void set_ocg_engine_setting(string engine)
	{
		_state.SettingsOcgEngine = DuelBackendService.ResolveOcgEngine(engine, _state.DeveloperMode);
	}
	public void set_spectator_view(bool spectator)
	{
		_state.IsSpectator = spectator;
		MarkDirty(2);
	}

	public void set_active_ocg_engine(string engine)
	{
		// 只记录已创建的会话。切换开发者模式也不能改写当前对局的核心。
		_state.ActiveOcgEngine = string.IsNullOrWhiteSpace(engine) ? "" : DuelBackendService.NormalizeOcgEngine(engine);
	}
	public string get_ocg_engine_setting() => _state.SettingsOcgEngine;
	public void set_avatar_paths(Godot.Collections.Dictionary avatarMap)
	{
		if (avatarMap.ContainsKey("player")) _state.PlayerAvatarPath = ReadStr(avatarMap, "player", "");
		if (avatarMap.ContainsKey("partner")) _state.PartnerAvatarPath = ReadStr(avatarMap, "partner", "");
		if (avatarMap.ContainsKey("opp1")) _state.Opp1AvatarPath = ReadStr(avatarMap, "opp1", "");
		if (avatarMap.ContainsKey("opp2")) _state.Opp2AvatarPath = ReadStr(avatarMap, "opp2", "");
		RefreshAllAvatarTextures();
	}
	public void set_avatar_path(string slot, string filePath)
	{
		string norm = (slot ?? "player").Trim().ToLowerInvariant();
		string clean = filePath ?? "";
		switch (norm)
		{
			case "partner": _state.PartnerAvatarPath = clean; break;
			case "opp1": _state.Opp1AvatarPath = clean; break;
			case "opp2": _state.Opp2AvatarPath = clean; break;
			default: _state.PlayerAvatarPath = clean; norm = "player"; break;
		}
		RefreshAvatarTexture(norm);
	}
	public void show_spirit_callout(Godot.Collections.Dictionary payload)
	{
		string text = ReadStr(payload, "text", "");
		if (string.IsNullOrWhiteSpace(text))
			return;
		_state.SpiritCalloutSpeaker = ReadStr(payload, "speaker_name", ViewText.Get("ui.hosts.duel_hud_ego_ui.show_spirit_callout.speaker_name"));
		_state.SpiritCalloutBadge = ReadStr(payload, "badge_text", ViewText.Get("ui.hosts.duel_hud_ego_ui.show_spirit_callout.badge_text"));
		_state.SpiritCalloutText = text;
		_state.SpiritCalloutAccentHex = ReadStr(payload, "accent_hex", "#38E1FF");
		_state.SpiritCalloutCardCode = ReadInt(payload, "card_code", 0);
		_state.SpiritCalloutIsCombo = ReadBool(payload, "is_material_combo", false);
		float dur = payload.ContainsKey("duration") ? (float)payload["duration"].AsDouble() : 3.2f;
		_state.SpiritCalloutDuration = Math.Clamp(dur, 1.8f, 6.0f);
		_state.SpiritCalloutTimer = _state.SpiritCalloutDuration;
		QueueRedraw();
	}

	public void sync_tag_state(
		bool isTag, int startLp, string partnerName, string opp1Name, string opp2Name,
		bool activeDeckIsMine, string turnRelation, int activeSeat, string activeActorName, string nextTurnHint)
	{
		bool switchedMode = _state.IsTagDuel != isTag;
		bool prevSelfMine = _state.ActiveTagDeckIsMine;
		int prevEnemySlot = _state.LastActiveEnemySlot;

		_state.IsTagDuel = isTag;
		_state.StartLp = startLp > 0 ? startLp : (isTag ? 16000 : 8000);
		if (isTag && !string.IsNullOrWhiteSpace(partnerName)) _state.PartnerName = partnerName;
		if (!string.IsNullOrWhiteSpace(opp1Name)) _state.OppName = opp1Name;
		if (isTag && !string.IsNullOrWhiteSpace(opp2Name)) _state.Opp2Name = opp2Name;
		_state.ActiveTagDeckIsMine = activeDeckIsMine;
		_state.CurrentTurnRelation = string.IsNullOrWhiteSpace(turnRelation) ? "self" : turnRelation;
		_state.CurrentActiveSeat = activeSeat;
		_state.ActiveActorName = activeActorName ?? "";
		_state.NextTurnHint = nextTurnHint ?? "";

		if (isTag)
		{
			if (activeSeat == 2) _state.LastActiveEnemySlot = 0;
			else if (activeSeat == 3) _state.LastActiveEnemySlot = 1;
		}

		if (switchedMode)
		{
			_state.SelfLpDisplay = _state.StartLp;
			_state.OppLpDisplay = _state.StartLp;
			_state.LastActiveEnemySlot = 0;
			_state.SelfTagActiveAnim01 = (isTag && !activeDeckIsMine) ? 1f : 0f;
			_state.OppTagActiveAnim01 = 0f;
			_state.SelfTagSwapFlashTimer = 0f;
			_state.OppTagSwapFlashTimer = 0f;
		}
		else if (isTag)
		{
			if (prevSelfMine != activeDeckIsMine)
				_state.SelfTagSwapFlashTimer = 0.65f;
			if (prevEnemySlot != _state.LastActiveEnemySlot)
				_state.OppTagSwapFlashTimer = 0.65f;
		}
	}

	public void set_tag_front_actor(bool partnerInFront, bool opp2InFront, bool snapImmediate = false)
	{
		bool prevMine = _state.ActiveTagDeckIsMine;
		int prevEnemy = _state.LastActiveEnemySlot;
		_state.ActiveTagDeckIsMine = !partnerInFront;
		_state.LastActiveEnemySlot = opp2InFront ? 1 : 0;
		_state.CurrentTurnRelation = partnerInFront ? "teammate" : "self";
		if (snapImmediate)
		{
			_state.SelfTagActiveAnim01 = partnerInFront ? 1f : 0f;
			_state.OppTagActiveAnim01 = opp2InFront ? 1f : 0f;
		}
		else
		{
			if (prevMine != _state.ActiveTagDeckIsMine) _state.SelfTagSwapFlashTimer = 0.65f;
			if (prevEnemy != _state.LastActiveEnemySlot) _state.OppTagSwapFlashTimer = 0.65f;
		}
	}
	private void RefreshAllAvatarTextures()
	{
		RefreshAvatarTexture("player");
		RefreshAvatarTexture("partner");
		RefreshAvatarTexture("opp1");
		RefreshAvatarTexture("opp2");
	}
	private void RefreshAvatarTexture(string slot)
	{
		switch (slot)
		{
			case "partner":
				_state.PartnerAvatarTexId = RegisterTexture("avatar:partner",
					DuelAvatarRegistry.ResolveAvatarTexture("partner", _state.PartnerAvatarPath));
				break;
			case "opp1":
				_state.Opp1AvatarTexId = RegisterTexture("avatar:opp1",
					DuelAvatarRegistry.ResolveAvatarTexture("opp1", _state.Opp1AvatarPath));
				break;
			case "opp2":
				_state.Opp2AvatarTexId = RegisterTexture("avatar:opp2",
					DuelAvatarRegistry.ResolveAvatarTexture("opp2", _state.Opp2AvatarPath));
				break;
			default:
				_state.PlayerAvatarTexId = RegisterTexture("avatar:player",
					DuelAvatarRegistry.ResolveAvatarTexture("player", _state.PlayerAvatarPath, _state.PlayerGender));
				break;
		}
	}
	public void set_solitaire_hand_test(bool enabled)
	{
		_state.IsSolitaireHandTest = enabled;
	}

	public void set_launcher_meta(bool hasExternalEraScript, string notice)
	{
		_state.HasExternalEraScript = hasExternalEraScript;
		if (!string.IsNullOrWhiteSpace(notice))
			_state.LauncherNotice = notice;
	}
	public void set_external_mount_meta(bool hasExternal, string clientKind, string statsLine, string feedback = "")
	{
		_state.HasExternalData = hasExternal;
		_state.ExternalClientKind = string.IsNullOrWhiteSpace(clientKind) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.set_external_mount_meta") : clientKind;
		_state.ExternalMountStats = statsLine ?? "";
		if (!string.IsNullOrWhiteSpace(feedback))
			_state.ExternalMountFeedback = feedback;
	}
	public void set_external_mount_feedback(string feedback)
	{
		_state.ExternalMountFeedback = feedback ?? "";
	}
	public void set_locale_ui(string activeLocale, Godot.Collections.Array availableLocales)
	{
		if (!string.IsNullOrWhiteSpace(activeLocale))
			_state.ActiveLocale = activeLocale;
		if (availableLocales.Count > 0)
		{
			_state.AvailableLocales.Clear();
			foreach (Variant v in availableLocales)
			{
				string s = v.AsString();
				if (!string.IsNullOrWhiteSpace(s))
					_state.AvailableLocales.Add(s);
			}
		}
	}
	public void clear_card_texture_bindings()
	{
		ClearRegisteredTextures();
		_state.CardArtTextureId = 0UL;
		_deckCoverArtLoader?.ClearPendingQueue();
		if (_bridge?.Service is { } svc)
			_deckCoverArtLoader?.UpdateMount(svc.Mount);
		RefreshAllAvatarTextures();
	}
	public void set_pile_card_actions(int promptId, Godot.Collections.Array actions)
	{
		_state.PileActionPromptId = promptId;
		_state.PileActionsByZoneSeq.Clear();
		_state.PileActionsByZoneCode.Clear();

		var seenZoneSeq = new HashSet<string>(StringComparer.Ordinal);
		var seenZoneCode = new HashSet<string>(StringComparer.Ordinal);

		foreach (Variant item in actions)
		{
			if (item.VariantType != Variant.Type.Dictionary) continue;
			var d = item.AsGodotDictionary();
			int code = ReadInt(d, "card_code", 0);
			if (code <= 0) continue;

			string zoneKey = ReadStr(d, "zone_key", "");
			if (string.IsNullOrEmpty(zoneKey)) continue;
			int seq = ReadInt(d, "sequence", -1);
			int actionIdx = ReadInt(d, "action_index", 0);
			string kind = ReadStr(d, "kind", "");
			string rawVerb = ReadStr(d, "verb", ReadStr(d, "label", ""));
			string verb = SanitizeCompactOrbVerb(kind, rawVerb, 0, 1);
			long effDesc = d.ContainsKey("effect_description") && d["effect_description"].VariantType != Variant.Type.Nil
				? d["effect_description"].AsInt64()
				: 0L;

			var act = new DuelHudState.ContextAction(actionIdx, kind, verb);

			// 1. Exact per-card slot binding (zone + code + sequence) — deduplicated by (kind, verb, effect_description)
			if (seq >= 0)
			{
				string seqKey = $"{zoneKey}|{code}|{seq}";
				string seqDedup = $"{seqKey}|{kind}|{verb}|{effDesc}";
				if (seenZoneSeq.Add(seqDedup))
				{
					if (!_state.PileActionsByZoneSeq.TryGetValue(seqKey, out var seqList))
					{
						seqList = [];
						_state.PileActionsByZoneSeq[seqKey] = seqList;
					}
					seqList.Add(act);
				}
			}

			// 2. Per-zone + card-code fallback (e.g. face-down Extra Deck copies) — strictly deduplicated by (kind, verb, effect_description)
			string codeKey = $"{zoneKey}|{code}";
			string codeDedup = $"{codeKey}|{kind}|{verb}|{effDesc}";
			if (seenZoneCode.Add(codeDedup))
			{
				if (!_state.PileActionsByZoneCode.TryGetValue(codeKey, out var codeList))
				{
					codeList = [];
					_state.PileActionsByZoneCode[codeKey] = codeList;
				}
				codeList.Add(act);
			}
		}
	}

	public bool trigger_modal_quick_pick(int zeroBasedIndex)
	{
		if (!CanUseDecision() || HasAnyNativeLineEditFocus() || _state.ModalSearchActive) return false;
		if (_state.ModalMode is "effect_yn" or "yes_no")
			return zeroBasedIndex switch
			{
				0 => trigger_modal_confirm(),
				1 => trigger_modal_cancel(),
				_ => false,
			};
		if ((uint)zeroBasedIndex >= (uint)_state.ModalChoices.Count) return false;
		var item = _state.ModalChoices[zeroBasedIndex];
		if (_state.ModalMulti)
		{
			if (!DuelModalSelection.Toggle(_state, item.ActionIndex)) return false;
			MarkDirty(2);
			return true;
		}
		if (_state.IsTabbedOption && _state.ModalOptionTabIdx != zeroBasedIndex)
		{
			_state.ModalOptionTabIdx = zeroBasedIndex;
			MarkDirty(2);
			return true;
		}
		if (_state.ModalCounterActive && _state.ModalSinglePickedIdx != item.ActionIndex)
		{
			DuelModalSelection.PreviewSingle(_state, zeroBasedIndex);
			MarkDirty(2);
			return true;
		}
		return SubmitDecision(item.ActionIndex);
	}

	public void seed_modal_selection(Godot.Collections.Array actionIndices)
	{
		if (!_state.ModalOpen || !_state.ModalMulti) return;
		DuelModalSelection.Clear(_state);
		foreach (Variant entry in actionIndices)
		{
			if (entry.VariantType != Variant.Type.Int) continue;
			int index = entry.AsInt32();
			if (!_state.ModalSelected.Contains(index) && _state.ModalChoices.Exists(c => c.ActionIndex == index))
				DuelModalSelection.Toggle(_state, index);
		}
		MarkDirty(2);
	}

	public bool trigger_modal_confirm()
	{
		if (!CanUseDecision()) return false;
		if (_state.ModalMode is "effect_yn" or "yes_no")
			return _state.ModalChoices.Count > 0 && SubmitDecision(_state.ModalChoices[0].ActionIndex);
		if (_state.IsTabbedOption)
			return SubmitDecision(_state.ModalChoices[_state.ModalOptionTabIdx].ActionIndex);
		if (_state.ModalMulti)
		{
			if (!DuelModalSelection.CanConfirmMulti(_state)) return false;
			var arr = new Godot.Collections.Array();
			foreach (int i in DuelModalSelection.Response(_state)) arr.Add(i);
			close_decision_modal();
			EmitSignal(SignalName.PromptMultiSubmitted, _state.ModalPromptId, arr);
			return true;
		}
		if (_state.ModalSinglePickedIdx >= 0)
			return SubmitDecision(_state.ModalSinglePickedIdx);
		return _state.ModalFinishIdx != -999 && SubmitDecision(_state.ModalFinishIdx);
	}

	public bool trigger_modal_cancel() =>
		CanUseDecision() && _state.ModalCancelIdx != -999 && SubmitDecision(_state.ModalCancelIdx);

	private bool SubmitDecision(int actionIndex)
	{
		close_decision_modal();
		EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, actionIndex);
		return true;
	}

	public void show_summon_cutin(string category, string badgeTitle, string cardName, string statsText, Texture2D? tex = null, float duration = 0.95f)
	{
		_state.SummonCutInCategory = category ?? "special";
		_state.SummonCutInBadge = badgeTitle ?? ViewText.Get("ui.hosts.duel_hud_ego_ui.show_summon_cutin");
		_state.SummonCutInName = cardName ?? "";
		_state.SummonCutInStats = statsText ?? "";
		_state.SummonCutInTexId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.SummonCutInAspect = GetTextureAspect(_state.SummonCutInTexId);
		float dur = MathF.Max(0.45f, duration);
		_state.SummonCutInDuration = dur;
		_state.SummonCutInTimer = dur;
		MarkDirty(2);
	}

	public void show_turn_banner(int turnCount, bool isSelf, float duration = 0.95f, string subOverride = "", bool isTeammate = false, string actorName = "")
	{
		// 每次换回合都结束上一阶段的短提示，保留仍需确认的卡片检视。
		_state.BannerTimer = 0f;
		_state.BattleCalloutTimer = 0f;
		_state.ChainSolveTimer = 0f;
		_state.SummonCutInTimer = 0f;
		_state.TurnBannerNumber = Math.Max(1, turnCount);
		_state.TurnBannerIsSelf = isSelf;
		_state.TurnBannerIsTeammate = isSelf && isTeammate;
		_state.TurnBannerActorName = actorName ?? "";
		_state.TurnBannerSubOverride = subOverride ?? "";
		float dur = MathF.Max(0.45f, duration);
		_state.TurnBannerDuration = dur;
		_state.TurnBannerTimer = dur;
		MarkDirty(2);
	}

	public void show_rps_result(
		int round, int selfHand, int oppHand, string selfLabel, string oppLabel,
		string outcome, string verdict, string reason, string nextHint, float duration = 1.45f)
	{
		_state.RpsResultRound = Math.Max(1, round);
		_state.RpsSelfHand = selfHand;
		_state.RpsOppHand = oppHand;
		_state.RpsSelfLabel = selfLabel ?? "";
		_state.RpsOppLabel = oppLabel ?? "";
		_state.RpsOutcome = outcome ?? "";
		_state.RpsVerdict = verdict ?? "";
		_state.RpsReason = reason ?? "";
		_state.RpsNextHint = nextHint ?? "";
		float dur = MathF.Max(0.60f, duration);
		_state.RpsResultDuration = dur;
		_state.RpsResultTimer = dur;
		MarkDirty(2);
	}

	public void clear_rps_result() { _state.RpsResultTimer = 0f; MarkDirty(2); }

	public void show_chain_solve(int chainIndex, string cardName, bool negated = false, float duration = 0.65f)
	{
		_state.SolvingChainIndex = Math.Max(1, chainIndex);
		_state.ChainSolveCardName = cardName ?? "";
		_state.ChainSolveNegated = negated;
		_state.ChainSolveTimer = MathF.Max(0.35f, duration);
		MarkDirty(2);
	}

	public void clear_chain_solve()
	{
		_state.SolvingChainIndex = 0;
		_state.ChainSolveTimer = 0f;
		_state.ChainSolveNegated = false;
		MarkDirty(2);
	}

	public void show_battle_callout(string title, string sub, bool isFinalBlow, float duration = 0.85f)
	{
		_state.TurnBannerTimer = 0f;
		_state.BannerTimer = 0f;
		_state.BattleCalloutTitle = title ?? "";
		_state.BattleCalloutSub = sub ?? "";
		_state.BattleCalloutIsFinalBlow = isFinalBlow;
		float dur = MathF.Max(0.40f, duration);
		_state.BattleCalloutDuration = dur;
		_state.BattleCalloutTimer = dur;
		MarkDirty(2);
	}

	public void show_reveal_cards(string title, Godot.Collections.Array cards, float duration = 2.6f, bool holdUntilAck = false)
	{
		_state.RevealToastTitle = string.IsNullOrWhiteSpace(title) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.show_reveal_cards") : title;
		_state.RevealCards.Clear();
		foreach (Variant v in cards)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "code", 0);
			int ctype = ReadInt(d, "type", 0);
			string name = ReadStr(d, "name", code > 0 ? $"Card #{code}" : ViewText.Get("ui.hosts.duel_hud_ego_ui.show_reveal_cards.name"));
			ulong texId = ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));
			_state.RevealCards.Add(new DuelHudState.PileItem(name, "", texId, GetTextureAspect(texId), false, d, ctype));
		}
		if (_state.RevealCards.Count > 0)
		{
			_state.RevealToastHold = holdUntilAck;
			_state.RevealToastTimer = MathF.Max(1.2f, duration);
		}
		MarkDirty(2);
	}

	public void show_duel_result(
		bool won, bool isDraw, string reason, int turns,
		int selfLp, int oppLp, int summons, int chains, int attacks, int ariaFavor)
	{
		_state.TurnBannerTimer = 0f;
		_state.BattleCalloutTimer = 0f;
		_state.RevealToastHold = false;
		_state.RevealToastTimer = 0f;
		_state.BannerTimer = 0f;
		_state.SummonCutInTimer = 0f;
		_state.DuelResultWon = won;
		_state.DuelResultDraw = isDraw;
		_state.DuelResultReason = reason ?? "";
		_state.DuelResultTurns = turns;
		_state.DuelResultSelfLp = Math.Max(0, selfLp);
		_state.DuelResultOppLp = Math.Max(0, oppLp);
		_state.DuelResultSummons = summons;
		_state.DuelResultChains = chains;
		_state.DuelResultAttacks = attacks;
		_state.DuelResultAriaFavor = ariaFavor;
		_state.DuelResultOpen = true;
		_state.DuelResultRecorded = true;
		MarkDirty(2);
	}

	public void hide_duel_result()
	{
		_state.DuelResultOpen = false;
		_state.DuelResultRecorded = false;
		MarkDirty(2);
	}

	public void configure_world_duel_context(bool isWorldDuel, bool isDungeonDuel, string wagerKind, bool hasIncidentOrCustomer = false)
	{
		_state.IsWorldDuel = isWorldDuel;
		_state.IsDungeonTowerDuel = isDungeonDuel;
		if (!isWorldDuel)
		{
			_state.IsWorldStakesDuel = false;
			_state.WorldWagerLabel = "";
			_state.WorldForfeitRiskNote = "";
			MarkDirty(2);
			return;
		}

		if (isDungeonDuel)
		{
			_state.IsWorldStakesDuel = true;
			_state.WorldWagerLabel = ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_world_duel_context");
			_state.WorldForfeitRiskNote = ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_world_duel_context.2");
			MarkDirty(2);
			return;
		}

		EgoPro.Backend.DuelWagerDefinition wDef = EgoPro.Backend.EraDuelBridgeService.GetWagerDefinition(wagerKind);
		if (wDef.Kind != EgoPro.Backend.DuelWagerKind.Friendly)
		{
			_state.IsWorldStakesDuel = true;
			_state.WorldWagerLabel = wDef.Label;
			_state.WorldForfeitRiskNote = wDef.RiskSummary;
		}
		else if (hasIncidentOrCustomer)
		{
			_state.IsWorldStakesDuel = true;
			_state.WorldWagerLabel = ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_world_duel_context.3");
			_state.WorldForfeitRiskNote = ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_world_duel_context.4");
		}
		else
		{
			_state.IsWorldStakesDuel = false;
			_state.WorldWagerLabel = ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_world_duel_context.5");
			_state.WorldForfeitRiskNote = "";
		}
		MarkDirty(2);
	}

	public void show_world_duel_interruption(string message)
	{
		configure_world_duel_context(true, false, "friendly");
		var detail = ViewText.Format("duel.launch.world_interrupted", ("message", message));
		set_action_hint(detail);
		_state.RequestConfirm("open_main_lobby", ViewText.Get("duel.launch.world_interrupted_title"),
			detail, ViewText.Get("ui.duel.duel_settings_modal.render.return_label"), danger: false);
		MarkDirty(2);
	}

	public void set_turn_timer_ui(int seconds)
	{
		_state.TurnTimerSeconds = Math.Clamp(seconds, 0, 3600);
		if (_state.TurnTimerSeconds <= 0)
			_state.RemainingTimeSeconds = -1;
		MarkDirty(2);
	}

	public void hide_flank_orbs_for(float durationSeconds)
	{
		float d = MathF.Max(0f, durationSeconds);
		if (d > _state.CinematicHideOrbsTimer)
			_state.CinematicHideOrbsTimer = d;
		MarkDirty(2);
	}

	public void set_flank_orbs_hidden(bool hidden)
	{
		_state.CinematicHideOrbsManual = hidden;
		if (!hidden)
			_state.CinematicHideOrbsTimer = 0f;
		MarkDirty(2);
	}

	public void sync_turn_runtime(int remainingSeconds, bool hasPendingAction)
	{
		_state.RemainingTimeSeconds = _state.TurnTimerSeconds > 0 ? remainingSeconds : -1;
		_state.HasPendingAction = hasPendingAction;
		MarkDirty(2);
	}

	public void set_hover_tooltip(bool visible, string text, Vector2 screenPos)
	{
		_state.HoverTooltipVisible = visible && !string.IsNullOrWhiteSpace(text);
		_state.HoverTooltipText = text ?? "";
		_state.HoverTooltipPos = new EgoVec2(screenPos.X, screenPos.Y);
		MarkDirty(2);
	}
	public void sync_pile_actionable(bool selfExtra, bool selfGrave, bool selfBanished)
	{
		_state.SelfExtraActionable = selfExtra;
		_state.SelfGraveActionable = selfGrave;
		_state.SelfBanishedActionable = selfBanished;
		MarkDirty(2);
	}
	public void sync_chain_stack(Godot.Collections.Array chains)
	{
		_state.ActiveChains.Clear();
		foreach (Variant v in chains)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "card_code", 0);
			int ctype = ReadInt(d, "type", 0);
			ulong texId = code > 0 ? ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0)) : 0UL;
			_state.ActiveChains.Add(new DuelHudState.ChainLinkItem(
				ReadInt(d, "chain_index", 1),
				ReadStr(d, "side", "self"),
				ReadStr(d, "card_name", code > 0 ? $"Card #{code}" : ViewText.Get("ui.hosts.duel_hud_ego_ui.sync_chain_stack.card_name")),
				texId,
				GetTextureAspect(texId),
				ctype));
		}
		MarkDirty(2);
	}
	public void toggle_log_drawer() { _state.LogOpen = !_state.LogOpen; MarkDirty(2); }
	public void set_settings_open(bool open)
	{
		if (!open && _state.HasPendingConfirm)
		{
			_state.ClearConfirm();
			MarkDirty(2);
			return;
		}
		if (!open && _state.SettingsOpen && _state.CreditsPanel.CloseOverlayIfOpen())
		{
			MarkDirty(2);
			return;
		}
		if (!open && _state.SettingsOpen && !string.IsNullOrEmpty(_state.SettingsActivePicker))
		{
			_state.SettingsActivePicker = "";
			MarkDirty(2);
			return;
		}
		_state.SettingsOpen = open;
		if (!open)
		{
			_state.SettingsActivePicker = "";
			_state.CreditsPanel.CloseOverlayIfOpen();
		}
		MarkDirty(2);
	}
	public void close_context_menu() { _state.ContextVisible = false; MarkDirty(2); }
	public void toggle_phase_modal()
	{
		if (!_state.PhaseModalOpen && (!_state.IsSelfTurn || _state.PhasePromptId <= 0 ||
			_state.PhaseTransitions.Count == 0 || _state.IsAnyModalOpen || _state.ContextVisible)) return;
		_state.PhaseModalOpen = !_state.PhaseModalOpen;
		MarkDirty(2);
	}

	public void close_phase_modal() { _state.PhaseModalOpen = false; MarkDirty(2); }
	public void hide_board_prompt_bar()
	{
		_state.BoardPromptVisible = false;
		_state.BoardUndoAvailable = false;
		MarkDirty(2);
	}

	public void set_board_undo_available(bool available)
	{
		_state.BoardUndoAvailable = _state.BoardPromptVisible && available;
		MarkDirty(2);
	}

	public void close_decision_modal()
	{
		_state.ModalOpen = false;
		_state.ModalPeeking = false;
		_state.ModalLastHoveredZone = "";
		DuelModalSelection.Clear(_state);
		MarkDirty(2);
	}
	public void clear_all_prompts()
	{
		_state.ContextVisible = false;
		_state.ContextActions.Clear();
		_state.PhaseModalOpen = false;
		_state.PhaseTransitions.Clear();
		hide_board_prompt_bar();
		close_decision_modal();
		_state.PileActionsByZoneSeq.Clear();
		_state.PileActionsByZoneCode.Clear();
		_state.SelfExtraActionable = false;
		_state.SelfGraveActionable = false;
		_state.SelfBanishedActionable = false;
		_state.InvalidateSelectSumCache();
		MarkDirty(2);
	}
	public void clear_log_entries() { _state.LogItems.Clear(); MarkDirty(2); }

	public void sync_hud_state(
		string selfName, int selfLp, string oppName, int oppLp, int ariaFavor,
		int turnCount, string phase, bool isSelfTurn, string chainMode, bool isPaused, bool isFast)
	{
		_state.SelfName = string.IsNullOrWhiteSpace(selfName) ? EgoPro.Backend.EraGenderRules.DefaultPlayerName : selfName;
		_state.OppName = string.IsNullOrWhiteSpace(oppName) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.sync_hud_state") : oppName;
		_state.SelfLpTarget = Math.Max(0, selfLp);
		_state.OppLpTarget = Math.Max(0, oppLp);
		_state.AriaFavor = ariaFavor;
		_state.TurnCount = Math.Max(1, turnCount);
		_state.Phase = string.IsNullOrWhiteSpace(phase) ? "Main1" : phase;
		_state.IsSelfTurn = isSelfTurn;
		_state.ChainMode = string.IsNullOrWhiteSpace(chainMode) ? "auto" : chainMode;
		_state.IsPaused = isPaused;
		_state.IsFast = isFast;
		MarkDirty(2);
	}

	public void set_phase_transitions(int promptId, Godot.Collections.Dictionary transitions)
	{
		if (_state.PhasePromptId != promptId || transitions.Count == 0)
			_state.PhaseModalOpen = false;
		_state.PhasePromptId = promptId;
		_state.PhaseTransitions.Clear();
		foreach (Variant key in transitions.Keys)
			_state.PhaseTransitions[key.AsString()] = transitions[key].AsInt32();
		MarkDirty(2);
	}

	public void set_catalog_decks(string mountStatus, Godot.Collections.Array playerDecks, Godot.Collections.Array botDecks)
	{
		_state.MountStatus = mountStatus;
		_state.PlayerDecks.Clear();
		foreach (Variant v in playerDecks)
			if (v.VariantType == Variant.Type.Dictionary)
				_state.PlayerDecks.Add(ParseDeckItem(v.AsGodotDictionary()));

		_state.BotDecks.Clear();
		foreach (Variant v in botDecks)
			if (v.VariantType == Variant.Type.Dictionary)
				_state.BotDecks.Add(ParseDeckItem(v.AsGodotDictionary()));

		_state.SelectedPlayerDeckIdx = Math.Clamp(_state.SelectedPlayerDeckIdx, 0, Math.Max(0, _state.PlayerDecks.Count - 1));
		_state.SelectedBotDeckIdx = Math.Clamp(_state.SelectedBotDeckIdx, 0, Math.Max(0, _state.BotDecks.Count - 1));
		_state.SelectedPartnerDeckIdx = Math.Clamp(_state.SelectedPartnerDeckIdx, 0, Math.Max(0, _state.PlayerDecks.Count - 1));
		if (_state.SelectedOpp2DeckIdx == 0 && _state.BotDecks.Count > 1)
			_state.SelectedOpp2DeckIdx = 1;
		_state.SelectedOpp2DeckIdx = Math.Clamp(_state.SelectedOpp2DeckIdx, 0, Math.Max(0, _state.BotDecks.Count - 1));
	}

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
	}

	public void select_bot_deck_by_id(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId)) return;
		for (int i = 0; i < _state.BotDecks.Count; i++)
		{
			if (string.Equals(_state.BotDecks[i].Id, deckId, StringComparison.OrdinalIgnoreCase))
			{
				_state.SelectedBotDeckIdx = i;
				break;
			}
		}
	}

	public void select_partner_deck_by_id(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId)) return;
		for (int i = 0; i < _state.PlayerDecks.Count; i++)
		{
			if (string.Equals(_state.PlayerDecks[i].Id, deckId, StringComparison.OrdinalIgnoreCase))
			{
				_state.SelectedPartnerDeckIdx = i;
				break;
			}
		}
	}

	public void select_opp2_deck_by_id(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId)) return;
		for (int i = 0; i < _state.BotDecks.Count; i++)
		{
			if (string.Equals(_state.BotDecks[i].Id, deckId, StringComparison.OrdinalIgnoreCase))
			{
				_state.SelectedOpp2DeckIdx = i;
				break;
			}
		}
	}

	public string get_selected_player_deck_id() =>
		_state.SelectedPlayerDeckIdx < _state.PlayerDecks.Count ? _state.PlayerDecks[_state.SelectedPlayerDeckIdx].Id : MainLobbyViews.PlayerDeck;

	public string get_selected_bot_deck_id() =>
		_state.SelectedBotDeckIdx < _state.BotDecks.Count ? _state.BotDecks[_state.SelectedBotDeckIdx].Id : MainLobbyViews.BotDeck;

	public string get_selected_partner_deck_id() =>
		_state.SelectedPartnerDeckIdx < _state.PlayerDecks.Count ? _state.PlayerDecks[_state.SelectedPartnerDeckIdx].Id : get_selected_player_deck_id();

	public string get_selected_opp2_deck_id() =>
		_state.SelectedOpp2DeckIdx < _state.BotDecks.Count ? _state.BotDecks[_state.SelectedOpp2DeckIdx].Id : get_selected_bot_deck_id();

	public void flash_step_banner(string text, float duration = 0.9f)
	{
		_state.BannerText = text;
		float dur = MathF.Max(0.25f, duration);
		_state.BannerTotalDuration = dur;
		_state.BannerTimer = dur;
		MarkDirty(2);
	}

	public void show_lp_delta(bool isSelf, int amount, bool isRecover)
	{
		string txt = $"{(isRecover ? "+" : "-")}{amount}";
		if (isSelf)
		{
			_state.SelfLpDeltaText = txt;
			_state.SelfLpDeltaHeal = isRecover;
			_state.SelfLpDeltaTimer = 1.0f;
			// MDPro3 DamageFrame full-screen edge flash on self LP damage/heal
			_state.DamageFlashHeal = isRecover;
			_state.DamageFlashIntensity = Math.Clamp(amount / 2500f, 0.35f, 1.0f);
			_state.DamageFlashTimer = 0.65f;
		}
		else
		{
			_state.OppLpDeltaText = txt;
			_state.OppLpDeltaHeal = isRecover;
			_state.OppLpDeltaTimer = 1.0f;
		}
		MarkDirty(2);
	}

	public void show_board_prompt_bar(int promptId, string text, bool showConfirm, bool confirmEnabled, int cancelActionIdx, bool canSwitchList = false, string confirmLabel = "确认选择")
	{
		if (_state.BoardPromptId != promptId) _state.BoardUndoAvailable = false;
		_state.BoardPromptVisible = true;
		_state.BoardPromptId = promptId;
		_state.BoardPromptText = text;
		_state.BoardPromptShowConfirm = showConfirm;
		_state.BoardPromptConfirmEnabled = confirmEnabled;
		_state.BoardPromptCancelIdx = cancelActionIdx;
		_state.BoardPromptCanSwitchList = canSwitchList;
		_state.BoardPromptConfirmLabel = string.IsNullOrWhiteSpace(confirmLabel) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.show_board_prompt_bar") : confirmLabel;
		MarkDirty(2);
	}

	public void open_context_menu(int promptId, string title, Godot.Collections.Array actions, Vector2 anchor)
	{
		_state.ContextPromptId = promptId;
		_state.ContextTitle = title;
		_state.ContextAnchor = new EgoVec2(anchor.X, anchor.Y);
		_state.ContextActions.Clear();

		int activateTotal = 0;
		foreach (Variant v in actions)
		{
			if (v.VariantType == Variant.Type.Dictionary &&
				string.Equals(ReadStr(v.AsGodotDictionary(), "kind", ""), "activate", StringComparison.OrdinalIgnoreCase))
				activateTotal++;
		}

		int activateSeq = 0;
		foreach (Variant v in actions)
		{
			if (v.VariantType == Variant.Type.Dictionary)
			{
				var d = v.AsGodotDictionary();
				string kind = ReadStr(d, "kind", "");
				string rawVerb = ReadStr(d, "verb", ReadStr(d, "label", ""));
				int seqIdx = 0;
				if (string.Equals(kind, "activate", StringComparison.OrdinalIgnoreCase))
					seqIdx = activateSeq++;
				string shortVerb = SanitizeCompactOrbVerb(kind, rawVerb, seqIdx, activateTotal);
				_state.ContextActions.Add(new DuelHudState.ContextAction(
					ReadInt(d, "action_index", 0),
					kind,
					shortVerb));
			}
		}
		_state.ContextVisible = _state.ContextActions.Count > 0;
		_state.FlatActionRect = default;
		MarkDirty(2);
	}

	private static string SanitizeCompactOrbVerb(string kind, string rawVerb, int activateSeq, int activateTotal)
	{
		string k = (kind ?? "").Trim().ToLowerInvariant();
		switch (k)
		{
			case "summon": return ViewText.Get("duel.summon.normal");
			case "spsummon": return ViewText.Get("duel.summon.special");
			case "flipsummon": return ViewText.Get("duel.summon.flip");
			case "pendulum_summon": return ViewText.Get("duel.summon.pendulum");
			case "set_monster":
			case "mset":
				return ViewText.Get("duel.verb.set_monster");
			case "set_spell":
			case "sset":
			case "set":
				return ViewText.Get("duel.verb.set_spell");
			case "repos":
			case "reposition":
				return ViewText.Get("duel.verb.repos");
			case "to_attack": return ViewText.Get("duel.verb.to_attack");
			case "to_defense": return ViewText.Get("duel.verb.to_defense");
			case "attack": return ViewText.Get("duel.log.attack");
			case "activate":
				if (activateTotal > 1)
				{
					string[] circled = ["①", "②", "③", "④", "⑤", "⑥"];
					string tag = activateSeq >= 0 && activateSeq < circled.Length ? circled[activateSeq] : $"#{activateSeq + 1}";
					return ViewText.Format("duel.verb.numbered_effect", ("number", tag));
				}
				return ViewText.Get("duel.verb.activate");
			default:
			{
				string clean = (rawVerb ?? "").Trim();
				int dash = clean.IndexOf('—');
				if (dash > 0) clean = clean[..dash].Trim();
				int paren = clean.IndexOf('(');
				if (paren > 0) clean = clean[..paren].Trim();
				return string.IsNullOrEmpty(clean) ? ViewText.Get("duel.verb.execute") : clean;
			}
		}
	}

	public void open_decision_modal(
		int promptId, string title, string sub, string contextText,
		bool cardGallery, bool multiSelect, int minSel, int maxSel, int cancelActionIdx,
		Godot.Collections.Array choices) =>
		open_decision_modal_v2(
			promptId, cardGallery ? "card_strip" : "option_list", "",
			title, sub, contextText, cardGallery, multiSelect, minSel, maxSel,
			cancelActionIdx, ViewText.Get("ui.hosts.duel_hud_ego_ui.open_decision_modal"), -999, ViewText.Get("ui.hosts.duel_hud_ego_ui.open_decision_modal.2"), choices);

	public void open_decision_modal_v2(
		int promptId, string modalMode, string promptType,
		string title, string sub, string contextText,
		bool cardGallery, bool multiSelect, int minSel, int maxSel,
		int cancelActionIdx, string cancelLabel, int finishActionIdx, string finishLabel,
		Godot.Collections.Array choices)
	{
		_state.ModalRevision++;
		_state.ModalPromptId = promptId;
		_state.ModalMode = string.IsNullOrWhiteSpace(modalMode) ? (cardGallery ? "card_strip" : "option_list") : modalMode;
		_state.ModalPromptType = promptType ?? "";
		_state.ModalTitle = title;
		_state.ModalSub = sub;
		_state.ModalContext = contextText;
		_state.ModalHoverDesc = "";
		_state.ModalCardGallery = cardGallery;
		_state.ModalMulti = multiSelect;
		_state.ModalMinSel = Math.Max(0, minSel);
		_state.ModalMaxSel = Math.Max(1, promptType == "select_tribute" ? maxSel : Math.Max(_state.ModalMinSel, maxSel));
		_state.ModalCancelIdx = cancelActionIdx;
		_state.ModalCancelLabel = string.IsNullOrWhiteSpace(cancelLabel) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.open_decision_modal_v2") : cancelLabel;
		_state.ModalFinishIdx = finishActionIdx;
		_state.ModalFinishLabel = string.IsNullOrWhiteSpace(finishLabel) ? ViewText.Get("ui.hosts.duel_hud_ego_ui.open_decision_modal_v2.2") : finishLabel;
		_state.ModalOptionTabIdx = 0;
		_state.ModalLastHoveredZone = "";
		_state.ModalInspectedAction = -1;
		_state.ModalChoices.Clear();
		DuelModalSelection.Clear(_state);
		_state.ModalSumActive = false;
		_state.ModalSumExact = true;
		_state.ModalSumTarget = 0;
		_state.ModalSumMustCards.Clear();
		_state.ModalSortActive = false;
		_state.ModalSortIsChain = false;
		_state.ModalSortKeepDefaultIdx = -999;
		_state.ModalCounterActive = false;
		_state.ModalCounterType = 0;
		_state.ModalCounterRequired = 0;
		_state.ModalSearchActive = false;
		_state.ModalSearchQuery = "";
		_state.ModalSearchBoxRect = default;

		PopulateModalChoices(choices);

		// Auto-preselect the single candidate on single-card modals (especially select_chain) so the primary confirm button is immediately visible!
		if (!multiSelect &&
			!string.Equals(promptType, "select_unselect", StringComparison.Ordinal) &&
			_state.ModalChoices.Count == 1)
		{
			_state.ModalSinglePickedIdx = _state.ModalChoices[0].ActionIndex;
		}

		// Master Duel / YGOPro2 convention: immediately sync first candidate card into the Left Card Detail Inspector
		// instead of duplicating full card text inside the modal itself!
		if (_state.ModalMode == "card_strip" &&
			_state.ModalChoices.Count > 0 &&
			_state.ModalChoices[0].CardDetail.Count > 0)
		{
			_state.InspectorOverviewMode = false;
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.InspectCardRequested, _state.ModalChoices[0].CardDetail);
			if (GetViewportRect().Size.X >= 960f)
				_state.InspectorOpen = true;
		}

		_state.ModalOpen = _state.ModalChoices.Count > 0 || _state.ModalMode == "yes_no" ||
			finishActionIdx != -999 || cancelActionIdx != -999 || (multiSelect && _state.ModalMinSel == 0);
		_state.ModalPeeking = false;
		MarkDirty(2);
	}

	public void configure_modal_extras(Godot.Collections.Dictionary extras)
	{
		if (extras.ContainsKey("sum_meta") && extras["sum_meta"].VariantType == Variant.Type.Dictionary)
		{
			var sm = extras["sum_meta"].AsGodotDictionary();
			_state.ModalSumActive = true;
			_state.ModalSumExact = !sm.ContainsKey("exact") || sm["exact"].AsBool();
			_state.ModalSumTarget = ReadInt(sm, "target_sum", 0);
			_state.ModalSumMustCards.Clear();
			if (sm.ContainsKey("must_cards") && sm["must_cards"].VariantType == Variant.Type.Array)
			{
				foreach (Variant mv in sm["must_cards"].AsGodotArray())
				{
					if (mv.VariantType != Variant.Type.Dictionary) continue;
					var md = mv.AsGodotDictionary();
					_state.ModalSumMustCards.Add(new DuelHudState.SumMustItem(
						ReadStr(md, "name", ViewText.Get("ui.hosts.duel_hud_ego_ui.configure_modal_extras.name")),
						ReadInt(md, "val1", 0),
						ReadInt(md, "val2", 0),
						ReadStr(md, "zone", "")));
				}
			}
			_state.InvalidateSelectSumCache();
		}

		if (extras.ContainsKey("sort_meta") && extras["sort_meta"].VariantType == Variant.Type.Dictionary)
		{
			var srt = extras["sort_meta"].AsGodotDictionary();
			_state.ModalSortActive = true;
			_state.ModalSortIsChain = srt.ContainsKey("is_chain_sort") && srt["is_chain_sort"].AsBool();
			_state.ModalSortKeepDefaultIdx = ReadInt(extras, "sort_keep_default_idx", -999);
			_state.ModalMulti = true;
		}

		if (extras.ContainsKey("counter_meta") && extras["counter_meta"].VariantType == Variant.Type.Dictionary)
		{
			var cm = extras["counter_meta"].AsGodotDictionary();
			_state.ModalCounterActive = true;
			_state.ModalCounterType = ReadInt(cm, "counter_type", 0);
			_state.ModalCounterRequired = ReadInt(cm, "required_quantity", 1);
			if (_state.ModalChoices.Count == 1)
			{
				if (_state.ModalMulti) DuelModalSelection.FillCounters(_state);
				else DuelModalSelection.PreviewSingle(_state, 0);
			}
		}

		if (extras.ContainsKey("supports_card_search") && extras["supports_card_search"].AsBool())
		{
			_state.ModalSearchActive = true;
			_state.ModalOpen = true;
		}
		MarkDirty(2);
	}

	public void update_modal_choices(Godot.Collections.Array choices)
	{
		if (!_state.ModalOpen || !_state.ModalSearchActive) return;
		_state.ModalResultsRevision++;
		_state.ModalChoices.Clear();
		_state.ModalInspectedAction = -1;
		DuelModalSelection.Clear(_state);
		PopulateModalChoices(choices);
		if (_state.ModalChoices.Count == 1 && !_state.ModalMulti)
			_state.ModalSinglePickedIdx = _state.ModalChoices[0].ActionIndex;
		if (_state.ModalMode == "card_strip" &&
			_state.ModalChoices.Count > 0 &&
			_state.ModalChoices[0].CardDetail.Count > 0 &&
			!Engine.IsEditorHint())
		{
			EmitSignal(SignalName.InspectCardRequested, _state.ModalChoices[0].CardDetail);
		}
		MarkDirty(2);
	}

	private void PopulateModalChoices(Godot.Collections.Array choices)
	{
		foreach (Variant v in choices)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "card_code", ReadInt(d, "code", 0));
			bool useSleeve = d.ContainsKey("use_sleeve") && d["use_sleeve"].AsBool();
			bool rotate90 = d.ContainsKey("rotate_90") && d["rotate_90"].AsBool();
			ulong texId = rotate90
				? ResolveRotatedTextureId(code, ReadStr(d, "art_path", ""), ReadInt(d, "type", 0), ReadInt(d, "attribute", 0), useSleeve)
				: (useSleeve
					? ResolveSleeveTextureId()
					: ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ReadInt(d, "type", 0), ReadInt(d, "attribute", 0)));
			var detail = d.ContainsKey("detail") && d["detail"].VariantType == Variant.Type.Dictionary
				? d["detail"].AsGodotDictionary()
				: d.ContainsKey("card_detail") && d["card_detail"].VariantType == Variant.Type.Dictionary
					? d["card_detail"].AsGodotDictionary()
					: new Godot.Collections.Dictionary();
			_state.ModalChoices.Add(new DuelHudState.ModalChoiceItem(
				ReadInt(d, "action_index", 0),
				ReadStr(d, "kind", ""),
				ReadStr(d, "label", ""),
				ReadStr(d, "badge", ""),
				texId,
				GetTextureAspect(texId),
				ReadStr(d, "hover_desc", ReadStr(d, "desc", "")),
				detail,
				IsOpponent: d.ContainsKey("is_opponent") && d["is_opponent"].AsBool(),
				PreSelected: d.ContainsKey("pre_selected") && d["pre_selected"].AsBool(),
				ZoneKey: ReadStr(d, "zone_key", ""),
				StatLine: ReadStr(d, "stat_line", ""),
				CardType: ReadInt(d, "type", detail.ContainsKey("type") ? detail["type"].AsInt32() : 0),
				SumVal1: ReadInt(d, "sum_val1", 0),
				SumVal2: ReadInt(d, "sum_val2", 0),
				MaxCounters: ReadInt(d, "max_counters", 0),
				ShortEffect: ReadStr(d, "short_effect", ""),
				Position: ReadStr(d, "position", ""),
				TributeWeight: Math.Clamp(ReadInt(d, "tribute_weight", 1), 1, 255)));
		}
	}

	public void update_inspected_card(string title, string meta, string desc, Texture2D? tex = null)
	{
		_state.CardCode = 0;
		_state.CardTitle = title;
		_state.CardMeta = meta;
		_state.CardStatBadge = "";
		_state.CardStatTrend = 0;
		_state.CardAtkText = "";
		_state.CardAtkTrend = 0;
		_state.CardDefText = "";
		_state.CardDefTrend = 0;
		_state.CardIsDisabled = false;
		_state.CardTreatedAsName = "";
		_state.CardCountersSummary = "";
		_state.CardOverlays.Clear();
		_state.CardArtType = 0;
		_state.CardAttribute = 0;
		_state.CardRace = 0;
		_state.CardLevel = 0;
		_state.CardBaseLevel = 0;
		_state.CardLinkMarker = 0;
		_state.CardLScale = 0;
		_state.CardRScale = 0;
		_state.CardOverlayCount = 0;
		_state.CardGenderLabel = "";
		_state.CardLocationBadge = "";
		_state.CardIsFaceDownOnField = false;
		_state.CardDesc = desc;
		_state.CardArtTextureId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
	}

	public void update_inspected_card_rich(string title, string meta, string statBadge, int statTrend, string desc, Texture2D? tex = null, int cardType = 0)
	{
		_state.CardCode = 0;
		_state.CardTitle = title;
		_state.CardMeta = meta;
		_state.CardStatBadge = statBadge ?? "";
		_state.CardStatTrend = statTrend;
		_state.CardAtkText = "";
		_state.CardAtkTrend = 0;
		_state.CardDefText = "";
		_state.CardDefTrend = 0;
		_state.CardIsDisabled = false;
		_state.CardTreatedAsName = "";
		_state.CardCountersSummary = "";
		_state.CardOverlays.Clear();
		_state.CardAttribute = 0;
		_state.CardRace = 0;
		_state.CardLevel = 0;
		_state.CardBaseLevel = 0;
		_state.CardLinkMarker = 0;
		_state.CardLScale = 0;
		_state.CardRScale = 0;
		_state.CardOverlayCount = 0;
		_state.CardGenderLabel = "";
		_state.CardLocationBadge = "";
		_state.CardIsFaceDownOnField = false;
		_state.CardDesc = desc;
		_state.CardArtTextureId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
		_state.CardArtType = cardType;
	}

	public void update_inspected_card_structured(
		int code, int attribute, int race, int level, int baseLevel,
		int linkMarker, int lScale, int rScale, int overlayCount,
		string genderLabel, string locationBadge, bool isFaceDownOnField)
	{
		_state.CardCode = code;
		_state.CardAttribute = attribute;
		_state.CardRace = race;
		_state.CardLevel = level;
		_state.CardBaseLevel = baseLevel > 0 ? baseLevel : level;
		_state.CardLinkMarker = linkMarker;
		_state.CardLScale = lScale;
		_state.CardRScale = rScale;
		_state.CardOverlayCount = Math.Max(0, overlayCount);
		_state.CardGenderLabel = genderLabel ?? "";
		_state.CardLocationBadge = locationBadge ?? "";
		_state.CardIsFaceDownOnField = isFaceDownOnField;
	}

	public void update_inspected_card_tactical(
		string atkText, int atkTrend, string defText, int defTrend,
		bool isDisabled, string countersSummary, Godot.Collections.Array overlayCards,
		string treatedAsName = "")
	{
		_state.CardAtkText = atkText ?? "";
		_state.CardAtkTrend = atkTrend;
		_state.CardDefText = defText ?? "";
		_state.CardDefTrend = defTrend;
		_state.CardIsDisabled = isDisabled;
		_state.CardTreatedAsName = treatedAsName ?? "";
		_state.CardCountersSummary = countersSummary ?? "";
		_state.CardOverlays.Clear();
		foreach (Variant v in overlayCards)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "code", 0);
			string name = ReadStr(d, "name", code > 0 ? $"Card #{code}" : ViewText.Get("ui.hosts.duel_hud_ego_ui.update_inspected_card_tactical.name"));
			int ctype = ReadInt(d, "type", 0);
			ulong tid = ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));
			_state.CardOverlays.Add(new DuelHudState.PileItem(name, "", tid, GetTextureAspect(tid), false, d, ctype));
		}
	}

	public void show_card_inspector(Godot.Collections.Dictionary cardData, bool forceOpen = false)
	{
		if (cardData.Count == 0) return;
		int code = ReadInt(cardData, "code", 0);
		int atk = ReadInt(cardData, "attack", ReadInt(cardData, "atk", -1));
		int def = ReadInt(cardData, "defense", ReadInt(cardData, "def", -1));
		int baseAtk = ReadInt(cardData, "base_atk", atk);
		int baseDef = ReadInt(cardData, "base_def", def);
		int ctype = ReadInt(cardData, "type", 0);
		int attr = ReadInt(cardData, "attribute", 0);
		int race = ReadInt(cardData, "race", 0);
		int lvl = ReadInt(cardData, "level", 0);
		_state.CardCode = code;
		_state.CardTitle = ReadStr(cardData, "name", code > 0 ? $"Card #{code}" : ViewText.Get("ui.hosts.duel_hud_ego_ui.show_card_inspector.name"));
		_state.CardArtType = ctype;
		_state.CardAttribute = attr;
		_state.CardRace = race;
		_state.CardLevel = lvl;
		_state.CardBaseLevel = ReadInt(cardData, "base_level", lvl);
		_state.CardLinkMarker = ReadInt(cardData, "link_marker", 0);
		_state.CardLScale = ReadInt(cardData, "l_scale", 0);
		_state.CardRScale = ReadInt(cardData, "r_scale", 0);
		_state.CardOverlayCount = ReadInt(cardData, "overlay_count", 0);
		_state.CardGenderLabel = ReadStr(cardData, "gender_label", (ctype & 0x1) != 0 ? ViewText.Get("ui.hosts.duel_hud_ego_ui.show_card_inspector.gender_label") : "");
		_state.CardLocationBadge = ReadStr(cardData, "location_badge", "");
		_state.CardIsFaceDownOnField = false;
		_state.CardTreatedAsName = ReadStr(cardData, "treated_as_name", "");
		_state.CardAtkText = (ctype & 0x1) != 0 ? FormatStat(atk) : "";
		_state.CardDefText = (ctype & 0x1) != 0 && (ctype & 0x4000000) == 0 ? FormatStat(def) : "";
		_state.CardAtkTrend = atk >= 0 && baseAtk >= 0 ? Math.Sign(atk - baseAtk) : 0;
		_state.CardDefTrend = def >= 0 && baseDef >= 0 ? Math.Sign(def - baseDef) : 0;
		_state.CardMeta = (ctype & 0x1) != 0
			? $"LV {lvl} · ATK {FormatStat(atk)} / DEF {FormatStat(def)}"
			: ReadStr(cardData, "type_label", ViewText.Get("ui.hosts.duel_hud_ego_ui.show_card_inspector.type_label"));
		_state.CardDesc = ReadStr(cardData, "desc", ViewText.Get("ui.hosts.duel_hud_ego_ui.show_card_inspector.desc"));
		_state.CardArtTextureId = ResolveCardTextureId(code, ReadStr(cardData, "art_path", ""), ctype, attr);
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
		if (forceOpen) _state.InspectorOpen = true;
		MarkDirty(2);
	}

	public void sync_pile_counts(
		int selfDeck, int selfExtra, int selfGrave, int selfBanished,
		int oppDeck, int oppExtra, int oppGrave, int oppBanished)
	{
		_state.SelfDeckCount = Math.Max(0, selfDeck);
		_state.SelfExtraCount = Math.Max(0, selfExtra);
		_state.SelfGraveCount = Math.Max(0, selfGrave);
		_state.SelfBanishedCount = Math.Max(0, selfBanished);
		_state.OppDeckCount = Math.Max(0, oppDeck);
		_state.OppExtraCount = Math.Max(0, oppExtra);
		_state.OppGraveCount = Math.Max(0, oppGrave);
		_state.OppBanishedCount = Math.Max(0, oppBanished);
		MarkDirty(2);
	}

	public void open_pile_viewer(string zoneKey, string title, string subtitle, Godot.Collections.Array cards, bool openModal = true)
	{
		_state.ActivePileKey = zoneKey;
		_state.PileTitle = title;
		_state.PileSubtitle = subtitle;
		_state.PileItems.Clear();

		foreach (Variant v in cards)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			bool hidden = d.ContainsKey("is_hidden") && d["is_hidden"].AsBool();
			int code = ReadInt(d, "code", 0);
			if (code <= 0) hidden = true;

			string name = hidden ? ViewText.Get("ui.hosts.duel_hud_ego_ui.open_pile_viewer.name") : ReadStr(d, "name", $"Card #{code}");
			int ctype = ReadInt(d, "type", 0);
			string meta;
			if (hidden)
				meta = ViewText.Get("ui.hosts.duel_hud_ego_ui.open_pile_viewer");
			else if ((ctype & 0x1) != 0)
				meta = (ctype & 0x4000000) != 0
					? $"LINK · {FormatStat(ReadInt(d, "attack", 0))}"
					: $"{FormatStat(ReadInt(d, "attack", 0))} / {FormatStat(ReadInt(d, "defense", 0))}";
			else if ((ctype & 0x2) != 0)
				meta = ViewText.Get("ui.hosts.duel_hud_ego_ui.open_pile_viewer.2");
			else if ((ctype & 0x4) != 0)
				meta = ViewText.Get("ui.hosts.duel_hud_ego_ui.open_pile_viewer.3");
			else
				meta = "";

			ulong texId = hidden
				? ResolveSleeveTextureId()
				: ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));

			_state.PileItems.Add(new DuelHudState.PileItem(name, meta, texId, GetTextureAspect(texId), hidden, d, ctype));
		}

		if (openModal)
			_state.PileModalOpen = true;
		MarkDirty(2);
	}

	public void set_pile_list(string title, Godot.Collections.Array cards) =>
		open_pile_viewer(_state.ActivePileKey, title, "", cards, openModal: true);

	public void show_pile_list(string title, Godot.Collections.Array cards) =>
		open_pile_viewer(_state.ActivePileKey, title, "", cards, openModal: true);

	public void append_log_header(string title)
	{
		_state.LogItems.Insert(0, new DuelHudState.LogItem("header", title, "", "", 0UL, 1f, new Godot.Collections.Dictionary(), IsHeader: true));
		if (_state.LogItems.Count > 140)
			_state.LogItems.RemoveAt(_state.LogItems.Count - 1);
		MarkDirty(2);
	}

	public void append_log_entry(string side, string cardTitle, string summary, string zoneTag, Texture2D? tex, Godot.Collections.Dictionary cardData)
	{
		ulong texId = tex is not null
			? RegisterTexture($"tex:{tex.GetInstanceId()}", tex)
			: ResolveCardTextureId(ReadInt(cardData, "code", 0), ReadStr(cardData, "art_path", ""), ReadInt(cardData, "type", 0), ReadInt(cardData, "attribute", 0));
		bool isChain = summary.StartsWith("发动", StringComparison.Ordinal) || _state.ActiveChains.Count > 0;
		_state.LogItems.Insert(0, new DuelHudState.LogItem(side, cardTitle, summary, zoneTag, texId, GetTextureAspect(texId), cardData, IsHeader: false, IsChainIndent: isChain));
		if (_state.LogItems.Count > 140)
			_state.LogItems.RemoveAt(_state.LogItems.Count - 1);
		MarkDirty(2);
	}

	private ulong ResolveSleeveTextureId()
	{
		if (_cardTexCache is null) return 0UL;
		const string key = "card:sleeve";
		ulong existing = GetTextureId(key);
		if (existing != 0UL) return existing;

		Variant res = _cardTexCache.Call("get_sleeve_texture");
		return res.Obj is Texture2D tex ? RegisterTexture(key, tex) : 0UL;
	}

	private ulong ResolveCardTextureId(int code, string artPath, int cardType, int attr)
	{
		if (code <= 0 || _cardTexCache is null) return 0UL;
		string key = $"card:{code}";
		ulong existing = GetTextureId(key);
		if (existing != 0UL) return existing;

		Variant res = _cardTexCache.Call("get_card_art", code, artPath, cardType, attr);
		return res.Obj is Texture2D tex ? RegisterTexture(key, tex) : 0UL;
	}

	private ulong ResolveRotatedTextureId(int code, string artPath, int cardType, int attr, bool useSleeve)
	{
		if (_cardTexCache is null) return 0UL;
		string key = useSleeve ? "card_rot90:sleeve" : $"card_rot90:{code}";
		ulong existing = GetTextureId(key);
		if (existing != 0UL) return existing;

		Variant res = useSleeve
			? _cardTexCache.Call("get_sleeve_texture")
			: (code > 0 ? _cardTexCache.Call("get_card_art", code, artPath, cardType, attr) : default);
		if (res.Obj is not Texture2D srcTex)
			return useSleeve ? ResolveSleeveTextureId() : ResolveCardTextureId(code, artPath, cardType, attr);

		Image? srcImg = srcTex.GetImage();
		if (srcImg is null)
			return RegisterTexture(key, srcTex);

		var rotImg = (Image)srcImg.Duplicate();
		if (rotImg.IsCompressed())
			rotImg.Decompress();
		rotImg.Rotate90(ClockDirection.Counterclockwise);
		ImageTexture rotTex = ImageTexture.CreateFromImage(rotImg);
		return RegisterTexture(key, rotTex);
	}

	private static string FormatStat(int value) => value < 0 ? "?" : value.ToString();

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;

	private static bool ReadBool(Godot.Collections.Dictionary d, string key, bool fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsBool() : fallback;
}
