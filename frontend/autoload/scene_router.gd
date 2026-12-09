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
var _saved_world_interaction_mode: int = -1
var _pending_duel_launch: Dictionary = {}
var _saved_world_zone_id: String = "zone_starlight_city"
var _saved_world_return_pos: Vector3 = Vector3.ZERO
var _saved_world_duel_npc_id: String = ""
var _saved_world_duel_partner_id: String = ""
var _saved_world_duel_is_tag: bool = false
var _saved_world_shop_customer_id: String = ""
var _saved_world_incident_id: String = ""
var _saved_world_wager_kind: String = "friendly"
var _saved_world_dungeon_node_id: String = ""
var _pending_world_duel_active: bool = false
var _last_duel_won: bool = true
var _last_duel_draw: bool = false
var _last_duel_turns: int = 1
var _last_duel_remaining_lp: int = 8000
var world_progress: Dictionary = {}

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


func goto_solitaire(deck_id: String = "", no_shuffle: bool = false, start_hand: int = 5, go_first: bool = true, return_to_main: bool = true, return_to_world: bool = false) -> void:
	session_practice_runs += 1
	_pending_duel_launch = {
		"solitaire": true,
		"deck_id": deck_id,
		"no_shuffle": no_shuffle,
		"start_hand": clampi(start_hand, 1, 15),
		"go_first": go_first,
		"return_to_main": return_to_main,
		"return_to_world": return_to_world,
	}
	get_tree().change_scene_to_file(DUEL_SCENE_PATH)


func goto_deck_editor(return_to_world: bool = false) -> void:
	session_deck_edits += 1
	_deck_editor_return_to_world = return_to_world
	get_tree().change_scene_to_file(DECK_EDITOR_SCENE_PATH)


func consume_deck_editor_return_to_world() -> bool:
	var v := _deck_editor_return_to_world
	_deck_editor_return_to_world = false
	return v


func save_world_interaction_mode(mode: int) -> void:
	_saved_world_interaction_mode = clampi(mode, 0, 2)


func consume_world_interaction_mode() -> int:
	var m := _saved_world_interaction_mode
	_saved_world_interaction_mode = -1
	return m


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
	return _saved_world_zone_id if _saved_world_zone_id != "" else "zone_starlight_city"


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
	_saved_world_duel_npc_id = npc_id
	_saved_world_duel_partner_id = partner_npc_id
	_saved_world_duel_is_tag = is_tag_duel
	_saved_world_incident_id = incident_id
	_saved_world_shop_customer_id = shop_customer_id
	_saved_world_wager_kind = wager_kind if wager_kind != "" else "friendly"
	_saved_world_dungeon_node_id = dungeon_node_id
	_pending_world_duel_active = true
	_last_duel_won = false
	_last_duel_draw = false
	_last_duel_turns = 1
	_last_duel_remaining_lp = 8000


func record_last_duel_outcome(won: bool, is_draw: bool, turns: int, remaining_lp: int = 8000) -> void:
	_last_duel_won = won
	_last_duel_draw = is_draw
	_last_duel_turns = maxi(1, turns)
	_last_duel_remaining_lp = maxi(0, remaining_lp)


func cancel_pending_friendly_world_duel() -> void:
	## 若当前世界决斗是纯无赌注友好切磋（无事件、无卡店顾客、无天穹塔节点且 wager_kind == "friendly"），
	## 玩家中途确认「取消切磋并返回」时直接清空挂起结算，避免误判为 1 回合战败或扣除体力/赌注。
	if not _pending_world_duel_active:
		return
	if _saved_world_incident_id == "" and _saved_world_shop_customer_id == "" and _saved_world_dungeon_node_id == "" and (_saved_world_wager_kind == "" or _saved_world_wager_kind == "friendly"):
		_pending_world_duel_active = false
		_saved_world_duel_npc_id = ""
		_saved_world_duel_partner_id = ""
		_saved_world_duel_is_tag = false
		_saved_world_wager_kind = "friendly"


func consume_world_duel_return() -> Dictionary:
	if not _pending_world_duel_active:
		return {}
	_pending_world_duel_active = false
	var out := {
		"won": _last_duel_won,
		"is_draw": _last_duel_draw,
		"turns": _last_duel_turns,
		"remaining_lp": _last_duel_remaining_lp,
		"npc_id": _saved_world_duel_npc_id,
		"partner_npc_id": _saved_world_duel_partner_id,
		"is_tag_duel": _saved_world_duel_is_tag,
		"incident_id": _saved_world_incident_id,
		"shop_customer_id": _saved_world_shop_customer_id,
		"wager_kind": _saved_world_wager_kind,
		"dungeon_node_id": _saved_world_dungeon_node_id,
	}
	_saved_world_duel_npc_id = ""
	_saved_world_duel_partner_id = ""
	_saved_world_duel_is_tag = false
	_saved_world_incident_id = ""
	_saved_world_shop_customer_id = ""
	_saved_world_wager_kind = "friendly"
	_saved_world_dungeon_node_id = ""
	return out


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
