extends RefCounted

static func run(flow: Node) -> void:
	await flow._press("EditDeck")
	await flow._page("workshop","01e-workshop")
	if flow.failed: return
	var editor: Control = flow.app.current
	var original: PackedInt32Array = editor.draft.main
	var groups: Array[String] = []
	for tile in editor.find_child("MainGrid",true,false).get_children():
		var kind: String = tile.data.kind
		if groups.is_empty() or groups.back()!=kind: groups.append(kind)
	if groups!=["monster","spell","trap"] or editor.draft.dirty or editor.draft.undo:
		flow._fail("preset must open grouped without an edit")
		return
	await flow._press("Sort")
	await flow._press("ResetSearch")
	await flow._press("Banlist")
	await flow._press("BanLimited")
	await flow._page("workshop","01e-banlist")
	await flow._press("CloseBanlist")
	await flow._press("Filters")
	await flow._page("workshop","01e-filters")
	await flow._press("ApplyFilters")
	await flow._press("ToggleFavorite")
	await flow._press("Favorites")
	if flow.failed: return
	if not editor.get_node("%Pool").favorites.has(original[0]):
		flow._fail("favorited card missing from workshop")
		return
	await flow._press("Catalog")
	await flow._press("RemoveCard")
	if editor.draft.main.size() != 39 or editor.draft.ready:
		flow._fail("incomplete draft entered practice")
		return
	await flow._press("Undo")
	await flow._press("Redo")
	await flow._press("Back")
	await flow._page("draft")
	await flow._press("EditDeck")
	await flow._page("workshop")
	if flow.failed: return
	editor = flow.app.current
	if editor.draft.main.size() != 39:
		flow._fail("draft disappeared when returning")
		return
	await flow._press("Undo")
	if editor.draft.main != original:
		flow._fail("undo did not restore original card order")
		return
	var main := editor.find_child("Main_0",true,false) as Control
	var side := editor.find_child("SideSection",true,false) as Control
	await _drag(flow, main.get_global_rect().get_center(),side.get_global_rect().get_center())
	if editor.draft.side.size() != 1 or editor.draft.main.size() != 39:
		flow._fail("a cross-zone drop must move exactly one copy")
		return
	await flow._press("Undo")
	var scroll := editor.find_child("PoolScroll",true,false) as ScrollContainer
	var start := (scroll.find_child("Pool_*",true,false) as Control).get_global_rect().get_center()
	await _drag(flow,start,start-Vector2(0,125))
	var offset := scroll.scroll_vertical
	if offset <= 0 or editor.draft.main != original or not editor.draft.side.is_empty():
		flow._fail("vertical pool gesture must scroll without changing cards")
		return
	await flow._press("Limited")
	await flow._page("workshop","01e-limited")
	await flow._press("All")
	await flow._press("Inspect")
	await flow._page("workshop","01e-detail")
	await flow._press("ShowOriginal")
	await flow._press("ReturnToCard")
	await flow._press("CloseCardZoom")
	if flow.failed: return
	if scroll.scroll_vertical != offset:
		flow._fail("pool position changed from %s to %s" % [offset,scroll.scroll_vertical])
		return
	await flow._press("Ydk")
	await flow._page("workshop","01e-ydk")
	if flow.failed: return
	var exchange := editor.find_child("YdkText",true,false) as TextEdit
	if not exchange.text.contains("#main") or not exchange.text.contains("!side"):
		flow._fail("YDK text missing sections")
		return
	exchange.text = "#main\n1\n"
	await flow._settle()
	await flow._press("ImportYdk")
	if editor.draft.main != original or not is_instance_valid(exchange):
		flow._fail("invalid import changed the deck")
		return
	exchange.text = "#main\n%d\n#extra\n!side\n" % original[0]
	await flow._settle()
	await flow._press("ImportYdk")
	if editor.draft.main != PackedInt32Array([original[0]]) or is_instance_valid(exchange):
		flow._fail("valid YDK should replace the draft and close the editor dialog")
		return
	await flow._press("Undo")
	if editor.draft.main != original:
		flow._fail("YDK import must be a single undo step")
		return
	await flow._press("TryHand")
	await flow._press("Redraw")
	await flow._press("CardFrame")
	await flow._press("CardFrame")
	if flow.failed: return
	if not editor.find_child("Trial",true,false) or not editor.close_modal():
		flow._fail("draft practice cannot return to workshop")
		return
	await flow._page("workshop","01e-framed")
	if flow.get_tree().root.get_meta("card_frame") != "framed" or editor.draft.main != original:
		flow._fail("print style lost or draft changed after practice")
		return
	await flow._press("Back")
	await flow._page("draft")

static func _drag(flow: Node, start: Vector2, end: Vector2) -> void:
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = start
	flow.get_tree().root.push_input(touch,true)
	await flow.get_tree().process_frame
	var drag := InputEventScreenDrag.new()
	drag.relative = end-start
	drag.position = end
	flow.get_tree().root.push_input(drag,true)
	await flow.get_tree().process_frame
	touch = InputEventScreenTouch.new()
	touch.position = end
	flow.get_tree().root.push_input(touch,true)
	await flow._settle()
