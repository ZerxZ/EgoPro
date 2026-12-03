using EgoGui.Core;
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

	private readonly DuelHudState _state = new();
	private Node? _cardTexCache;

	public override void _Ready()
	{
		if (!Engine.IsEditorHint())
			_cardTexCache = GetNodeOrNull("/root/CardTextureCache");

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
			HoverPromptZone: zk => { if (!Engine.IsEditorHint()) EmitSignal(SignalName.PromptHoverZoneChanged, zk); });

		RenderCallback = ui => DuelHudViews.RenderAll(ui, _state, in callbacks);

		if (Engine.IsEditorHint())
			ApplyEditorPreviewState();

		base._Ready();
	}

	private void ApplyEditorPreviewState()
	{
		if (!Engine.IsEditorHint()) return;
		_state.SelfName = "玩家 (预览)";
		_state.PlayerGender = "male";
		_state.PlayerGenderLabel = "男性";
		_state.OppName = "试作型决斗机 · 雷欧";
		_state.SelfLpTarget = 8000;
		_state.SelfLpDisplay = 8000f;
		_state.OppLpTarget = 8000;
		_state.OppLpDisplay = 8000f;
		_state.TurnCount = 2;
		_state.Phase = "Main1";
		_state.IsSelfTurn = true;
		_state.ActionHintText = "编辑器实时预览 · EgoGui 纯 _Draw() 底层渲染";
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
			_state.CardTitle = "星光咏叹 · 艾莉娅";
			_state.CardMeta = "光 · 魔法师族 · 效果 · ★7";
			_state.CardStatBadge = "ATK 2600 / DEF 2100";
			_state.CardDesc = "（编辑器预览样本）①：展示 EgoGui Control 纯 _Draw() 底层绘制与自动换行效果。";
		}
		RequestEditorPreviewRefresh();
	}

	public override void _Process(double delta)
	{
		_state.TickTimers((float)delta);
		base._Process(delta);
	}

	// ==================== Typed & GDScript-Accessible Control API ====================

	public bool wants_capture_mouse() => WantCaptureMouse;
	public bool is_inspector_visible() => _state.InspectorOpen;
	public bool is_card_detail_open() => _state.CardDetailLightboxOpen;
	public bool is_pile_modal_open() => _state.PileModalOpen;
	public string get_active_pile_key() => _state.ActivePileKey;
	public bool is_any_modal_open() => _state.IsAnyModalOpen;
	public void set_show_return_to_maker(bool show) => _state.ShowReturnToMaker = show;
	public void set_view_mode_2d(bool is2d) => _state.Is2DView = is2d;
	public void set_inspector_visible(bool visible) => _state.InspectorOpen = visible;
	public void open_card_detail_lightbox() => _state.CardDetailLightboxOpen = true;
	public void close_card_detail_lightbox() => _state.CardDetailLightboxOpen = false;
	public void close_pile_viewer() => _state.PileModalOpen = false;
	public void set_action_hint(string text) => _state.ActionHintText = text ?? "";
	public void set_chain_hold_override(string label) => _state.ChainHoldOverride = label ?? "";
	public void set_player_gender_ui(string genderKey, string genderLabel)
	{
		_state.PlayerGender = string.IsNullOrWhiteSpace(genderKey) ? "male" : genderKey;
		_state.PlayerGenderLabel = string.IsNullOrWhiteSpace(genderLabel) ? "男性" : genderLabel;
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
		_state.ExternalClientKind = string.IsNullOrWhiteSpace(clientKind) ? "内置原创星光卡包" : clientKind;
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
	}
	public void set_pile_card_actions(int promptId, Godot.Collections.Dictionary actionsByCode)
	{
		_state.PileActionPromptId = promptId;
		_state.PileActionsByCode.Clear();
		foreach (Variant key in actionsByCode.Keys)
		{
			int code = key.AsInt32();
			if (code <= 0 || actionsByCode[key].VariantType != Variant.Type.Array) continue;
			var list = new List<DuelHudState.ContextAction>();
			foreach (Variant item in actionsByCode[key].AsGodotArray())
			{
				if (item.VariantType != Variant.Type.Dictionary) continue;
				var d = item.AsGodotDictionary();
				list.Add(new DuelHudState.ContextAction(
					ReadInt(d, "action_index", 0),
					ReadStr(d, "kind", ""),
					ReadStr(d, "verb", ReadStr(d, "label", ""))));
			}
			if (list.Count > 0) _state.PileActionsByCode[code] = list;
		}
	}

	public bool trigger_modal_quick_pick(int zeroBasedIndex)
	{
		if (!_state.ModalOpen || _state.ModalPeeking) return false;
		if (_state.ModalMode is "effect_yn" or "yes_no")
		{
			if (zeroBasedIndex == 0 && _state.ModalChoices.Count > 0)
			{
				int idx = _state.ModalChoices[0].ActionIndex;
				_state.ModalOpen = false;
				EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, idx);
				return true;
			}
			if (zeroBasedIndex == 1 && _state.ModalCancelIdx != -999)
				return trigger_modal_cancel();
			return false;
		}
		if (_state.ModalMulti) return false;
		if (zeroBasedIndex < 0 || zeroBasedIndex >= _state.ModalChoices.Count) return false;
		var item = _state.ModalChoices[zeroBasedIndex];
		_state.ModalOpen = false;
		EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, item.ActionIndex);
		return true;
	}

	public bool trigger_modal_confirm()
	{
		if (!_state.ModalOpen || _state.ModalPeeking) return false;
		if (_state.ModalMode is "effect_yn" or "yes_no")
		{
			if (_state.ModalChoices.Count == 0) return false;
			int idx = _state.ModalChoices[0].ActionIndex;
			_state.ModalOpen = false;
			EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, idx);
			return true;
		}
		if (_state.ModalMulti)
		{
			bool ready = _state.ModalSelected.Count >= _state.ModalMinSel && _state.ModalSelected.Count <= _state.ModalMaxSel;
			if (!ready) return false;
			var arr = new Godot.Collections.Array();
			foreach (int i in _state.ModalSelectedOrder) arr.Add(i);
			_state.ModalOpen = false;
			EmitSignal(SignalName.PromptMultiSubmitted, _state.ModalPromptId, arr);
			return true;
		}
		if (_state.ModalSinglePickedIdx >= 0)
		{
			int idx = _state.ModalSinglePickedIdx;
			_state.ModalOpen = false;
			EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, idx);
			return true;
		}
		if (_state.ModalFinishIdx != -999)
		{
			int fidx = _state.ModalFinishIdx;
			_state.ModalOpen = false;
			EmitSignal(SignalName.PromptActionSubmitted, _state.ModalPromptId, fidx);
			return true;
		}
		return false;
	}

	public bool trigger_modal_cancel()
	{
		if (!_state.ModalOpen || _state.ModalCancelIdx == -999) return false;
		int pid = _state.ModalPromptId;
		int cancelIdx = _state.ModalCancelIdx;
		_state.ModalOpen = false;
		EmitSignal(SignalName.PromptActionSubmitted, pid, cancelIdx);
		return true;
	}

	public void show_summon_cutin(string category, string badgeTitle, string cardName, string statsText, Texture2D? tex = null, float duration = 0.95f)
	{
		_state.SummonCutInCategory = category ?? "special";
		_state.SummonCutInBadge = badgeTitle ?? "特殊召唤";
		_state.SummonCutInName = cardName ?? "";
		_state.SummonCutInStats = statsText ?? "";
		_state.SummonCutInTexId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.SummonCutInAspect = GetTextureAspect(_state.SummonCutInTexId);
		float dur = MathF.Max(0.45f, duration);
		_state.SummonCutInDuration = dur;
		_state.SummonCutInTimer = dur;
	}

	public void show_turn_banner(int turnCount, bool isSelf, float duration = 0.95f)
	{
		_state.TurnBannerNumber = Math.Max(1, turnCount);
		_state.TurnBannerIsSelf = isSelf;
		float dur = MathF.Max(0.45f, duration);
		_state.TurnBannerDuration = dur;
		_state.TurnBannerTimer = dur;
	}

	public void show_chain_solve(int chainIndex, string cardName, bool negated = false, float duration = 0.65f)
	{
		_state.SolvingChainIndex = Math.Max(1, chainIndex);
		_state.ChainSolveCardName = cardName ?? "";
		_state.ChainSolveNegated = negated;
		_state.ChainSolveTimer = MathF.Max(0.35f, duration);
	}

	public void clear_chain_solve()
	{
		_state.SolvingChainIndex = 0;
		_state.ChainSolveTimer = 0f;
		_state.ChainSolveNegated = false;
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
	}

	public void show_reveal_cards(string title, Godot.Collections.Array cards, float duration = 2.6f)
	{
		_state.RevealToastTitle = string.IsNullOrWhiteSpace(title) ? "公开卡片确认" : title;
		_state.RevealCards.Clear();
		foreach (Variant v in cards)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "code", 0);
			int ctype = ReadInt(d, "type", 0);
			string name = ReadStr(d, "name", code > 0 ? $"Card #{code}" : "公开卡片");
			ulong texId = ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));
			_state.RevealCards.Add(new DuelHudState.PileItem(name, "", texId, GetTextureAspect(texId), false, d, ctype));
		}
		if (_state.RevealCards.Count > 0)
			_state.RevealToastTimer = MathF.Max(1.2f, duration);
	}

	public void show_duel_result(
		bool won, bool isDraw, string reason, int turns,
		int selfLp, int oppLp, int summons, int chains, int attacks, int ariaFavor)
	{
		_state.TurnBannerTimer = 0f;
		_state.BattleCalloutTimer = 0f;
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
	}

	public void hide_duel_result() => _state.DuelResultOpen = false;

	public void sync_turn_runtime(int remainingSeconds, bool hasPendingAction)
	{
		_state.RemainingTimeSeconds = remainingSeconds;
		_state.HasPendingAction = hasPendingAction;
	}

	public void set_hover_tooltip(bool visible, string text, Vector2 screenPos)
	{
		_state.HoverTooltipVisible = visible && !string.IsNullOrWhiteSpace(text);
		_state.HoverTooltipText = text ?? "";
		_state.HoverTooltipPos = new EgoVec2(screenPos.X, screenPos.Y);
	}
	public void sync_pile_actionable(bool selfExtra, bool selfGrave, bool selfBanished)
	{
		_state.SelfExtraActionable = selfExtra;
		_state.SelfGraveActionable = selfGrave;
		_state.SelfBanishedActionable = selfBanished;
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
				ReadStr(d, "card_name", code > 0 ? $"Card #{code}" : "发动效果"),
				texId,
				GetTextureAspect(texId),
				ctype));
		}
	}
	public void toggle_log_drawer() => _state.LogOpen = !_state.LogOpen;
	public void set_settings_open(bool open) => _state.SettingsOpen = open;
	public void close_context_menu() => _state.ContextVisible = false;
	public void close_phase_modal() => _state.PhaseModalOpen = false;
	public void hide_board_prompt_bar() => _state.BoardPromptVisible = false;
	public void close_decision_modal() { _state.ModalOpen = false; _state.ModalPeeking = false; _state.ModalSelected.Clear(); _state.ModalSelectedOrder.Clear(); _state.ModalSinglePickedIdx = -1; }
	public void clear_all_prompts()
	{
		_state.ContextVisible = false;
		_state.ContextActions.Clear();
		_state.PhaseModalOpen = false;
		_state.PhaseTransitions.Clear();
		_state.BoardPromptVisible = false;
		_state.ModalOpen = false;
		_state.ModalPeeking = false;
		_state.ModalSelected.Clear();
		_state.ModalSelectedOrder.Clear();
		_state.ModalSinglePickedIdx = -1;
		_state.ModalLastHoveredZone = "";
		_state.PileActionsByCode.Clear();
	}
	public void clear_log_entries() => _state.LogItems.Clear();

	public void sync_hud_state(
		string selfName, int selfLp, string oppName, int oppLp, int ariaFavor,
		int turnCount, string phase, bool isSelfTurn, string chainMode, bool isPaused, bool isFast)
	{
		_state.SelfName = string.IsNullOrWhiteSpace(selfName) ? EgoPro.Backend.EraGenderRules.DefaultPlayerName : selfName;
		_state.OppName = string.IsNullOrWhiteSpace(oppName) ? "对手" : oppName;
		_state.SelfLpTarget = Math.Max(0, selfLp);
		_state.OppLpTarget = Math.Max(0, oppLp);
		_state.AriaFavor = ariaFavor;
		_state.TurnCount = Math.Max(1, turnCount);
		_state.Phase = string.IsNullOrWhiteSpace(phase) ? "Main1" : phase;
		_state.IsSelfTurn = isSelfTurn;
		_state.ChainMode = string.IsNullOrWhiteSpace(chainMode) ? "auto" : chainMode;
		_state.IsPaused = isPaused;
		_state.IsFast = isFast;
	}

	public void set_phase_transitions(int promptId, Godot.Collections.Dictionary transitions)
	{
		_state.PhasePromptId = promptId;
		_state.PhaseTransitions.Clear();
		foreach (Variant key in transitions.Keys)
			_state.PhaseTransitions[key.AsString()] = transitions[key].AsInt32();
	}

	public void set_catalog_decks(string mountStatus, Godot.Collections.Array playerDecks, Godot.Collections.Array botDecks)
	{
		_state.MountStatus = mountStatus;
		_state.PlayerDecks.Clear();
		foreach (Variant v in playerDecks)
			if (v.VariantType == Variant.Type.Dictionary)
			{
				var d = v.AsGodotDictionary();
				_state.PlayerDecks.Add(new DuelHudState.DeckItem(ReadStr(d, "id", ""), ReadStr(d, "name", "")));
			}

		_state.BotDecks.Clear();
		foreach (Variant v in botDecks)
			if (v.VariantType == Variant.Type.Dictionary)
			{
				var d = v.AsGodotDictionary();
				_state.BotDecks.Add(new DuelHudState.DeckItem(ReadStr(d, "id", ""), ReadStr(d, "name", "")));
			}

		_state.SelectedPlayerDeckIdx = Math.Clamp(_state.SelectedPlayerDeckIdx, 0, Math.Max(0, _state.PlayerDecks.Count - 1));
		_state.SelectedBotDeckIdx = Math.Clamp(_state.SelectedBotDeckIdx, 0, Math.Max(0, _state.BotDecks.Count - 1));
	}

	public string get_selected_player_deck_id() =>
		_state.SelectedPlayerDeckIdx < _state.PlayerDecks.Count ? _state.PlayerDecks[_state.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";

	public string get_selected_bot_deck_id() =>
		_state.SelectedBotDeckIdx < _state.BotDecks.Count ? _state.BotDecks[_state.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";

	public void flash_step_banner(string text, float duration = 0.9f)
	{
		_state.BannerText = text;
		float dur = MathF.Max(0.25f, duration);
		_state.BannerTotalDuration = dur;
		_state.BannerTimer = dur;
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
	}

	public void show_board_prompt_bar(int promptId, string text, bool showConfirm, bool confirmEnabled, int cancelActionIdx, bool canSwitchList = false, string confirmLabel = "确认选择")
	{
		_state.BoardPromptVisible = true;
		_state.BoardPromptId = promptId;
		_state.BoardPromptText = text;
		_state.BoardPromptShowConfirm = showConfirm;
		_state.BoardPromptConfirmEnabled = confirmEnabled;
		_state.BoardPromptCancelIdx = cancelActionIdx;
		_state.BoardPromptCanSwitchList = canSwitchList;
		_state.BoardPromptConfirmLabel = string.IsNullOrWhiteSpace(confirmLabel) ? "确认选择" : confirmLabel;
	}

	public void open_context_menu(int promptId, string title, Godot.Collections.Array actions, Vector2 anchor)
	{
		_state.ContextPromptId = promptId;
		_state.ContextTitle = title;
		_state.ContextAnchor = new EgoVec2(anchor.X, anchor.Y);
		_state.ContextActions.Clear();
		foreach (Variant v in actions)
		{
			if (v.VariantType == Variant.Type.Dictionary)
			{
				var d = v.AsGodotDictionary();
				_state.ContextActions.Add(new DuelHudState.ContextAction(
					ReadInt(d, "action_index", 0),
					ReadStr(d, "kind", ""),
					ReadStr(d, "verb", ReadStr(d, "label", ""))));
			}
		}
		_state.ContextVisible = _state.ContextActions.Count > 0;
	}

	public void open_decision_modal(
		int promptId, string title, string sub, string contextText,
		bool cardGallery, bool multiSelect, int minSel, int maxSel, int cancelActionIdx,
		Godot.Collections.Array choices) =>
		open_decision_modal_v2(
			promptId, cardGallery ? "card_strip" : "option_list", "",
			title, sub, contextText, cardGallery, multiSelect, minSel, maxSel,
			cancelActionIdx, "取消 / 跳过", -999, "完成选择", choices);

	public void open_decision_modal_v2(
		int promptId, string modalMode, string promptType,
		string title, string sub, string contextText,
		bool cardGallery, bool multiSelect, int minSel, int maxSel,
		int cancelActionIdx, string cancelLabel, int finishActionIdx, string finishLabel,
		Godot.Collections.Array choices)
	{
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
		_state.ModalMaxSel = Math.Max(1, Math.Max(_state.ModalMinSel, maxSel));
		_state.ModalCancelIdx = cancelActionIdx;
		_state.ModalCancelLabel = string.IsNullOrWhiteSpace(cancelLabel) ? "取消 / 跳过" : cancelLabel;
		_state.ModalFinishIdx = finishActionIdx;
		_state.ModalFinishLabel = string.IsNullOrWhiteSpace(finishLabel) ? "完成选择" : finishLabel;
		_state.ModalSinglePickedIdx = -1;
		_state.ModalLastHoveredZone = "";
		_state.ModalChoices.Clear();
		_state.ModalSelected.Clear();
		_state.ModalSelectedOrder.Clear();

		foreach (Variant v in choices)
		{
			if (v.VariantType != Variant.Type.Dictionary) continue;
			var d = v.AsGodotDictionary();
			int code = ReadInt(d, "card_code", ReadInt(d, "code", 0));
			bool useSleeve = d.ContainsKey("use_sleeve") && d["use_sleeve"].AsBool();
			ulong texId = useSleeve
				? ResolveSleeveTextureId()
				: ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ReadInt(d, "type", 0), ReadInt(d, "attribute", 0));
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
				CardType: ReadInt(d, "type", detail.ContainsKey("type") ? detail["type"].AsInt32() : 0)));
		}

		// Pre-populate hover text with first card's effect description for EffectYn / single-choice clarity
		if (_state.ModalChoices.Count > 0 && !string.IsNullOrWhiteSpace(_state.ModalChoices[0].HoverDesc))
			_state.ModalHoverDesc = _state.ModalChoices[0].HoverDesc;

		_state.ModalOpen = _state.ModalChoices.Count > 0 || _state.ModalMode == "yes_no";
		_state.ModalPeeking = false;
	}

	public void update_inspected_card(string title, string meta, string desc, Texture2D? tex = null)
	{
		_state.CardTitle = title;
		_state.CardMeta = meta;
		_state.CardStatBadge = "";
		_state.CardStatTrend = 0;
		_state.CardDesc = desc;
		_state.CardArtTextureId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
	}

	public void update_inspected_card_rich(string title, string meta, string statBadge, int statTrend, string desc, Texture2D? tex = null, int cardType = 0)
	{
		_state.CardTitle = title;
		_state.CardMeta = meta;
		_state.CardStatBadge = statBadge ?? "";
		_state.CardStatTrend = statTrend;
		_state.CardDesc = desc;
		_state.CardArtTextureId = tex is not null ? RegisterTexture($"tex:{tex.GetInstanceId()}", tex) : 0UL;
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
		_state.CardArtType = cardType;
	}

	public void show_card_inspector(Godot.Collections.Dictionary cardData, bool forceOpen = false)
	{
		if (cardData.Count == 0) return;
		int code = ReadInt(cardData, "code", 0);
		_state.CardTitle = ReadStr(cardData, "name", code > 0 ? $"Card #{code}" : "未知卡片");
		int atk = ReadInt(cardData, "attack", -1);
		int def = ReadInt(cardData, "defense", -1);
		int lvl = ReadInt(cardData, "level", 0);
		_state.CardMeta = atk >= 0 ? $"LV {lvl} · ATK {atk} / DEF {def}" : ReadStr(cardData, "type_label", "魔法 / 陷阱");
		_state.CardDesc = ReadStr(cardData, "desc", "（暂无效果文本）");
		_state.CardArtTextureId = ResolveCardTextureId(code, ReadStr(cardData, "art_path", ""), ReadInt(cardData, "type", 0), ReadInt(cardData, "attribute", 0));
		_state.CardArtAspect = GetTextureAspect(_state.CardArtTextureId);
		if (forceOpen) _state.InspectorOpen = true;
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

			string name = hidden ? "里侧表示卡片" : ReadStr(d, "name", $"Card #{code}");
			int ctype = ReadInt(d, "type", 0);
			string meta;
			if (hidden)
				meta = "未公开";
			else if ((ctype & 0x1) != 0)
				meta = (ctype & 0x4000000) != 0
					? $"LINK · {ReadInt(d, "attack", 0)}"
					: $"{ReadInt(d, "attack", 0)} / {ReadInt(d, "defense", 0)}";
			else if ((ctype & 0x2) != 0)
				meta = "魔法卡";
			else if ((ctype & 0x4) != 0)
				meta = "陷阱卡";
			else
				meta = "";

			ulong texId = hidden
				? ResolveSleeveTextureId()
				: ResolveCardTextureId(code, ReadStr(d, "art_path", ""), ctype, ReadInt(d, "attribute", 0));

			_state.PileItems.Add(new DuelHudState.PileItem(name, meta, texId, GetTextureAspect(texId), hidden, d, ctype));
		}

		if (openModal)
			_state.PileModalOpen = true;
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

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;
}
