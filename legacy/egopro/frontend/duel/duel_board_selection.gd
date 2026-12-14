extends RefCounted
## 棋盘只保存后端询问对应的候选格、预览选择和按钮可用性。
const NONE := -999
var mode: String
var actions: Dictionary = {}
var cancel_idx: int = NONE
var finish_idx: int = NONE
var picked_zones: Array[String] = []
var selected: Array[int] = []


func reset() -> void:
	mode = ""
	actions.clear()
	picked_zones.clear()
	selected.clear()
	cancel_idx = NONE
	finish_idx = NONE


func undo() -> bool:
	if selected.is_empty():
		return false
	selected.pop_back()
	picked_zones.pop_back()
	return true


func toggle(zone: String, limit: int) -> bool:
	if not actions.has(zone):
		return false
	var index := int(actions[zone])
	if selected.has(index):
		selected.erase(index)
		picked_zones.erase(zone)
	elif selected.size() < limit:
		selected.append(index)
		picked_zones.append(zone)
	else:
		return false
	return true


func can_confirm(prompt: Dictionary) -> bool:
	if mode.is_empty() or prompt.is_empty():
		return false
	if finish_idx != NONE:
		return true
	if not prompt.get("supports_multi_select", false):
		return false
	return selected.size() >= int(prompt.get("min_select", 1)) and selected.size() <= int(prompt.get("max_select", 1))


func can_show_list() -> bool:
	return mode == "card"


func progress(prompt: Dictionary, full: bool) -> String:
	var minimum := int(prompt.get("min_select", 1))
	var maximum := int(prompt.get("max_select", 1))
	if full:
		return BackendBridge.format_ui_text("duel.prompt.limit", {"max": maximum})
	var remaining := minimum - selected.size()
	if remaining > 0:
		var key := "duel.prompt.zones_left" if mode == "place" else "duel.prompt.selection_more"
		return BackendBridge.format_ui_text(key, {"selected": selected.size(), "remaining": remaining})
	if mode == "place":
		return BackendBridge.format_ui_text("duel.prompt.zones_ready", {"selected": selected.size()})
	return BackendBridge.format_ui_text("duel.prompt.selection", {
		"selected": selected.size(), "min": minimum, "max": maximum,
	})


func highlights() -> Dictionary:
	var result := {}
	for zone in actions:
		result[zone] = "attack" if picked_zones.has(zone) else "select"
	return result
