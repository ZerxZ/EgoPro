extends Node
## DeckEditorStage — 可独立运行的卡组编辑器舞台场景（用于编辑器直启预览或独立入口）

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")

@onready var _editor: Control = $UILayer/DeckEditorOverlay
var _audio: DuelAudioPlayer = null


func _ready() -> void:
	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "DuelAudioPlayer"
	add_child(_audio)

	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
	var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
	_audio.configure_catalog(sfx_dict, bgm_dict)
	_audio.play_bgm("deck")

	_editor.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))
	_editor.connect("CloseRequested", Callable(self, "_on_return_to_duel"))
	_editor.connect("StartDuelWithDeckRequested", Callable(self, "_on_start_duel_with_deck"))
	_editor.connect("StartSolitaireHandTestRequested", Callable(self, "_on_start_solitaire"))
	_editor.call("open_editor", String(cat.get("selected_player_deck_id", "")))


func _on_play_sfx(sfx_key: String) -> void:
	if _audio != null:
		_audio.play_sfx(sfx_key)


func _on_return_to_duel() -> void:
	get_tree().change_scene_to_file("res://frontend/duel/duel_stage.tscn")


func _on_start_duel_with_deck(deck_id: String) -> void:
	if deck_id != "":
		BackendBridge.set_selected_player_deck_id(deck_id)
	get_tree().change_scene_to_file("res://frontend/duel/duel_stage.tscn")


func _on_start_solitaire(_no_shuffle: bool, _start_hand: int, _go_first: bool) -> void:
	get_tree().change_scene_to_file("res://frontend/duel/duel_stage.tscn")
