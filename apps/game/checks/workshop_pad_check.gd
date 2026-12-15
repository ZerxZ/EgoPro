extends RefCounted

const Slot := preload("res://features/decks/workshop/slot.gd")

static func run(flow: Node, editor: Control) -> void:
	var window := flow.get_window()
	var pool: Control = editor.get_node("%Pool")
	var original: PackedInt32Array = editor.draft.main
	var inspect := editor.find_child("Inspect",true,false) as Button
	inspect.grab_focus()
	await _tap(window,JOY_BUTTON_RIGHT_SHOULDER)
	if window.gui_get_focus_owner()!=editor.find_child("Main_0",true,false):
		flow._fail("pad did not enter the deck from the inspector")
		return
	if window.size.x==1440: await flow.capture_frame("01e-pad")
	# 找到可原位移除后再复制的相邻副本，不假设首张非限卡。
	var index := 0
	while index+1<original.size() and original[index]!=original[index+1]:
		await _tap(window,JOY_BUTTON_DPAD_RIGHT)
		index += 1
	if index+1==original.size() or editor._index!=index or editor._code!=original[index]:
		flow._fail("pad cursor and inspected card diverged")
		return
	await _tap(window,JOY_BUTTON_X)
	if editor.draft.main.size()!=original.size()-1:
		flow._fail("pad removal must consume exactly one copy")
		return
	await _tap(window,JOY_BUTTON_A)
	if editor.draft.main!=original or editor._index!=index+1:
		flow._fail("pad duplicate did not focus the inserted copy")
		return
	await flow._press("Undo")
	await flow._press("Undo")
	if flow.failed: return
	(editor.find_child("Main_0",true,false) as Control).grab_focus()
	await _tap(window,JOY_BUTTON_RIGHT_SHOULDER)
	# 越过一屏触发卡位回收，选中项和查卡返回都以真实卡号为准。
	var scroll: ScrollContainer = pool.scroll
	for step in 8:
		await _tap(window,JOY_BUTTON_DPAD_DOWN)
		if scroll.scroll_vertical>0: break
	var tile := window.gui_get_focus_owner() as Slot
	if not tile or tile.zone!="pool" or scroll.scroll_vertical<=0 or tile.data.id!=editor._code:
		flow._fail("pad did not follow the scrolled card pool")
		return
	var offset := scroll.scroll_vertical
	var code: int = tile.data.id
	var revision: int = editor.draft.revision
	await _tap(window,JOY_BUTTON_Y)
	if not is_instance_valid(editor._zoom):
		flow._fail("pad did not inspect the focused card")
		return
	await _tap(window,JOY_BUTTON_X)
	if not is_instance_valid(editor._zoom) or editor.draft.revision!=revision:
		flow._fail("pad X escaped the inspection popup")
		return
	await _tap(window,JOY_BUTTON_B)
	await flow._settle()
	if is_instance_valid(editor._zoom):
		flow._fail("pad B did not close the inspection popup")
		return
	var focus := window.gui_get_focus_owner()
	if focus is not Slot or focus.zone!="pool" or focus.data.id!=code or editor._code!=code:
		flow._fail("pad inspection lost Pool_%d, focus %s, selected %d" % [code,focus,editor._code])
		return
	if scroll.scroll_vertical!=offset:
		flow._fail("pad inspection changed pool offset from %d to %d" % [offset,scroll.scroll_vertical])
		return
	pool.search.grab_focus()
	await _tap(window,JOY_BUTTON_RIGHT_SHOULDER)
	if not pool.search.has_focus() or editor.draft.revision!=revision:
		flow._fail("pad shortcut escaped the modal or search field")
		return
	scroll.scroll_vertical = 0
	(editor.find_child("Main_0",true,false) as Control).grab_focus()
	inspect.grab_focus()
	print("PAD OK / deck / pool / inspect / search")

static func _tap(window: Window, key: JoyButton) -> void:
	for down in [true,false]:
		var event := InputEventJoypadButton.new()
		event.button_index = key
		event.pressed = down
		window.push_input(event,true)
	await window.get_tree().process_frame
	await window.get_tree().process_frame
