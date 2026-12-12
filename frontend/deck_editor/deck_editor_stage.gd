extends Node
## DeckEditorStage — 可独立运行的卡组编辑器舞台场景（用于故事模式跳转构筑或编辑器直启预览，完整同步字号缩放、移动端 DPI 缩放与外部卡库热更新）

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")

@onready var _editor: Control = $UILayer/DeckEditorOverlay
var _audio: DuelAudioPlayer = null
var _return_to_world: bool = false


func _ready() -> void:
	_apply_mobile_content_scale()

	_return_to_world = SceneRouter.consume_deck_editor_return_to_world()
	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "DuelAudioPlayer"
	add_child(_audio)

	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
	var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
	_audio.configure_catalog(sfx_dict, bgm_dict)
	_audio.play_bgm("deck")

	var ui_font_scale: float = float(cat.get("ui_font_scale", 0.0))
	if _editor.has_method("set_ui_font_scale"):
		_editor.call("set_ui_font_scale", ui_font_scale)

	if not BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)

	_editor.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))
	_editor.connect("CloseRequested", Callable(self, "_on_return_to_duel"))
	_editor.connect("StartDuelWithDeckRequested", Callable(self, "_on_start_duel_with_deck"))
	_editor.connect("StartSolitaireHandTestRequested", Callable(self, "_on_start_solitaire"))
	var initial_deck: String = String(BackendBridge.get_active_world_duel_deck_id()) if _return_to_world else String(cat.get("selected_player_deck_id", ""))
	_editor.call("open_editor", initial_deck, _return_to_world)


func _exit_tree() -> void:
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_GO_BACK_REQUEST and _editor != null and _editor.has_method("handle_back_action"):
		_editor.call("handle_back_action")


func _apply_mobile_content_scale() -> void:
	var is_mobile: bool = OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"
	if not is_mobile:
		return
	Engine.max_fps = 60
	var win := get_window()
	if win == null:
		return
	var screen_px: Vector2i = DisplayServer.screen_get_size()
	var dpi: int = DisplayServer.screen_get_dpi()
	var target_scale: float = 1.50
	if dpi > 0 and screen_px.x > 0 and screen_px.y > 0:
		var short_inches: float = float(mini(screen_px.x, screen_px.y)) / float(dpi)
		if short_inches >= 6.2:
			target_scale = 1.05
		elif short_inches >= 4.5:
			target_scale = 1.25
		else:
			target_scale = 1.50
	win.content_scale_factor = target_scale


func _on_system_event_emitted(ev_type: String, _payload: Dictionary) -> void:
	if ev_type == "external_data_changed":
		CardTextureCache.clear_art_cache()
		if _editor != null and _editor.has_method("refresh_after_external_data_change"):
			_editor.call("refresh_after_external_data_change")


func _on_play_sfx(sfx_key: String) -> void:
	if _audio != null:
		_audio.play_sfx(sfx_key)


func _on_return_to_duel() -> void:
	if _return_to_world:
		SceneRouter.goto_world()
	else:
		SceneRouter.goto_main_menu(true)


func _on_start_duel_with_deck(deck_id: String) -> void:
	if deck_id != "":
		BackendBridge.set_selected_player_deck_id(deck_id)
	if _return_to_world and not SceneRouter.resume_duel_invitation.is_empty():
		SceneRouter.goto_world()
		return
	SceneRouter.goto_duel({"player_deck_id": deck_id, "spectate": false, "return_to_world": _return_to_world})


func _on_start_solitaire(no_shuffle: bool, start_hand: int, go_first: bool) -> void:
	_editor.call("park_for_solitaire", _return_to_world)
	SceneRouter.goto_solitaire("", no_shuffle, start_hand, go_first, true, _return_to_world)
