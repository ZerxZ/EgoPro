extends Control
## EraRpgStage — 星辉城探索与日常交互舞台轻量协调脚本（纯 View 编排 + 输入/音频/切场路由）：
## - 主视觉与交互全部由底层零 GC `ExplorationEgoUiHost`（深黑曜石 + 现代二游星环 SDF 着色器 + 低配降级）承载；
## - 本脚本严禁堆砌原生 Godot `Theme`/`StyleBoxFlat`/`Button` 控件树，仅负责音频、玩家卡店弹窗与 1v1/2v2 决斗往返路由。

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")
const CARD_SHOP_UI_SCRIPT := preload("res://frontend/world/world_card_shop_ui.gd")

@onready var _ui_host: Control = $ExplorationEgoUiHost

var _audio: DuelAudioPlayer = null
var _shop_ui: WorldCardShopUi = null


func _ready() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	_setup_audio(cat)
	_setup_card_shop_overlay()
	_connect_ui_host_signals()

	if not BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)

	# 处理从 1v1 / 2v2 / 迷宫塔决斗舞台返回时的胜负、赌约与搭档好感结算
	var duel_ctx: Dictionary = SceneRouter.consume_world_duel_return()
	if not duel_ctx.is_empty() and _ui_host != null and _ui_host.has_method("apply_duel_return"):
		_ui_host.call(
			"apply_duel_return",
			bool(duel_ctx.get("won", true)),
			bool(duel_ctx.get("is_draw", false)),
			int(duel_ctx.get("turns", 1)),
			String(duel_ctx.get("npc_id", "")),
			String(duel_ctx.get("partner_npc_id", "")),
			bool(duel_ctx.get("is_tag_duel", false)),
			String(duel_ctx.get("incident_id", "")),
			String(duel_ctx.get("shop_customer_id", "")),
			String(duel_ctx.get("wager_kind", "friendly")),
			String(duel_ctx.get("dungeon_node_id", "")),
			int(duel_ctx.get("remaining_lp", 8000))
		)


func _exit_tree() -> void:
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)


func _unhandled_input(event: InputEvent) -> void:
	if _shop_ui != null and _shop_ui.visible and event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_ESCAPE or event.keycode == KEY_K:
			_shop_ui.close_panel()
			get_viewport().set_input_as_handled()


func _setup_audio(cat: Dictionary) -> void:
	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "EraRpgAudio"
	add_child(_audio)
	var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
	var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
	_audio.configure_catalog(sfx_dict, bgm_dict)
	_audio.play_bgm("menu")


func _setup_card_shop_overlay() -> void:
	_shop_ui = CARD_SHOP_UI_SCRIPT.new() as WorldCardShopUi
	_shop_ui.name = "EraRpgCardShopUi"
	_shop_ui.setup(Callable())
	_shop_ui.closed.connect(_on_card_shop_closed)
	_shop_ui.launch_customer_duel.connect(_on_shop_customer_duel_requested)
	_shop_ui.equip_shop_blueprint.connect(func(dist_id: String) -> void:
		if dist_id != "":
			BackendBridge.rpg_travel_to_district(dist_id)
	)
	add_child(_shop_ui)


func _connect_ui_host_signals() -> void:
	if _ui_host == null:
		return
	if _ui_host.has_signal("PlaySfxRequested"):
		_ui_host.connect("PlaySfxRequested", _on_play_sfx_requested)
	if _ui_host.has_signal("OpenCardShopRequested"):
		_ui_host.connect("OpenCardShopRequested", _on_open_card_shop_requested)
	if _ui_host.has_signal("OpenDeckEditorRequested"):
		_ui_host.connect("OpenDeckEditorRequested", _on_open_deck_editor_requested)
	if _ui_host.has_signal("ReturnToLobbyRequested"):
		_ui_host.connect("ReturnToLobbyRequested", _on_return_to_lobby_requested)
	if _ui_host.has_signal("LaunchExplorationDuelRequested"):
		_ui_host.connect("LaunchExplorationDuelRequested", _on_launch_exploration_duel_requested)


func _on_play_sfx_requested(sfx_key: String) -> void:
	if _audio != null and sfx_key != "":
		_audio.play_sfx(sfx_key)


func _on_open_card_shop_requested() -> void:
	if _shop_ui == null:
		return
	if _ui_host != null and _ui_host.has_method("set_input_suspended"):
		_ui_host.call("set_input_suspended", true)
	_shop_ui.open_with_snapshot(BackendBridge.get_card_shop_snapshot())


func _on_card_shop_closed() -> void:
	if _ui_host != null and _ui_host.has_method("set_input_suspended"):
		_ui_host.call("set_input_suspended", false)
		_ui_host.call("refresh_snapshot_from_bridge")


func _on_shop_customer_duel_requested(customer_id: String, customer_name: String) -> void:
	if _shop_ui != null:
		_shop_ui.close_panel()
	if _audio != null:
		_audio.play_sfx("button")
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	SceneRouter.save_world_duel_context("", "", customer_id, "", false)
	SceneRouter.goto_duel({
		"mode_key": "single_1v1",
		"player_deck_id": String(cat.get("selected_player_deck_id", "")),
		"bot_deck_id": "builtin:vanguard_leon",
		"opponent_name": customer_name if customer_name != "" else "星辉卡店访客",
		"start_vn": false,
		"return_to_world": true,
	})


func _on_launch_exploration_duel_requested(
	mode_key: String,
	opponent_name: String,
	bot_deck_id: String,
	partner_deck_id: String,
	opp2_deck_id: String,
	npc_id: String,
	partner_npc_id: String,
	incident_id: String,
	wager_kind: String = "friendly",
	dungeon_node_id: String = ""
) -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var is_tag: bool = mode_key == "tag_2v2"
	SceneRouter.save_world_duel_context(npc_id, incident_id, "", partner_npc_id, is_tag, wager_kind, dungeon_node_id)
	var launch_args: Dictionary = {
		"mode_key": mode_key if mode_key != "" else "single_1v1",
		"player_deck_id": String(cat.get("selected_player_deck_id", "")),
		"bot_deck_id": bot_deck_id if bot_deck_id != "" else "builtin:starlight_aria",
		"opponent_name": opponent_name if opponent_name != "" else "星辉城决斗者",
		"wager_kind": wager_kind if wager_kind != "" else "friendly",
		"dungeon_node_id": dungeon_node_id,
		"start_vn": false,
		"return_to_world": true,
	}
	if is_tag:
		launch_args["partner_deck_id"] = partner_deck_id if partner_deck_id != "" else "builtin:starlight_aria"
		launch_args["opp2_deck_id"] = opp2_deck_id if opp2_deck_id != "" else launch_args["bot_deck_id"]
	SceneRouter.goto_duel(launch_args)


func _on_open_deck_editor_requested() -> void:
	BackendBridge.rpg_save_now()
	SceneRouter.goto_deck_editor()


func _on_return_to_lobby_requested() -> void:
	BackendBridge.rpg_save_now()
	SceneRouter.goto_main_menu(true)


func _on_system_event_emitted(ev_type: String, payload: Dictionary) -> void:
	if ev_type == "card_shop_updated" and _shop_ui != null:
		_shop_ui.update_snapshot(payload)
