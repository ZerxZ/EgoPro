extends RefCounted

## 在已出刊的存档上核对纪念品解锁、撤销、读档与原位重温。
const Week := preload("family_check.gd")

static func run(flow: Node) -> void:
	var saved: int = flow.app.revision
	await Week._press(flow,["Decorate","Shelf_memories","Add_cover"])
	if flow.failed: return
	if flow.app.current.find_child("Add_card",true,false):
		flow._fail("unrecorded first card available as a keepsake")
		return
	await flow._press("Cancel")
	await flow._page("city")
	if flow.failed: return
	if flow.app.revision != saved or flow.app.current.find_child("Recall_cover_0",true,false):
		flow._fail("cancelled keepsake escaped the designer")
		return
	await Week._press(flow,["Move_kitchen","FamilyCards","Family_first_art","ConfirmFamily"])
	await Week._read_episode(flow)
	await Week._press(flow,["CloseStarLink","Move_bedroom","Decorate","Shelf_memories",
		"Add_cover","Add_spread","Add_postcard","Undo","Add_postcard","Add_card"])
	if flow.failed: return
	# 从画框中心抓取，按完整原画的比例移动。只改草稿，保存后热点应跟着走。
	var canvas: Control = flow.app.current.find_child("Canvas",true,false)
	var photo: TextureRect = canvas._photo
	var frame: Rect2 = canvas._pieces.bounds(canvas._items[3])
	var start := photo.get_global_transform_with_canvas() * frame.get_center()
	var end := photo.get_global_transform_with_canvas() * (frame.get_center()+Vector2(0,photo.size.y*.05))
	await _drag(flow,start,end)
	if canvas._items[3].y < 585:
		flow._fail("moving the card frame did not update its position")
		return
	var moved: int = canvas._items[3].y
	await flow._page("city","44-room")
	if flow.failed: return
	saved = flow.app.revision
	await flow._press("Save")
	await flow._page("city","44-wall")
	if flow.failed: return
	if flow.app.revision != saved+1:
		flow._fail("saving the wall should write once")
		return
	await Week._press(flow,["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"])
	await flow._page("city","44-home")
	if flow.failed: return
	var home: Dictionary = flow.app.current._model.district.home
	if not home.designs.has("bedroom") or home.designs.bedroom.items.size() != 4 or home.designs.bedroom.items[3].y != moved:
		flow._fail("keepsakes changed after reloading")
		return
	saved = flow.app.revision
	await Week._press(flow,["Recall_cover_0","OpenIssue","CloseIssue","CloseStarLink",
		"Recall_postcard_2","TurnCard","CloseStarLink","Recall_card_3","ReadFirstCard"])
	await Week._read_episode(flow)
	await flow._press("CloseStarLink")
	await flow._page("city")
	if flow.failed: return
	if flow.app.revision != saved or flow.app.current._model.dp != 10000:
		flow._fail("rereading wall keepsakes changed the save")
		return
	var issue: Dictionary = Week._family(flow).club
	await Week._sleep(flow,1)
	if flow.failed: return
	saved = flow.app.revision
	await flow._press("Recall_spread_1")
	await flow._page("city","44-spread")
	if flow.failed: return
	var scene: Node = flow.app.current
	if not scene.find_child("FamilyPage_deck",true,false) or Week._family(flow).club != issue:
		flow._fail("next Monday's deck page displaced the saved club issue")
		return
	await Week._press(flow,["CloseIssue","CloseStarLink"])
	await flow._page("city")
	if flow.failed: return
	var focus := flow.get_viewport().gui_get_focus_owner() as Control
	if not focus or focus.name != "Recall_spread_1" or flow.app.revision != saved:
		flow._fail("reading from the frame lost focus or changed the save")
		return
	print("ROOM MEMORY OK / cancel, undo, drag, four frames, reload, next Monday and reread")

static func _drag(flow: Node, start: Vector2, end: Vector2) -> void:
	var window := flow.get_tree().root
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = start
	window.push_input(click,true)
	await flow.get_tree().process_frame
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = end
	move.relative = end-start
	window.push_input(move,true)
	await flow.get_tree().process_frame
	var release := InputEventMouseButton.new()
	release.button_index = MOUSE_BUTTON_LEFT
	release.position = end
	window.push_input(release,true)
	await flow._settle()
