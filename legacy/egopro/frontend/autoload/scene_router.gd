extends Node
## SceneRouter — 独立场景解耦路由器（Autoload）：
## 负责在 Main 主大厅场景、DuelStage 决斗场景与 DeckEditorStage 之间传递一次性启动参数与会话统计，
## 确保 Main 与 DuelStage 之间零节点嵌套、零脚本耦合。

const MAIN_SCENE_PATH := "res://frontend/main/main.tscn"
const DUEL_SCENE_PATH := "res://frontend/duel/duel_stage.tscn"
const DECK_EDITOR_SCENE_PATH := "res://frontend/deck_editor/deck_editor_stage.tscn"
const WORLD_SCENE_PATH := "res://frontend/rpg/era_rpg_stage.tscn"

var _skip_title_next: bool = false
var _reopen_studio_next: bool = false
var _deck_editor_return_to_world: bool = false
var _pending_duel_launch: Dictionary = {}
var _saved_world_zone_id: String = ""
var _saved_world_return_pos: Vector3 = Vector3.ZERO
var _saved_world_duel_npc_id: String = ""
var _saved_world_shop_customer_id: String = ""
var _saved_world_incident_id: String = ""
var _world_duel_ticket := ""
var resume_duel_invitation: Dictionary = {}
var world_progress: Dictionary = {}

var _story_challenges_next := false


func goto_story_challenges() -> void:
	goto_main_menu(true, true)


func consume_story_challenges() -> bool:
	var opening := _story_challenges_next
	_story_challenges_next = false
	return opening


func goto_main_menu(skip_title: bool = true, story_challenges: bool = false) -> void:
	_story_challenges_next = story_challenges
	resume_duel_invitation.clear()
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


func goto_circuit_duel(params: Dictionary) -> void:
	_world_duel_ticket = params.world_duel_ticket
	goto_duel(params)


func goto_duel(params: Dictionary = {}) -> void:
	_pending_duel_launch = params.duplicate(true)
	if bool(params.get("return_to_world", false)) and not _world_duel_ticket.is_empty():
		_pending_duel_launch["world_duel_ticket"] = _world_duel_ticket
	get_tree().change_scene_to_file(DUEL_SCENE_PATH)


func goto_solitaire(deck_id: String = "", no_shuffle: bool = false, start_hand: int = 0, go_first: bool = true, return_to_main: bool = true, return_to_world: bool = false) -> void:
	_pending_duel_launch = {
		"solitaire": true,
		"deck_id": deck_id,
		"no_shuffle": no_shuffle,
		"go_first": go_first,
		"return_to_main": return_to_main,
		"return_to_world": return_to_world,
	}
	if start_hand > 0:
		_pending_duel_launch["start_hand"] = start_hand
	get_tree().change_scene_to_file(DUEL_SCENE_PATH)


func goto_deck_editor(return_to_world: bool = false) -> void:
	_deck_editor_return_to_world = return_to_world
	get_tree().change_scene_to_file(DECK_EDITOR_SCENE_PATH)


func consume_deck_editor_return_to_world() -> bool:
	var v := _deck_editor_return_to_world
	_deck_editor_return_to_world = false
	return v


func goto_world() -> void:
	_deck_editor_return_to_world = false
	_pending_duel_launch.clear()
	get_tree().change_scene_to_file(WORLD_SCENE_PATH)


func save_world_return_position(pos: Vector3, duel_npc_id: String = "", shop_customer_id: String = "", zone_id: String = "") -> void:
	_saved_world_return_pos = pos
	if zone_id != "":
		_saved_world_zone_id = zone_id
	if duel_npc_id != "":
		_saved_world_duel_npc_id = duel_npc_id
	if shop_customer_id != "":
		_saved_world_shop_customer_id = shop_customer_id


func get_saved_world_zone_id() -> String:
	return _saved_world_zone_id


func consume_world_return_position() -> Vector3:
	var p := _saved_world_return_pos
	_saved_world_return_pos = Vector3.ZERO
	return p


func consume_world_duel_npc() -> String:
	var nid := _saved_world_duel_npc_id
	_saved_world_duel_npc_id = ""
	return nid


func consume_world_shop_customer() -> String:
	var cid := _saved_world_shop_customer_id
	_saved_world_shop_customer_id = ""
	return cid


func save_world_incident(incident_id: String) -> void:
	_saved_world_incident_id = incident_id


func consume_world_incident() -> String:
	var iid := _saved_world_incident_id
	_saved_world_incident_id = ""
	return iid


func save_world_duel_context(
	npc_id: String = "",
	incident_id: String = "",
	shop_customer_id: String = "",
	partner_npc_id: String = "",
	is_tag_duel: bool = false,
	wager_kind: String = "friendly",
	dungeon_node_id: String = ""
) -> void:
	_world_duel_ticket = BackendBridge.prepare_world_duel(
		npc_id, partner_npc_id, is_tag_duel, incident_id, shop_customer_id, wager_kind, dungeon_node_id
	)


func consume_world_duel_return() -> Dictionary:
	if _world_duel_ticket.is_empty():
		return {}
	var ticket := _world_duel_ticket
	_world_duel_ticket = ""
	return BackendBridge.consume_world_duel_return(ticket)


func consume_skip_title() -> bool:
	var v := _skip_title_next
	_skip_title_next = false
	return v


func consume_pending_duel_launch() -> Dictionary:
	var d := _pending_duel_launch.duplicate(true)
	_pending_duel_launch.clear()
	return d
