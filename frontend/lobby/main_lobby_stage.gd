extends Node
## MainLobbyStage — 可独立运行的主大厅舞台场景（用于编辑器独立预览或直启测试）

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")

@onready var _lobby: Control = $UILayer/MainLobbyOverlay
var _audio: DuelAudioPlayer = null


func _ready() -> void:
	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "DuelAudioPlayer"
	add_child(_audio)

	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
	var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
	_audio.configure_catalog(sfx_dict, bgm_dict)
	_audio.play_bgm("menu")

	_lobby.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))
	_lobby.connect("StartDuelFromLobbyRequested", Callable(self, "_on_start_duel"))
	_lobby.connect("OpenDeckEditorRequested", Callable(self, "_on_open_deck_editor"))
	_lobby.connect("OpenSettingsRequested", Callable(self, "_on_open_duel_stage"))
	_lobby.connect("StartSolitairePracticeRequested", Callable(self, "_on_start_solitaire"))
	_lobby.connect("LobbyActionRequested", Callable(self, "_on_lobby_action"))
	_lobby.call("sync_catalog_snapshot", cat)
	_lobby.call("open_lobby", true)


func _on_play_sfx(sfx_key: String) -> void:
	if _audio != null:
		_audio.play_sfx(sfx_key)


func _on_start_duel(mode_key: String, player_deck_id: String, bot_deck_id: String, pt_id: String, b2_id: String, spectate: bool, start_vn: bool) -> void:
	if player_deck_id != "":
		BackendBridge.set_selected_player_deck_id(player_deck_id)
	SceneRouter.goto_duel({
		"mode_key": mode_key,
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"partner_deck_id": pt_id,
		"opp2_deck_id": b2_id,
		"spectate": spectate,
		"start_vn": start_vn,
	})


func _on_open_deck_editor() -> void:
	SceneRouter.goto_deck_editor()


func _on_open_duel_stage() -> void:
	SceneRouter.goto_main_menu(true)


func _on_start_solitaire(deck_id: String) -> void:
	BackendBridge.clear_staged_solitaire_deck()
	if deck_id != "":
		BackendBridge.set_selected_player_deck_id(deck_id)
	SceneRouter.goto_solitaire(deck_id, false, 5, true, true)


func _on_lobby_action(action: String) -> void:
	if action == "open_rpg_world" or action == "open_voxel_world":
		SceneRouter.goto_world()
		return
	if action.begins_with("select_player_deck:"):
		BackendBridge.set_selected_player_deck_id(action.substr("select_player_deck:".length()))
	elif action == "hot_reload_project":
		BackendBridge.reload_external_project()
		_lobby.call("sync_catalog_snapshot", BackendBridge.get_catalog_snapshot())
	elif action == "scan_mobile_ygomobile":
		BackendBridge.scan_or_authorize_mobile_external_data()
		_lobby.call("sync_catalog_snapshot", BackendBridge.get_catalog_snapshot())
