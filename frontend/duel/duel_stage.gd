extends Node
## DuelStage — 对齐参考图布局的沉浸式决斗 HUD + 阶段圆环弹窗 + 右侧结构化卡片记录抽屉 + 演出队列缓冲控制

const PHASE_ORDER := ["Draw", "Standby", "Main1", "Battle", "Main2", "End"]

@onready var _board_3d: DuelBoard3D = $DuelBoard3D
@onready var _hand_fan: HandCardFan = $HUD/RootMargin/HandCardFan
@onready var _fps_label: Label = %FpsLabel

# 左下我方与右上对手斜切 LP 铭牌
@onready var _self_banner_panel: PanelContainer = %SelfBannerPanel
@onready var _self_avatar_slot: CenterContainer = %SelfAvatarSlot
@onready var _self_name_label: Label = %SelfNameLabel
@onready var _self_lp_value_label: Label = %SelfLpValueLabel
@onready var _self_lp_delta_label: Label = %SelfLpDeltaLabel
@onready var _favor_badge_label: Label = %FavorBadgeLabel

@onready var _opp_banner_panel: PanelContainer = %OppBannerPanel
@onready var _opp_avatar_slot: CenterContainer = %OppAvatarSlot
@onready var _opp_name_label: Label = %OppNameLabel
@onready var _opp_lp_value_label: Label = %OppLpValueLabel
@onready var _opp_lp_delta_label: Label = %OppLpDeltaLabel

# 中右部圆形 Turn/Phase 晶球槽位
@onready var _phase_orb_slot: CenterContainer = %PhaseOrbSlot
var _phase_orb_btn: DuelUiFactory.PhaseOrbButton

# 右下角播放控制胶囊 + 四枚圆形功能钮 (Auto / Log / Info / Settings)
@onready var _playback_pill_panel: PanelContainer = %PlaybackPillPanel
@onready var _pause_btn: Button = %PauseBtn
@onready var _speed_btn: Button = %SpeedBtn
@onready var _chain_mode_btn: Button = %ChainModeBtn
@onready var _log_toggle_btn: Button = %LogToggleBtn
@onready var _info_toggle_btn: Button = %InfoToggleBtn
@onready var _menu_toggle_btn: Button = %MenuToggleBtn

# 右侧侧滑结构化卡片战报抽屉 (Screenshot 3)
@onready var _right_log_drawer: PanelContainer = %RightLogDrawer
@onready var _log_scroll: ScrollContainer = %LogScroll
@onready var _log_entry_list: VBoxContainer = %LogEntryList

# 左侧浮动卡片详情与墓地/除外查看器
@onready var _left_inspector_drawer: PanelContainer = %LeftInspectorDrawer
@onready var _close_inspect_btn: Button = %CloseInspectBtn
@onready var _inspect_art: TextureRect = %InspectArt
@onready var _inspect_title: Label = %InspectTitle
@onready var _inspect_meta: Label = %InspectMeta
@onready var _inspect_desc: RichTextLabel = %InspectDesc
@onready var _pile_title_label: Label = %PileTitleLabel
@onready var _pile_list_box: VBoxContainer = %PileListBox

# Era 伙伴口上气泡 & 中央步骤横幅 & 卡片上下文操作菜单
@onready var _cutin_panel: PanelContainer = %EraCutinPanel
@onready var _cutin_speaker: Label = %EraCutinSpeaker
@onready var _cutin_text: Label = %EraCutinText
@onready var _step_banner_panel: PanelContainer = %StepBannerPanel
@onready var _step_banner_label: Label = %StepBannerLabel
@onready var _context_popup: PanelContainer = %CardContextPopup
@onready var _context_title: Label = %ContextCardTitle
@onready var _context_btn_box: VBoxContainer = %ContextBtnBox

# 阶段选择模态窗 (Screenshot 2: Draw - Standby - Main1 - Battle - Main2 - End)
@onready var _phase_select_backdrop: ColorRect = %PhaseSelectBackdrop
@onready var _phase_select_modal: PanelContainer = %PhaseSelectModal
@onready var _phase_header_bar: PanelContainer = %PhaseHeaderBar
@onready var _phase_nodes_row: HBoxContainer = %PhaseNodesRow
@onready var _phase_cancel_btn: Button = %PhaseCancelBtn
var _phase_node_buttons: Dictionary = {} # phase_id -> DuelUiFactory.PhaseNodeButton

# 通用决策弹窗 (猜拳/先后攻/连锁/选卡)
@onready var _modal_backdrop: ColorRect = %ModalBackdrop
@onready var _modal_card: PanelContainer = %ModalPanel
@onready var _modal_header_bar: PanelContainer = %ModalHeaderBar
@onready var _modal_title: Label = %ModalTitleLabel
@onready var _modal_sub: Label = %ModalSubLabel
@onready var _modal_choices_grid: GridContainer = %ModalChoicesGrid
@onready var _modal_confirm_btn: Button = %ModalConfirmBtn
@onready var _modal_cancel_btn: Button = %ModalCancelBtn
@onready var _peek_board_btn: Button = %PeekBoardBtn

# 设置与换卡组弹窗 (点击右下 ⚙ 打开)
@onready var _settings_backdrop: ColorRect = %SettingsBackdrop
@onready var _settings_modal: PanelContainer = %SettingsModal
@onready var _mount_status_label: Label = %MountStatusLabel
@onready var _player_deck_opt: OptionButton = %PlayerDeckSelect
@onready var _bot_deck_opt: OptionButton = %BotDeckSelect
@onready var _new_duel_btn: Button = %NewDuelBtn
@onready var _spectate_btn: Button = %SpectateBtn
@onready var _auto_step_btn: Button = %AutoStepBtn
@onready var _surrender_btn: Button = %SurrenderBtn
@onready var _close_settings_btn: Button = %CloseSettingsBtn

var _player_decks: Array = []
var _bot_decks: Array = []
var _latest_snapshot: Dictionary = {}
var _current_prompt: Dictionary = {}
var _idle_actions_by_hand: Dictionary = {}
var _idle_actions_by_zone: Dictionary = {}
var _phase_transition_actions: Dictionary = {} # "Battle" | "Main2" | "End" -> action_index
var _multi_selected_indices: Array[int] = []
var _chain_mode: String = "auto"
var _is_peeking_board: bool = false

# 演出队列与节奏状态（彻底解决瞬间闪过看不清的问题！）
var _event_queue: Array[Dictionary] = []
var _step_wait_remaining: float = 0.0
var _is_paused: bool = false
var _speed_mult: float = 1.0
var _displayed_self_lp: float = 8000.0
var _target_self_lp: int = 8000
var _displayed_opp_lp: float = 8000.0
var _target_opp_lp: int = 8000
var _current_turn: int = 1
var _current_phase: String = "Main1"
var _is_self_turn: bool = true
var _cutin_hide_timer: float = 0.0
var _banner_hide_timer: float = 0.0
var _prev_self_hand_codes: Array[int] = []
var _prev_opp_hand_count: int = 0


func _ready() -> void:
	_apply_visual_theme_styles()
	_build_phase_orb_and_modal_nodes()
	_wire_ui_signals()
	_connect_bridge_signals()
	_load_catalog_and_populate_decks()
	call_deferred("_start_selected_duel", false)


func _exit_tree() -> void:
	_disconnect_bridge_signals()


func _process(delta: float) -> void:
	_fps_label.text = str(Engine.get_frames_per_second())

	# LP 数字平滑滚动跳字
	if absf(_displayed_self_lp - float(_target_self_lp)) > 0.5:
		_displayed_self_lp = lerpf(_displayed_self_lp, float(_target_self_lp), minf(1.0, delta * 9.5))
		_self_lp_value_label.text = "%d" % roundi(_displayed_self_lp)
	else:
		_displayed_self_lp = float(_target_self_lp)
		_self_lp_value_label.text = "%d" % _target_self_lp

	if absf(_displayed_opp_lp - float(_target_opp_lp)) > 0.5:
		_displayed_opp_lp = lerpf(_displayed_opp_lp, float(_target_opp_lp), minf(1.0, delta * 9.5))
		_opp_lp_value_label.text = "%d" % roundi(_displayed_opp_lp)
	else:
		_displayed_opp_lp = float(_target_opp_lp)
		_opp_lp_value_label.text = "%d" % _target_opp_lp

	if _cutin_hide_timer > 0.0:
		_cutin_hide_timer -= delta
		if _cutin_hide_timer <= 0.0 and is_instance_valid(_cutin_panel):
			_cutin_panel.visible = false

	if _banner_hide_timer > 0.0:
		_banner_hide_timer -= delta
		if _banner_hide_timer <= 0.0 and is_instance_valid(_step_banner_panel):
			_step_banner_panel.visible = false

	# 顺序消费演出队列（支持 ⏸ 暂停阅读与 ⏩ 二倍速）
	if not _is_paused:
		if _step_wait_remaining > 0.0:
			_step_wait_remaining -= delta * _speed_mult
		while _step_wait_remaining <= 0.0 and not _event_queue.is_empty():
			var item: Dictionary = _event_queue.pop_front()
			_step_wait_remaining = _execute_queued_item(item)


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT:
		_context_popup.visible = false
		if _phase_select_modal.visible:
			_close_phase_modal()


# ---------------- 1. 样式装配与阶段晶球/六圆节点构建 ----------------

func _apply_visual_theme_styles() -> void:
	_self_avatar_slot.add_child(DuelUiFactory.HexAvatarBadge.new(true))
	_opp_avatar_slot.add_child(DuelUiFactory.HexAvatarBadge.new(false))
	_self_banner_panel.add_theme_stylebox_override("panel", DuelUiFactory.make_lp_banner_style(true))
	_opp_banner_panel.add_theme_stylebox_override("panel", DuelUiFactory.make_lp_banner_style(false))

	# 右下角半透明胶囊播放框 + 四枚圆形发光按钮
	var pill_sb := DuelUiFactory.make_glass_panel(Color(0.86, 0.90, 0.95, 0.36), Color(0.95, 0.98, 1.0, 0.55), 22, 1, 10, 5)
	_playback_pill_panel.add_theme_stylebox_override("panel", pill_sb)
	DuelUiFactory.style_round_icon_button(_pause_btn, 36.0, Color(0.75, 0.82, 0.90), Color(0.14, 0.17, 0.22, 0.88))
	DuelUiFactory.style_round_icon_button(_speed_btn, 36.0, Color(0.75, 0.82, 0.90), Color(0.14, 0.17, 0.22, 0.88))

	DuelUiFactory.style_round_icon_button(_chain_mode_btn, 52.0, DuelUiFactory.COL_CYAN)
	DuelUiFactory.style_round_icon_button(_log_toggle_btn, 52.0, DuelUiFactory.COL_CYAN)
	DuelUiFactory.style_round_icon_button(_info_toggle_btn, 52.0, DuelUiFactory.COL_CYAN)
	DuelUiFactory.style_round_icon_button(_menu_toggle_btn, 52.0, DuelUiFactory.COL_CYAN)

	# 右侧战报抽屉、左侧检视抽屉与浮窗
	_right_log_drawer.add_theme_stylebox_override(
		"panel",
		DuelUiFactory.make_glass_panel(Color(0.02, 0.03, 0.06, 0.91), Color(0.72, 0.80, 0.90, 0.78), 2, 2, 4, 4)
	)
	_left_inspector_drawer.add_theme_stylebox_override(
		"panel",
		DuelUiFactory.make_glass_panel(Color(0.025, 0.04, 0.08, 0.93), Color(0.42, 0.72, 0.96, 0.78), 6, 2, 12, 10)
	)
	_cutin_panel.add_theme_stylebox_override(
		"panel",
		DuelUiFactory.make_glass_panel(Color(0.08, 0.04, 0.12, 0.92), Color(0.96, 0.52, 0.78, 0.85), 8, 2, 12, 8)
	)
	_step_banner_panel.add_theme_stylebox_override(
		"panel",
		DuelUiFactory.make_glass_panel(Color(0.02, 0.06, 0.12, 0.88), DuelUiFactory.COL_CYAN, 6, 2, 20, 8)
	)
	_context_popup.add_theme_stylebox_override(
		"panel",
		DuelUiFactory.make_glass_panel(Color(0.03, 0.05, 0.10, 0.95), DuelUiFactory.COL_GOLD, 6, 2, 10, 8)
	)

	# 阶段选择模态窗与通用决策模态窗（对齐 Screenshot 2 深青扫描线底板 + 银白折角框）
	var modal_sb := DuelUiFactory.make_glass_panel(DuelUiFactory.COL_BG_MODAL, Color(0.76, 0.84, 0.94, 0.85), 4, 2, 24, 18)
	_phase_select_modal.add_theme_stylebox_override("panel", modal_sb)
	_modal_card.add_theme_stylebox_override("panel", modal_sb)
	_settings_modal.add_theme_stylebox_override("panel", modal_sb)

	var hdr_sb := DuelUiFactory.make_glass_panel(Color(0.01, 0.015, 0.025, 0.96), Color(0.32, 0.45, 0.62, 0.45), 2, 1, 12, 6)
	_phase_header_bar.add_theme_stylebox_override("panel", hdr_sb)
	_modal_header_bar.add_theme_stylebox_override("panel", hdr_sb)

	DuelUiFactory.style_cancel_bevel_button(_phase_cancel_btn)
	DuelUiFactory.style_cancel_bevel_button(_modal_cancel_btn)
	DuelUiFactory.style_button(_modal_confirm_btn, DuelUiFactory.COL_LIME)
	DuelUiFactory.style_button(_peek_board_btn, DuelUiFactory.COL_CYAN)
	DuelUiFactory.style_button(_close_inspect_btn, DuelUiFactory.COL_SILVER)
	DuelUiFactory.style_button(_new_duel_btn, DuelUiFactory.COL_CYAN)
	DuelUiFactory.style_button(_spectate_btn, DuelUiFactory.COL_GOLD)
	DuelUiFactory.style_button(_auto_step_btn, DuelUiFactory.COL_LIME)
	DuelUiFactory.style_button(_surrender_btn, DuelUiFactory.COL_CRIMSON)
	DuelUiFactory.style_cancel_bevel_button(_close_settings_btn)


func _build_phase_orb_and_modal_nodes() -> void:
	_phase_orb_btn = DuelUiFactory.PhaseOrbButton.new()
	_phase_orb_btn.pressed.connect(_open_phase_modal)
	_phase_orb_slot.add_child(_phase_orb_btn)

	for i in range(PHASE_ORDER.size()):
		var pid: String = PHASE_ORDER[i]
		var pbtn := DuelUiFactory.PhaseNodeButton.new(pid)
		pbtn.pressed.connect(func() -> void: _on_phase_node_clicked(pid))
		_phase_nodes_row.add_child(pbtn)
		_phase_node_buttons[pid] = pbtn

		if i < PHASE_ORDER.size() - 1:
			var dash := Label.new()
			dash.text = "—"
			dash.add_theme_color_override("font_color", Color(0.52, 0.60, 0.70, 0.75))
			dash.add_theme_font_size_override("font_size", 18)
			_phase_nodes_row.add_child(dash)


func _wire_ui_signals() -> void:
	_pause_btn.pressed.connect(_toggle_pause)
	_speed_btn.pressed.connect(_cycle_speed)
	_chain_mode_btn.pressed.connect(_cycle_chain_mode)
	_log_toggle_btn.pressed.connect(_toggle_right_log_drawer)
	_info_toggle_btn.pressed.connect(_toggle_left_inspector)
	_close_inspect_btn.pressed.connect(func() -> void: _left_inspector_drawer.visible = false)
	_menu_toggle_btn.pressed.connect(func() -> void: _set_settings_modal_open(not _settings_modal.visible))
	_close_settings_btn.pressed.connect(func() -> void: _set_settings_modal_open(false))

	_phase_cancel_btn.pressed.connect(_close_phase_modal)
	_phase_select_backdrop.gui_input.connect(func(ev: InputEvent) -> void:
		if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
			_close_phase_modal()
	)
	_settings_backdrop.gui_input.connect(func(ev: InputEvent) -> void:
		if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
			_set_settings_modal_open(false)
	)

	_new_duel_btn.pressed.connect(func() -> void:
		_set_settings_modal_open(false)
		_start_selected_duel(false)
	)
	_spectate_btn.pressed.connect(func() -> void:
		_set_settings_modal_open(false)
		_start_selected_duel(true)
	)
	_auto_step_btn.pressed.connect(func() -> void:
		_set_settings_modal_open(false)
		BackendBridge.auto_step_duel()
	)
	_surrender_btn.pressed.connect(func() -> void:
		_set_settings_modal_open(false)
		BackendBridge.surrender_duel()
	)

	_hand_fan.hand_card_hovered.connect(_show_card_in_inspector)
	_hand_fan.hand_card_clicked.connect(_on_hand_card_clicked)
	_board_3d.zone_hovered.connect(_show_card_in_inspector)
	_board_3d.zone_clicked.connect(_on_board_zone_clicked)

	_peek_board_btn.pressed.connect(_toggle_peek_board)
	_modal_confirm_btn.pressed.connect(_submit_multi_select_modal)
	_modal_cancel_btn.pressed.connect(_cancel_current_modal)


func _connect_bridge_signals() -> void:
	if BackendBridge == null:
		return
	BackendBridge.DuelPresentationEmitted.connect(_on_duel_presentation_emitted)
	BackendBridge.DuelPromptRequested.connect(_on_duel_prompt_requested)
	BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)


func _disconnect_bridge_signals() -> void:
	if BackendBridge == null:
		return
	if BackendBridge.DuelPresentationEmitted.is_connected(_on_duel_presentation_emitted):
		BackendBridge.DuelPresentationEmitted.disconnect(_on_duel_presentation_emitted)
	if BackendBridge.DuelPromptRequested.is_connected(_on_duel_prompt_requested):
		BackendBridge.DuelPromptRequested.disconnect(_on_duel_prompt_requested)
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)


func _load_catalog_and_populate_decks() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var has_ext := bool(cat.get("has_external_data", false))
	var root_path := String(cat.get("mounted_root", ""))
	var total_cards := int(cat.get("total_card_count", 0))
	var favor := int(cat.get("aria_favor", 50))

	if has_ext:
		_mount_status_label.text = "外部卡库已挂载: %s (%d 张卡)" % [root_path, total_cards]
	else:
		_mount_status_label.text = "原创星光卡包模式 (%d 张卡 · 零第三方版权资产)" % total_cards
	_favor_badge_label.text = "♥%d" % favor

	_player_decks = cat.get("player_decks", [])
	_bot_decks = cat.get("bot_decks", [])

	_player_deck_opt.clear()
	for i in range(_player_decks.size()):
		var d: Dictionary = _player_decks[i]
		_player_deck_opt.add_item(String(d.get("name", "Deck")), i)

	_bot_deck_opt.clear()
	for i in range(_bot_decks.size()):
		var d: Dictionary = _bot_decks[i]
		_bot_deck_opt.add_item(String(d.get("name", "AI Deck")), i)
		if _bot_deck_opt.selected == 0 and String(d.get("source", "")) == "external_ai":
			_bot_deck_opt.select(i)


func _start_selected_duel(spectate: bool) -> void:
	_event_queue.clear()
	_step_wait_remaining = 0.0
	_prev_self_hand_codes.clear()
	_prev_opp_hand_count = 0
	_clear_prompt_ui()
	_clear_log_entries()

	var p_name := "艾莉娅 (AI)" if spectate else "Duelist"
	var o_name := "试作型决斗机 · 雷欧"
	_self_name_label.text = p_name
	_opp_name_label.text = o_name
	_target_self_lp = 8000
	_displayed_self_lp = 8000.0
	_target_opp_lp = 8000
	_displayed_opp_lp = 8000.0

	var p_id := ""
	if _player_deck_opt.selected >= 0 and _player_deck_opt.selected < _player_decks.size():
		p_id = String(_player_decks[_player_deck_opt.selected].get("id", ""))

	var b_id := ""
	if _bot_deck_opt.selected >= 0 and _bot_deck_opt.selected < _bot_decks.size():
		b_id = String(_bot_decks[_bot_deck_opt.selected].get("id", ""))

	BackendBridge.start_duel({
		"player_name": p_name,
		"player_deck_id": p_id,
		"bot_deck_id": b_id,
		"opponent_name": o_name,
		"chain_mode": _chain_mode,
		"spectate": spectate,
	})


# ---------------- 2. 顺序演出队列：让每一步召唤、连锁、攻击、抽卡、扣血都有清晰节奏 ----------------

func _on_duel_presentation_emitted(seq_id: int, event_type: String, payload: Dictionary) -> void:
	_event_queue.append({
		"kind": "presentation",
		"seq_id": seq_id,
		"event_type": event_type,
		"payload": payload,
	})


func _on_duel_prompt_requested(prompt_id: int, prompt_type: String, payload: Dictionary) -> void:
	# 询问进入同一顺序队列，确保前置召唤/发动动画全部播完后再亮起按钮或弹窗！
	_event_queue.append({
		"kind": "prompt",
		"prompt_id": prompt_id,
		"prompt_type": prompt_type,
		"payload": payload,
	})


func _execute_queued_item(item: Dictionary) -> float:
	var kind := String(item.get("kind", ""))
	if kind == "prompt":
		_present_prompt_now(String(item.get("prompt_type", "")), item.get("payload", {}))
		return 0.0

	var seq_id := int(item.get("seq_id", 0))
	var ev_type := String(item.get("event_type", ""))
	var payload: Dictionary = item.get("payload", {})
	var wait_sec := 0.0

	match ev_type:
		"duel_step":
			wait_sec = _play_duel_step_animation(payload)
		"board_updated":
			wait_sec = _apply_board_state(payload)
		"era_duel_cutin":
			_show_era_cutin(payload)
			wait_sec = 0.42
		"duel_ended":
			_on_duel_ended(payload)
			wait_sec = 0.50

	BackendBridge.ack_duel_presentation(seq_id)
	return wait_sec


func _play_duel_step_animation(step: Dictionary) -> float:
	var skind := String(step.get("step_kind", ""))
	var side := String(step.get("side", "self"))
	var dur_sec := clampf(float(step.get("duration_ms", 420)) / 1000.0, 0.16, 0.95)

	match skind:
		"turn_start":
			_current_turn = maxi(1, int(step.get("turn_count", 1)))
			_is_self_turn = (side == "self")
			_current_phase = "Draw"
			_refresh_phase_orb()
			var side_cn := "我方回合" if _is_self_turn else "对手回合"
			_flash_step_banner("TURN %d  —  %s" % [_current_turn, side_cn], 1.1)
			return dur_sec

		"phase_change":
			_current_phase = String(step.get("phase", _current_phase))
			_is_self_turn = (side == "self")
			_refresh_phase_orb()
			_flash_step_banner("Turn %d · %s" % [_current_turn, _current_phase], 0.65)
			return dur_sec

		"summon":
			var zkey := String(step.get("zone_key", ""))
			var stype := String(step.get("summon_type", "normal"))
			var card: Dictionary = step.get("card", {})
			var cname := String(card.get("name", "怪兽"))
			_board_3d.play_summon_vfx(zkey, stype == "special")
			var verb := "✦ 特殊召唤" if stype == "special" else ("↻ 反转召唤" if stype == "flip" else "★ 通常召唤")
			_flash_step_banner("%s：%s" % [verb, cname], 0.85)
			_append_card_log_entry(side, card, verb, zkey)
			return dur_sec

		"chain_activate":
			var card: Dictionary = step.get("card", {})
			var cname := String(card.get("name", "卡片"))
			var hint := String(step.get("effect_hint", ""))
			var act_txt := "发动效果" if hint == "" else ("发动: " + hint)
			_flash_step_banner("⚡ %s" % cname, 0.80)
			_append_card_log_entry(side, card, act_txt, "")
			return dur_sec

		"attack":
			var atk_zone := String(step.get("attacker_zone", ""))
			var is_direct := bool(step.get("is_direct", false))
			_board_3d.play_attack_vfx(atk_zone, side, is_direct)
			var atk_txt := "⚔ 直接攻击！" if is_direct else "⚔ 宣言攻击"
			_flash_step_banner(atk_txt, 0.72)
			_append_card_log_entry(side, {}, atk_txt, atk_zone)
			return dur_sec

		"lp_change":
			var lp_kind := String(step.get("lp_kind", "damage"))
			var amt := int(step.get("amount", 0))
			_target_self_lp = maxi(0, int(step.get("self_lp", _target_self_lp)))
			_target_opp_lp = maxi(0, int(step.get("oppo_lp", _target_opp_lp)))
			_show_lp_delta_popup(side == "self", amt, lp_kind == "recover")
			if lp_kind != "recover" and amt >= 500:
				_board_3d.add_camera_trauma(clampf(float(amt) / 3000.0, 0.25, 0.85))
			var prefix := "+" if lp_kind == "recover" else "-"
			var reason := "回复 LP" if lp_kind == "recover" else ("支付 LP" if lp_kind == "cost" else "战斗/效果伤害")
			_append_card_log_entry(side, {}, "%s %s%d" % [reason, prefix, amt], "")
			return dur_sec

	return 0.20


func _apply_board_state(snap: Dictionary) -> float:
	_latest_snapshot = snap
	_board_3d.apply_board_snapshot(snap)

	var self_side: Dictionary = snap.get("self", {})
	var opp_side: Dictionary = snap.get("opponent", {})

	_target_self_lp = maxi(0, int(self_side.get("lp", 8000)))
	_target_opp_lp = maxi(0, int(opp_side.get("lp", 8000)))

	var turn_cnt := int(snap.get("turn_count", 0))
	if turn_cnt > 0:
		_current_turn = turn_cnt
	var phase := String(snap.get("phase", ""))
	if phase != "" and phase != "Lobby":
		_current_phase = phase
	var owner := String(snap.get("turn_owner", ""))
	if owner != "":
		_is_self_turn = (owner == "self")
	_refresh_phase_orb()

	_favor_badge_label.text = "♥%d" % int(snap.get("aria_favor", 50))

	# 检测我方新抽上手的卡与对手抽卡，生成类似 Screenshot 3 的卡片抽卡记录条目！
	var hand_cards: Array = self_side.get("hand", [])
	_record_hand_draw_logs(hand_cards, int(opp_side.get("hand_count", 0)))
	_hand_fan.rebuild_hand(hand_cards)

	var ptype := String(_current_prompt.get("prompt_type", ""))
	if ptype == "select_idle_cmd" or ptype == "select_battle_cmd":
		_present_idle_or_battle_prompt(_current_prompt)

	return 0.14


func _record_hand_draw_logs(self_hand: Array, opp_hand_cnt: int) -> void:
	var new_codes: Array[int] = []
	for item in self_hand:
		if item is Dictionary:
			new_codes.append(int(item.get("code", 0)))

	if new_codes.size() > _prev_self_hand_codes.size():
		for idx in range(_prev_self_hand_codes.size(), new_codes.size()):
			var cdict: Dictionary = self_hand[idx] if idx < self_hand.size() and self_hand[idx] is Dictionary else {}
			_append_card_log_entry("self", cdict, "抽卡", "")
	_prev_self_hand_codes = new_codes

	if opp_hand_cnt > _prev_opp_hand_count:
		var drawn := opp_hand_cnt - _prev_opp_hand_count
		var summary := ("抽卡 x %d" % drawn) if drawn > 1 else "抽卡"
		_append_card_log_entry("oppo", {"code": 0, "is_hidden": true, "name": ""}, summary, "")
	_prev_opp_hand_count = opp_hand_cnt


# ---------------- 3. 阶段跳转模态窗 (Screenshot 2) 与右侧记录抽屉 (Screenshot 3) ----------------

func _refresh_phase_orb() -> void:
	if is_instance_valid(_phase_orb_btn):
		_phase_orb_btn.set_orb_state(
			_current_turn,
			_current_phase,
			_is_self_turn,
			not _phase_transition_actions.is_empty()
		)


func _open_phase_modal() -> void:
	_context_popup.visible = false
	for pid in PHASE_ORDER:
		var pbtn: DuelUiFactory.PhaseNodeButton = _phase_node_buttons[pid]
		if pid == _current_phase:
			pbtn.set_phase_state(1) # 荧光黄绿当前阶段
		elif _phase_transition_actions.has(pid):
			pbtn.set_phase_state(2) # 纯白发光可跳转目标阶段
		else:
			pbtn.set_phase_state(0) # 灰暗不可选阶段

	_phase_select_backdrop.visible = true
	_phase_select_modal.visible = true
	_phase_select_modal.scale = Vector2(0.94, 0.94)
	var tw := create_tween()
	tw.tween_property(_phase_select_modal, "scale", Vector2.ONE, 0.16).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)


func _close_phase_modal() -> void:
	_phase_select_backdrop.visible = false
	_phase_select_modal.visible = false


func _on_phase_node_clicked(target_phase: String) -> void:
	if not _phase_transition_actions.has(target_phase):
		return
	var act_idx := int(_phase_transition_actions[target_phase])
	var prompt_id := int(_current_prompt.get("prompt_id", 0))
	_close_phase_modal()
	_submit_single_action(prompt_id, act_idx)


func _toggle_right_log_drawer() -> void:
	var open_now := not _right_log_drawer.visible
	_right_log_drawer.visible = open_now
	# 对齐 Screenshot 1 vs Screenshot 3：展开时按钮图标变为向右收起箭头 ▶，关闭时恢复列表 ≡！
	_log_toggle_btn.text = "▶" if open_now else "≡"


func _toggle_left_inspector() -> void:
	_left_inspector_drawer.visible = not _left_inspector_drawer.visible


func _set_settings_modal_open(open_now: bool) -> void:
	_settings_backdrop.visible = open_now
	_settings_modal.visible = open_now


func _toggle_pause() -> void:
	_is_paused = not _is_paused
	_pause_btn.text = "▶" if _is_paused else "⏸"
	DuelUiFactory.style_round_icon_button(
		_pause_btn,
		36.0,
		DuelUiFactory.COL_LIME if _is_paused else Color(0.75, 0.82, 0.90),
		Color(0.14, 0.17, 0.22, 0.92)
	)


func _cycle_speed() -> void:
	if _speed_mult < 1.5:
		_speed_mult = 2.2
		_speed_btn.text = "2x"
		DuelUiFactory.style_round_icon_button(_speed_btn, 36.0, DuelUiFactory.COL_LIME, Color(0.14, 0.20, 0.14, 0.92))
	else:
		_speed_mult = 1.0
		_speed_btn.text = "⏩"
		DuelUiFactory.style_round_icon_button(_speed_btn, 36.0, Color(0.75, 0.82, 0.90), Color(0.14, 0.17, 0.22, 0.88))


# ---------------- 4. 询问路由与上下文动作菜单 ----------------

func _present_prompt_now(prompt_type: String, payload: Dictionary) -> void:
	_current_prompt = payload
	_context_popup.visible = false
	_is_peeking_board = false
	_peek_board_btn.visible = false
	_close_phase_modal()

	if prompt_type == "select_idle_cmd" or prompt_type == "select_battle_cmd":
		_modal_backdrop.visible = false
		_modal_card.visible = false
		_present_idle_or_battle_prompt(payload)
	else:
		_phase_transition_actions.clear()
		_refresh_phase_orb()
		_hand_fan.set_actionable_hand_sequences({})
		_board_3d.set_zone_highlights({})
		_present_modal_prompt(payload)


func _present_idle_or_battle_prompt(prompt: Dictionary) -> void:
	_idle_actions_by_hand.clear()
	_idle_actions_by_zone.clear()
	_phase_transition_actions.clear()

	var hand_hl := {}
	var zone_hl := {}
	var choices: Array = prompt.get("choices", [])

	for item in choices:
		if not (item is Dictionary):
			continue
		var c: Dictionary = item
		var kind := String(c.get("kind", ""))
		var zone_raw := String(c.get("zone", ""))
		var act_idx := int(c.get("action_index", 0))

		# 阶段切换绑定到中右部圆形 Phase Orb 与六圆阶段弹窗！
		if kind == "to_battle_phase":
			_phase_transition_actions["Battle"] = act_idx
			continue
		if kind == "to_m2":
			_phase_transition_actions["Main2"] = act_idx
			continue
		if kind == "to_end_phase":
			_phase_transition_actions["End"] = act_idx
			continue

		if zone_raw.begins_with("Hand["):
			var seq := _extract_bracket_index(zone_raw)
			if not _idle_actions_by_hand.has(seq):
				_idle_actions_by_hand[seq] = []
			_idle_actions_by_hand[seq].append(c)
			hand_hl[seq] = "activate" if kind == "activate" else "summon"
		elif zone_raw.begins_with("MonsterZone["):
			var seq := _extract_bracket_index(zone_raw)
			var zk := ("self:M%d" % (seq + 1)) if seq <= 4 else ("shared:EMZ_L" if seq == 5 else "shared:EMZ_R")
			if not _idle_actions_by_zone.has(zk):
				_idle_actions_by_zone[zk] = []
			_idle_actions_by_zone[zk].append(c)
			zone_hl[zk] = "attack" if kind == "attack" else "action"
		elif zone_raw.begins_with("SpellZone["):
			var seq := _extract_bracket_index(zone_raw)
			var zk := "self:F" if seq == 5 else ("self:S%d" % (seq + 1))
			if not _idle_actions_by_zone.has(zk):
				_idle_actions_by_zone[zk] = []
			_idle_actions_by_zone[zk].append(c)
			zone_hl[zk] = "action"
		else:
			var pile_zk := "self:EX"
			if zone_raw.begins_with("Grave"):
				pile_zk = "self:GY"
			elif zone_raw.begins_with("Removed"):
				pile_zk = "self:BAN"
			if not _idle_actions_by_zone.has(pile_zk):
				_idle_actions_by_zone[pile_zk] = []
			_idle_actions_by_zone[pile_zk].append(c)
			zone_hl[pile_zk] = "select"

	_refresh_phase_orb()
	_hand_fan.set_actionable_hand_sequences(hand_hl)
	_board_3d.set_zone_highlights(zone_hl)


func _present_modal_prompt(prompt: Dictionary) -> void:
	_multi_selected_indices.clear()
	for ch in _modal_choices_grid.get_children():
		ch.queue_free()

	var prompt_id := int(prompt.get("prompt_id", 0))
	var ptype := String(prompt.get("prompt_type", ""))
	var hint := String(prompt.get("hint_text", "请做出选择"))
	var supports_multi := bool(prompt.get("supports_multi_select", false))
	var min_sel := int(prompt.get("min_select", 1))
	var max_sel := int(prompt.get("max_select", 1))
	var choices: Array = prompt.get("choices", [])

	_modal_title.text = hint
	_modal_sub.text = ("请选择 %d ~ %d 项后点击【确认选择】" % [min_sel, max_sel]) if supports_multi else "点击任一选项立即确认"
	_modal_choices_grid.columns = 2 if choices.size() <= 4 else 3

	var cancel_action_idx := -999
	for item in choices:
		if not (item is Dictionary):
			continue
		var c: Dictionary = item
		var act_idx := int(c.get("action_index", 0))
		var kind := String(c.get("kind", ""))
		var label_txt := String(c.get("label", ""))
		var code := int(c.get("card_code", 0))
		var art_path := String(c.get("art_path", ""))

		if kind in ["pass_chain", "cancel", "no"] and cancel_action_idx == -999:
			cancel_action_idx = act_idx

		var btn := _build_modal_choice_card(act_idx, label_txt, code, art_path, supports_multi, prompt_id)
		_modal_choices_grid.add_child(btn)

	_modal_confirm_btn.visible = supports_multi
	_modal_confirm_btn.disabled = supports_multi and (min_sel > 0)
	_modal_cancel_btn.visible = (cancel_action_idx != -999)
	_modal_cancel_btn.set_meta("cancel_idx", cancel_action_idx)
	_modal_cancel_btn.set_meta("prompt_id", prompt_id)

	_modal_backdrop.visible = true
	_modal_card.visible = true
	_peek_board_btn.visible = (ptype != "select_rps" and ptype != "select_tp")
	_peek_board_btn.text = "👁 查看场地"


func _build_modal_choice_card(act_idx: int, label_txt: String, code: int, art_path: String, is_multi: bool, prompt_id: int) -> Button:
	var btn := Button.new()
	btn.custom_minimum_size = Vector2(260, 74)
	btn.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	btn.alignment = HORIZONTAL_ALIGNMENT_LEFT
	btn.text = label_txt
	DuelUiFactory.style_button(btn, DuelUiFactory.COL_CYAN)

	if code > 0:
		var detail: Dictionary = BackendBridge.get_card_detail(code)
		var ctype := int(detail.get("type", 0))
		var attr := int(detail.get("attribute", 0))
		btn.icon = CardTextureCache.get_card_art(code, art_path, ctype, attr)
		btn.expand_icon = true
		btn.mouse_entered.connect(func() -> void: _show_card_in_inspector(detail))

	if is_multi:
		btn.toggle_mode = true
		btn.toggled.connect(func(pressed: bool) -> void:
			var max_sel := int(_current_prompt.get("max_select", 1))
			var min_sel := int(_current_prompt.get("min_select", 1))
			if pressed:
				if not _multi_selected_indices.has(act_idx):
					_multi_selected_indices.append(act_idx)
				if _multi_selected_indices.size() > max_sel:
					btn.set_pressed_no_signal(false)
					_multi_selected_indices.erase(act_idx)
			else:
				_multi_selected_indices.erase(act_idx)
			_modal_confirm_btn.disabled = (_multi_selected_indices.size() < min_sel or _multi_selected_indices.size() > max_sel)
			_modal_sub.text = "已选 %d / %d~%d 项" % [_multi_selected_indices.size(), min_sel, max_sel]
		)
	else:
		btn.pressed.connect(func() -> void: _submit_single_action(prompt_id, act_idx))
	return btn


# ---------------- 5. 交互回调、LP 飘字、口上与记录抽屉写入 ----------------

func _on_hand_card_clicked(hand_seq: int, card_data: Dictionary, global_anchor: Vector2) -> void:
	_show_card_in_inspector(card_data)
	if not _idle_actions_by_hand.has(hand_seq):
		_context_popup.visible = false
		return
	var acts: Array = _idle_actions_by_hand[hand_seq]
	_open_context_menu(String(card_data.get("name", "手牌操作")), acts, global_anchor)


func _on_board_zone_clicked(zone_key: String, card_data: Dictionary) -> void:
	if not card_data.is_empty():
		_show_card_in_inspector(card_data)

	if zone_key.ends_with(":GY") or zone_key.ends_with(":BAN") or zone_key.ends_with(":EX"):
		_populate_pile_browser(zone_key)
		_left_inspector_drawer.visible = true

	if _idle_actions_by_zone.has(zone_key):
		var acts: Array = _idle_actions_by_zone[zone_key]
		var mouse_pos := get_viewport().get_mouse_position()
		_open_context_menu(zone_key, acts, mouse_pos - Vector2(0, 24))
	else:
		_context_popup.visible = false


func _open_context_menu(title_str: String, actions: Array, anchor_pos: Vector2) -> void:
	for ch in _context_btn_box.get_children():
		ch.queue_free()

	_context_title.text = title_str
	var prompt_id := int(_current_prompt.get("prompt_id", 0))
	for item in actions:
		var c: Dictionary = item
		var b := Button.new()
		b.custom_minimum_size = Vector2(210, 36)
		b.text = _short_action_verb(String(c.get("kind", "")), String(c.get("label", "")))
		DuelUiFactory.style_button(b, DuelUiFactory.COL_GOLD if String(c.get("kind", "")) == "activate" else DuelUiFactory.COL_CYAN)
		var act_idx := int(c.get("action_index", 0))
		b.pressed.connect(func() -> void:
			_context_popup.visible = false
			_submit_single_action(prompt_id, act_idx)
		)
		_context_btn_box.add_child(b)

	var vp_size := get_viewport().get_visible_rect().size
	var px := clampf(anchor_pos.x - 110.0, 24.0, vp_size.x - 340.0)
	var py := clampf(anchor_pos.y - float(actions.size()) * 42.0 - 40.0, 60.0, vp_size.y - 250.0)
	_context_popup.position = Vector2(px, py)
	_context_popup.visible = true


func _toggle_peek_board() -> void:
	_is_peeking_board = not _is_peeking_board
	_modal_backdrop.visible = not _is_peeking_board
	_modal_card.visible = not _is_peeking_board
	_peek_board_btn.text = "↩ 返回决策" if _is_peeking_board else "👁 查看场地"


func _submit_single_action(prompt_id: int, action_idx: int) -> void:
	_clear_prompt_ui()
	BackendBridge.submit_duel_response(prompt_id, {"action_index": action_idx})


func _submit_multi_select_modal() -> void:
	var prompt_id := int(_current_prompt.get("prompt_id", 0))
	var picks := _multi_selected_indices.duplicate()
	_clear_prompt_ui()
	BackendBridge.submit_duel_response(prompt_id, {"indices": picks})


func _cancel_current_modal() -> void:
	var cancel_idx := int(_modal_cancel_btn.get_meta("cancel_idx", -999))
	var prompt_id := int(_modal_cancel_btn.get_meta("prompt_id", 0))
	if cancel_idx != -999:
		_submit_single_action(prompt_id, cancel_idx)


func _cycle_chain_mode() -> void:
	match _chain_mode:
		"auto":
			_chain_mode = "on"
			_chain_mode_btn.text = "On"
			DuelUiFactory.style_round_icon_button(_chain_mode_btn, 52.0, DuelUiFactory.COL_LIME)
		"on":
			_chain_mode = "off"
			_chain_mode_btn.text = "Off"
			DuelUiFactory.style_round_icon_button(_chain_mode_btn, 52.0, Color(0.45, 0.50, 0.58))
		_:
			_chain_mode = "auto"
			_chain_mode_btn.text = "Auto"
			DuelUiFactory.style_round_icon_button(_chain_mode_btn, 52.0, DuelUiFactory.COL_CYAN)
	BackendBridge.set_chain_mode(_chain_mode)


func _show_era_cutin(payload: Dictionary) -> void:
	var speaker := String(payload.get("speaker_name", "艾莉娅"))
	var expr := String(payload.get("expression", "normal"))
	var txt := String(payload.get("text", ""))
	var delta_f := int(payload.get("favor_delta", 0))
	var total_f := int(payload.get("aria_favor", 50))

	_favor_badge_label.text = "♥%d" % total_f
	var suffix := (" [+%d]" % delta_f) if delta_f > 0 else ""
	_cutin_speaker.text = "✦ %s (%s)%s" % [speaker, expr, suffix]
	_cutin_text.text = txt
	_cutin_panel.visible = true
	_cutin_hide_timer = 4.5

	_append_card_log_entry("era", {"code": 90000001, "name": speaker}, txt, suffix)


func _on_duel_ended(payload: Dictionary) -> void:
	_clear_prompt_ui()
	var res := String(payload.get("result", "对局结束"))
	var turns := int(payload.get("turn_count", 0))
	_flash_step_banner("对局结算：%s（Turn %d）" % [res, turns], 5.0)
	_append_card_log_entry("self", {}, "=== %s（共 %d 回合）===" % [res, turns], "")


func _on_system_event_emitted(event_type: String, payload: Dictionary) -> void:
	match event_type:
		"duel_session_created":
			_flash_step_banner("%s  VS  %s" % [
				String(payload.get("player_deck", "")),
				String(payload.get("bot_deck", "")),
			], 1.2)
		"duel_action_rejected":
			_flash_step_banner("提示：%s" % String(payload.get("message", "")), 1.6)
		"duel_runtime_error":
			_flash_step_banner("异常：%s" % String(payload.get("message", "")), 2.5)


func _flash_step_banner(text_str: String, duration: float) -> void:
	_step_banner_label.text = text_str
	_step_banner_panel.visible = true
	_banner_hide_timer = duration


func _show_lp_delta_popup(is_self: bool, amount: int, is_recover: bool) -> void:
	var lbl := _self_lp_delta_label if is_self else _opp_lp_delta_label
	lbl.text = ("%s%d" % ["+" if is_recover else "-", amount])
	lbl.add_theme_color_override("font_color", DuelUiFactory.COL_LIME if is_recover else Color(1.0, 0.32, 0.34))
	lbl.visible = true
	lbl.modulate.a = 1.0
	var tw := create_tween()
	tw.tween_interval(0.55)
	tw.tween_property(lbl, "modulate:a", 0.0, 0.35)
	tw.tween_callback(func() -> void: lbl.visible = false)


func _append_card_log_entry(side: String, card_data: Dictionary, action_summary: String, zone_tag: String) -> void:
	var code := int(card_data.get("code", 0))
	var is_hidden := bool(card_data.get("is_hidden", false)) or code <= 0
	var cname := "" if is_hidden else String(card_data.get("name", ""))
	var ctype := int(card_data.get("type", 0))
	var attr := int(card_data.get("attribute", 0))
	var art_path := String(card_data.get("art_path", ""))
	var tex: Texture2D = CardTextureCache.get_sleeve_texture() if is_hidden else CardTextureCache.get_card_art(code, art_path, ctype, attr)

	var inspect_cb := func() -> void:
		if not is_hidden and code > 0:
			_show_card_in_inspector(card_data)
			_left_inspector_drawer.visible = true

	var row := DuelUiFactory.create_log_entry_row(side, cname, action_summary, tex, zone_tag, inspect_cb)
	_log_entry_list.add_child(row)

	# 保持上限避免超长对局堆积过多节点，并自动滚至底部
	if _log_entry_list.get_child_count() > 80:
		var oldest := _log_entry_list.get_child(0)
		oldest.queue_free()

	call_deferred("_scroll_log_to_bottom")


func _scroll_log_to_bottom() -> void:
	if is_instance_valid(_log_scroll):
		var vbar := _log_scroll.get_v_scroll_bar()
		if vbar != null:
			_log_scroll.scroll_vertical = int(vbar.max_value)


func _clear_log_entries() -> void:
	for ch in _log_entry_list.get_children():
		ch.queue_free()


# ---------------- 6. 左侧检视器与墓地/除外列表 ----------------

func _show_card_in_inspector(card_data: Dictionary) -> void:
	if card_data.is_empty():
		return
	var code := int(card_data.get("code", 0))
	var is_hidden := bool(card_data.get("is_hidden", false)) and code <= 0
	if is_hidden:
		_inspect_art.texture = CardTextureCache.get_sleeve_texture()
		_inspect_title.text = "里侧表示卡片"
		_inspect_meta.text = "未公开情报（战争迷雾保护）"
		_inspect_desc.text = "对手里侧盖放或未公开的手牌/场上卡片。"
		return

	var full: Dictionary = card_data
	if not full.has("desc") or String(full.get("desc", "")) == "":
		full = BackendBridge.get_card_detail(code)

	var ctype := int(full.get("type", 0))
	var attr := int(full.get("attribute", 0))
	var art_path := String(full.get("art_path", ""))
	_inspect_art.texture = CardTextureCache.get_card_art(code, art_path, ctype, attr)
	_inspect_title.text = "%s" % String(full.get("name", ""))

	if (ctype & 0x1) != 0:
		_inspect_meta.text = "怪兽 | ★%d | ATK %d / DEF %d" % [
			int(full.get("level", 0)),
			int(full.get("attack", 0)),
			int(full.get("defense", 0)),
		]
	elif (ctype & 0x2) != 0:
		_inspect_meta.text = "魔法卡 (Spell)"
	elif (ctype & 0x4) != 0:
		_inspect_meta.text = "陷阱卡 (Trap)"
	else:
		_inspect_meta.text = "卡片 #%d" % code

	_inspect_desc.text = String(full.get("desc", ""))


func _populate_pile_browser(zone_key: String) -> void:
	for ch in _pile_list_box.get_children():
		ch.queue_free()

	var is_self := zone_key.begins_with("self:")
	var side_dict: Dictionary = _latest_snapshot.get("self" if is_self else "opponent", {})
	var side_label := "我方" if is_self else "对手"
	var list_data: Array = []

	if zone_key.ends_with(":GY"):
		_pile_title_label.text = "%s墓地 (%d)" % [side_label, int(side_dict.get("grave_count", 0))]
		list_data = side_dict.get("graveyard", [])
	elif zone_key.ends_with(":BAN"):
		_pile_title_label.text = "%s除外区 (%d)" % [side_label, int(side_dict.get("banished_count", 0))]
		list_data = side_dict.get("banished", [])
	else:
		_pile_title_label.text = "%s已知额外 (%d)" % [side_label, int(side_dict.get("extra_count", 0))]
		list_data = side_dict.get("known_extra", [])

	for item in list_data:
		if not (item is Dictionary):
			continue
		var c: Dictionary = item
		var b := Button.new()
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		b.text = "• %s" % String(c.get("name", "未知卡"))
		DuelUiFactory.style_button(b, DuelUiFactory.COL_SILVER)
		b.pressed.connect(func() -> void: _show_card_in_inspector(c))
		_pile_list_box.add_child(b)


func _clear_prompt_ui() -> void:
	_current_prompt = {}
	_idle_actions_by_hand.clear()
	_idle_actions_by_zone.clear()
	_phase_transition_actions.clear()
	_context_popup.visible = false
	_modal_backdrop.visible = false
	_modal_card.visible = false
	_peek_board_btn.visible = false
	_close_phase_modal()
	_refresh_phase_orb()
	if is_instance_valid(_hand_fan):
		_hand_fan.set_actionable_hand_sequences({})
	if is_instance_valid(_board_3d):
		_board_3d.set_zone_highlights({})


func _extract_bracket_index(zone_raw: String) -> int:
	var lb := zone_raw.find("[")
	var rb := zone_raw.find("]")
	if lb >= 0 and rb > lb + 1:
		return int(zone_raw.substr(lb + 1, rb - lb - 1))
	return 0


func _short_action_verb(kind: String, full_label: String) -> String:
	match kind:
		"summon": return "★ 通常召唤"
		"spsummon": return "✦ 特殊召唤"
		"set_monster": return "▼ 里侧守备盖放"
		"set_spell": return "▼ 盖放魔陷"
		"repos": return "↻ 改变表示形式"
		"attack": return "⚔ 宣言攻击"
		"activate":
			var dash := full_label.find("—")
			if dash >= 0:
				return "⚡ 发动: " + full_label.substr(dash + 1).strip_edges()
			return "⚡ 发动效果"
		_:
			return full_label
