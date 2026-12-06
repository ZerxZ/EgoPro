extends Node
## SceneRouter — 独立场景解耦路由器（Autoload）：
## 负责在 Main 主大厅场景、DuelStage 决斗场景与 DeckEditorStage 之间传递一次性启动参数与会话统计，
## 确保 Main 与 DuelStage 之间零节点嵌套、零脚本耦合。

const MAIN_SCENE_PATH := "res://frontend/main/main.tscn"
const DUEL_SCENE_PATH := "res://frontend/duel/duel_stage.tscn"
const DECK_EDITOR_SCENE_PATH := "res://frontend/deck_editor/deck_editor_stage.tscn"

var _skip_title_next: bool = false
var _reopen_studio_next: bool = false
var _pending_duel_launch: Dictionary = {}

var session_duels_completed: int = 0
var session_practice_runs: int = 0
var session_deck_edits: int = 0


func goto_main_menu(skip_title: bool = true) -> void:
	_skip_title_next = skip_title
	_reopen_studio_next = false
	_pending_duel_launch.clear()
	get_tree().change_scene_to_file(MAIN_SCENE_PATH)


func goto_studio_in_main() -> void:
	_skip_title_next = true
	_reopen_studio_next = true
	_pending_duel_launch.clear()
	get_tree().change_scene_to_file(MAIN_SCENE_PATH)


func consume_reopen_studio() -> bool:
	var v := _reopen_studio_next
	_reopen_studio_next = false
	return v


func goto_duel(params: Dictionary = {}) -> void:
	_pending_duel_launch = params.duplicate(true)
	get_tree().change_scene_to_file(DUEL_SCENE_PATH)


func goto_solitaire(deck_id: String = "", no_shuffle: bool = false, start_hand: int = 5, go_first: bool = true, return_to_main: bool = true) -> void:
	session_practice_runs += 1
	_pending_duel_launch = {
		"solitaire": true,
		"deck_id": deck_id,
		"no_shuffle": no_shuffle,
		"start_hand": clampi(start_hand, 1, 15),
		"go_first": go_first,
		"return_to_main": return_to_main,
	}
	get_tree().change_scene_to_file(DUEL_SCENE_PATH)


func goto_deck_editor() -> void:
	session_deck_edits += 1
	get_tree().change_scene_to_file(DECK_EDITOR_SCENE_PATH)


func consume_skip_title() -> bool:
	var v := _skip_title_next
	_skip_title_next = false
	return v


func consume_pending_duel_launch() -> Dictionary:
	var d := _pending_duel_launch.duplicate(true)
	_pending_duel_launch.clear()
	return d


func record_duel_completed() -> void:
	session_duels_completed += 1


func record_practice_run() -> void:
	session_practice_runs += 1


func record_deck_edit() -> void:
	session_deck_edits += 1
