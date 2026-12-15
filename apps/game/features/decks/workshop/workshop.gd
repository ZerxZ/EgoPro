extends "res://generated/egogui/page.gd"

signal tools_requested(tool: String)
signal card_style_changed

const Zoom = preload("res://generated/egogui/cards/card_zoom.gd")
const Ui = preload("editor_style.gd")
const Slot = preload("slot.gd")
const Filters = preload("card_filters.gd")
const Limits = preload("limit_list.gd")
const Browser = preload("local_browser.gd")
const Sources = preload("local_sources.gd")
const Sheet = preload("editor_sheet.gd")
const Keys = preload("editor_keys.gd")
const CardMenu = preload("card_menu.gd")
const ZONES := ["main","extra","side"]

var draft: Dictionary
var cards: Dictionary[int, Dictionary] = {}
var _edit: Callable
var _code := 0
var _relation_code := 0
var _zone := "pool"
var _index := -1
var _counts := {}
var _zoom: Zoom
var _sheet: Sheet
var _pool_offset := 0
var _heading: Label
var _summary: HBoxContainer
var _message: Label
var _status: Label
var _hint_timer := Timer.new()
var _try: Button
var _duel: Button
var _banlist: Button
var _local := preload("local_catalog.gd").new()
var _library: Button
var _save: Button
var _modes := preload("workspace_modes.gd").new()
var _icons: String

func bind_editor(edit: Callable, poll_art: Callable) -> void:
	_edit = edit
	_local.bind(self,edit,poll_art)

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	canvas.theme = Ui.make_theme(get_theme_default_font(),get_tree().root.get_meta("card_emphasis"))
	_icons = model.icons
	for card: Dictionary in model.pool:
		card.base_limit = card.limit
		cards[card.id] = card
	_toolbar()
	_footer()
	%Gesture.setup(canvas,%Pool,%Board,load(_icons+"star.svg"))
	%Gesture.chosen.connect(_choose)
	%Gesture.shortcut.connect(_shortcut)
	%Gesture.dropped.connect(_drop)
	%Board.created.connect(_bind_slot)
	%Board.command.connect(_submit)
	%Pool.created.connect(_bind_slot)
	%Pool.filters_requested.connect(_filters)
	%Pool.preference.connect(_preference)
	%Board.setup(words,_summary)
	%Pool.setup(words,model)
	%Selection.setup(words)
	card_style_changed.connect(%Selection.refresh_style)
	%Selection.inspect_requested.connect(_inspect)
	%Selection.action_requested.connect(_action)
	%Selection.browse.connect(func(code:int): _select(code,"pool",false))
	Ui.icons(%Layout,_icons)
	adapt()
	_select_first(model.draft)
	apply_draft(model.draft)
	%Selection.find_child("Inspect",true,false).grab_focus.call_deferred()
	_local.start.call_deferred()

func _bind_slot(tile: Slot) -> void:
	%Gesture.attach(tile)
	card_style_changed.connect(tile.refresh_style)

func _toolbar() -> void:
	_header("Back","back").pressed.connect(func(): intent.emit("back",{}))
	_heading = Skylight.label(words["workshop.title"],26,Ui.PAPER)
	_heading.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	%Header.add_child(_heading)
	_summary = Skylight.row(Ui.plate(%Header,Ui.PANEL,8),8)
	var space := Control.new()
	Skylight.fill(space)
	%Header.add_child(space)
	_library = _header("LocalCards","local_cards")
	_library.pressed.connect(_browse_local)
	_banlist = _header("Banlist","banlist")
	_banlist.pressed.connect(_limits)
	%Header.add_child(_modes)
	_modes.setup(words,%Selection,%Board,%Pool)
	_header("Ydk","ydk").pressed.connect(_open_tool.bind("ydk"))
	_header("Recipes","recipes").pressed.connect(_open_tool.bind("recipes"))
	_save = _header("Save","save",true)
	_save.pressed.connect(_open_tool.bind("save"))
	_try = _header("TryHand","try")
	_try.pressed.connect(_open_tool.bind("draw"))
	_duel = _header("WorkshopDuel","duel")
	_duel.theme_type_variation = &"WorkshopGold"
	_duel.pressed.connect(_open_tool.bind("duel"))

func _header(id: String, key: String, primary := false) -> Button:
	var btn := Ui.button(%Header,id,words["workshop."+key],primary)
	btn.custom_minimum_size = Vector2(74,46)
	return btn

func _footer() -> void:
	_message = Skylight.label(words["workshop.hint"],17,Ui.MUTED)
	_message.name = "Feedback"
	_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_message)
	%Footer.add_child(_message)
	_status = Skylight.label("",18,Ui.CYAN)
	_status.name = "DraftStatus"
	%Footer.add_child(_status)
	for line in [_message,_status]:
		line.add_theme_color_override("font_outline_color",Ui.INK)
		line.add_theme_constant_override("outline_size",5)
	_hint_timer.one_shot = true
	_hint_timer.wait_time = 3.0
	_hint_timer.timeout.connect(func(): _feedback(words["workshop.hint"],false,false))
	add_child(_hint_timer)

func adapt() -> void:
	var inset := roundi(maxf(15,(canvas.size.x-1830)*0.5))
	for edge in ["margin_left","margin_right"]: %Layout.add_theme_constant_override(edge,inset)
	if not _summary: return
	_heading.visible = not tall
	_summary.get_parent().visible = not tall
	%Header.add_theme_constant_override("separation",5 if tall else 10)
	for child in %Header.get_children():
		if child is Button:
			child.custom_minimum_size.x = 62 if tall else 84
			child.add_theme_font_size_override("font_size",17 if tall else 20)
	%Panes.vertical = tall
	_modes.fit(tall)

func _select_first(snapshot: Dictionary) -> void:
	for zone in ZONES:
		if not snapshot[zone].is_empty():
			_code = snapshot[zone][0]
			_zone = zone
			_index = 0
			return
	_code = cards.keys()[0]
	_zone = "pool"
	_index = -1

func replace_catalog(snapshot: Dictionary) -> void:
	%Gesture.cancel()
	for id: int in cards.keys():
		if cards[id].get("external",false): cards.erase(id)
	%Selection.forget_external(cards)
	if not cards.has(_code): _select_first(snapshot)
	_relation_code = 0
	apply_draft(snapshot,true)

func apply_draft(snapshot: Dictionary, replaced := false) -> void:
	%Gesture.cancel()
	_local.sync(snapshot,cards)
	for id: int in draft.get("blocked",[]):
		if cards.has(id): cards[id].blocked = false
	for id: int in snapshot.blocked:
		if cards.has(id): cards[id].blocked = true
	var attached: bool = replaced or (snapshot.mounted and not draft.get("mounted",false))
	var limits_changed: bool = snapshot.has("limits") and (draft.get("table","")!=snapshot.table or attached)
	draft = snapshot
	if attached:
		var title: String = words.get("workshop.local_"+_local.client,words["workshop.local_source"])
		if not snapshot.mounted: title = ""
		_library.tooltip_text = title
		%Pool.bind_local(_local.request,title)
	if limits_changed:
		for card: Dictionary in cards.values():
			if not card.get("external",false): card.limit = snapshot.limits.get(card.id,card.base_limit)
		%Pool.refresh_limits()
	Ui.select(_library,draft.mounted)
	_counts.clear()
	for zone in ZONES:
		for id: int in draft[zone]:
			_counts[id] = _counts.get(id,0)+1
	_try.disabled = not draft.ready
	_duel.disabled = not draft.ready
	var conflict: bool = draft.violations>0
	_save.disabled = conflict or draft.external
	_save.tooltip_text = words["error.external_export" if draft.external else "error.rules_conflict"] if _save.disabled else ""
	_try.tooltip_text = _save.tooltip_text if _save.disabled else ("" if draft.ready else words["workshop.invalid"])
	_duel.tooltip_text = _try.tooltip_text
	var external: bool = not draft.table.is_empty()
	Ui.select(_banlist,external)
	_banlist.tooltip_text = draft.table if external else words["workshop.rules_base"]
	_banlist.accessibility_description = _banlist.tooltip_text
	_status.text = words["workshop.saved" if draft.get("local",false) else "workshop.clean"]
	if draft.dirty: _status.text = words["workshop.draft"]
	if not draft.ready: _status.text = words["recipe.dirty_short" if draft.dirty else "workshop.invalid"]
	if draft.external: _status.text = words["workshop.external_only"]
	if external:
		var title: String = draft.table.left(16)+"…" if draft.table.length()>16 else draft.table
		_status.text = words["workshop.rules_status"].format({"name":title,"n":draft.violations}) if conflict else title+"   ·   "+_status.text
	var tint := Ui.GOLD if draft.dirty else Ui.CYAN
	_status.add_theme_color_override("font_color",tint if draft.ready else Ui.WARNING)
	%Board.display(draft,cards)
	_select(_code,_zone,false,_index)
	if is_node_ready() and not get_viewport().gui_get_focus_owner() and not _blocked():
		_focus_editor()

func _focus_editor() -> void:
	var key := "View_split" if _modes.split else "Inspect"
	find_child(key,true,false).grab_focus.call_deferred()

func _choose(code: int, zone: String, inspect: bool, index: int) -> void:
	_select(code,zone,inspect,index)
	if not _modes.split or inspect or _blocked(): return
	var menu := CardMenu.new()
	_show_sheet(menu)
	menu.chosen.connect(func(action: String):
		close_modal()
		_action(action))
	menu.inspect.connect(_inspect)
	menu.setup(words,cards[code],_counts.get(code,0),zone,%Pool.favorites.has(code))
	Ui.icons(menu,_icons)

func _select(code: int, zone: String, inspect: bool, index := -1) -> void:
	if not _ensure_card(code): return
	if code!=_code: _local.release_preview(_code,cards,_counts)
	# 只保留正在看的卡的关联表，避免大系列把整份成员名单复制到每张卡。
	if _relation_code!=code:
		if cards.has(_relation_code): cards[_relation_code].erase("related")
		_relation_code = code
		var related: Dictionary = {} if cards[code].get("external",false) else _edit.call(draft.revision,"related",code,"","")
		cards[code].related = related.get("ids",PackedInt32Array())
	_code = code
	_zone = zone
	_index = index
	if zone!="pool" and (index<0 or index>=draft[zone].size() or draft[zone][index]!=code):
		_index = draft[zone].find(code)
		if _index<0: _zone = "pool"
	%Board.mark(code,_zone,_index,%Pool.favorites)
	%Pool.mark(cards[code],_counts)
	%Selection.display(cards[code],_counts.get(code,0),_zone,%Pool.favorites.has(code))
	if inspect: _inspect()

func _ensure_card(code: int) -> bool:
	if cards.has(code): return true
	var card: Dictionary = %Pool.local_card(code)
	if card.is_empty(): card = _local.lookup(code,draft.revision)
	if card.is_empty(): return false
	card.blocked = draft.blocked.has(code)
	cards[code] = card
	return true

func _shortcut(action_name: String, tile: Slot) -> void:
	var code: int = tile.data.id
	var zone := tile.zone
	var index := tile.get_index()
	tile.grab_focus()
	_select(code,zone,false,index)
	if action_name=="add" and zone!="pool":
		_submit("duplicate",_code,_zone,str(_index))
	elif action_name=="add": _action("auto")
	elif action_name=="inspect": _inspect()
	else: _action(action_name)

func _action(action_name: String) -> void:
	match action_name:
		"favorite": _preference("favorite",_code,"")
		"related":
			_modes.show_pool()
			%Pool.browse_related()
		"decrement":
			# 检视器的 -1 依次从主、额外、副卡末尾减一。卡位右键仍精确移除所点的副本。
			for zone: String in ZONES:
				var index: int = draft[zone].rfind(_code)
				if index>=0:
					_submit("remove",_code,zone,str(index))
					break
		"remove":
			if _zone!="pool": _submit("remove",_code,_zone,str(_index))
		"switch":
			if _zone=="pool": _submit("add",_code,"side")
			else:
				var target := "extra" if cards[_code].extra else "main"
				_drop(_code,_zone,target if _zone=="side" else "side",_index,-1)
		_: _submit("add",_code,action_name)

func _preference(action_name: String, code: int, query: String) -> void:
	var result: Dictionary = _edit.call(draft.revision,action_name,code,"",query)
	if result.has("error"):
		_feedback(words[result.error],true)
		return
	%Pool.preferences(result)
	if action_name=="favorite": _select(_code,_zone,false,_index)

func _drop(code: int, source: String, target: String, index: int, destination: int) -> void:
	if source=="pool":
		if not _ensure_card(code): return
		_submit("add",code,target)
		if code!=_code: _local.release_preview(code,cards,_counts)
	elif target=="pool": _submit("remove",code,source,str(index))
	elif target==source: _submit("reorder",index,target,str(destination))
	else: _submit("move",code,target,source+":"+str(index))

func _submit(verb: String, code := 0, zone := "", source := "") -> void:
	var next: Dictionary = _edit.call(draft.revision,verb,code,zone,source)
	if next.has("error"):
		_feedback(words[next.error],true)
		return
	if verb=="reorder":
		_index = int(source)
		_zone = zone
		_code = next[zone][_index]
		_feedback(words["workshop.reorder_done"])
	elif code>0:
		if zone=="auto": zone = "extra" if cards[code].extra else "main"
		_code = code
		_zone = zone
		_index = int(source) if verb=="remove" else next[zone].rfind(code)
		if verb=="duplicate": _index = int(source)+1
		var verb_key: String = {"add":"added","duplicate":"added","remove":"removed","move":"moved"}[verb]
		_feedback(words["workshop."+verb_key].format({"name":cards[code].name,"zone":words["workshop."+zone]}))
	else: _feedback(words["workshop."+verb+"_done"])
	apply_draft(next)
	if verb in ["duplicate","reorder"]: %Board.focus_slot(_zone,_index)

func _feedback(message: String, error := false, temporary := true) -> void:
	_message.text = message
	var tint := Ui.PAPER if temporary else Ui.MUTED
	_message.add_theme_color_override("font_color",Ui.WARNING if error else tint)
	if temporary: _hint_timer.start()

func _input(event: InputEvent) -> void:
	if event is not InputEventKey and event is not InputEventJoypadButton: return
	if not is_visible_in_tree() or _blocked() or %Gesture.is_processing_input(): return
	var focus := get_viewport().gui_get_focus_owner()
	if event is InputEventJoypadButton:
		if focus is Slot:
			var command := Keys.gamepad(event)
			if not command.is_empty():
				get_viewport().set_input_as_handled()
				_shortcut(command,focus)
		return
	if focus is Slot and focus.zone!="pool" and event.pressed and %Board.navigate(focus,event.keycode):
		var target := get_viewport().gui_get_focus_owner() as Slot
		_select(target.data.id,target.zone,false,target.get_index())
		get_viewport().set_input_as_handled()
		return
	var key := Keys.action(event,focus,focus is Slot)
	if key.is_empty(): return
	get_viewport().set_input_as_handled()
	match key:
		"save": _open_tool("save")
		"search": _modes.show_search()
		"draw":
			if draft.ready: _open_tool("draw")
			else: _feedback(_try.tooltip_text,true)
		"prev","next": %Selection.step(1 if key=="next" else -1)
		"filters": _filters()
		"add","remove","switch": _shortcut(key,focus)
		"inspect":
			if focus is Slot: _shortcut(key,focus)
			else: _inspect()
		"undo","redo":
			if draft[key]: _submit(key)
		_: _submit(key)

func _blocked() -> bool:
	return is_instance_valid(_zoom) or is_instance_valid(_sheet) or canvas.has_node("WorkshopTools")

func _filters() -> void:
	if _blocked() or %Pool.is_local(): return
	var dialog := Filters.new()
	_show_sheet(dialog)
	dialog.applied.connect(func(options: Dictionary):
		%Pool.apply_filters(options)
		close_modal())
	dialog.setup(words,cards,%Pool.filters)

func _limits() -> void:
	if _blocked(): return
	var list := Limits.new()
	_show_sheet(list)
	list.inspect.connect(_inspect)
	list.setup(words,cards,_read_limits)

func _browse_local() -> void:
	if _blocked(): return
	if not draft.mounted:
		_configure_sources()
		return
	var browser := Browser.new()
	_show_sheet(browser)
	browser.inspect.connect(_inspect)
	browser.configure.connect(_configure_sources)
	browser.setup(words,_local.request)

func _configure_sources() -> void:
	if _sheet is Browser:
		_sheet.restore = null
		close_modal()
	if _blocked(): return
	var sources := Sources.new()
	_show_sheet(sources)
	sources.restore = _library
	sources.applied.connect(_sources_result.bind(true))
	sources.setup(words,_local.request)

func _sources_result(result: Dictionary, manual: bool) -> void:
	if manual: close_modal()
	if result.has("error"):
		_library.tooltip_text = words[result.error]
		_feedback(_library.tooltip_text,true)
		return
	if not manual and result.total>0:
		%Pool.show_loaded_source()
	if result.get("deferred",false):
		_feedback(words["workshop.sources_deferred"],true)
		return
	if result.total>0 and manual:
		_modes.show_pool()
		%Pool.show_local()
	var key := "workshop.sources_empty" if result.total==0 else "workshop.sources_success"
	if result.issues>0: key = "workshop.sources_partial"
	_feedback(words[key].format({"total":result.total,"n":result.issues}),result.issues>0)

func _read_limits(action: String, index: int, source: String) -> Dictionary:
	if action=="local_card": return _local.lookup(index,draft.revision)
	var result: Dictionary = _edit.call(draft.revision,action,index,"",source)
	if result.has("draft"): apply_draft(result.draft)
	return result

func _show_sheet(sheet: Sheet) -> void:
	%Gesture.cancel()
	_sheet = sheet
	canvas.add_child(sheet)
	sheet.restore = get_viewport().gui_get_focus_owner()
	sheet.dismissed.connect(close_modal)
	_lock(%Layout,true)

func _lock(area: Control, locked: bool) -> void:
	area.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if locked else Control.FOCUS_BEHAVIOR_INHERITED
	area.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED if locked else Control.MOUSE_BEHAVIOR_INHERITED

func _inspect(code := 0) -> void:
	if is_instance_valid(_zoom) or canvas.has_node("WorkshopTools"): return
	%Gesture.cancel()
	_pool_offset = %Pool.scroll.scroll_vertical
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	var id: int = _code if code==0 else code
	_zoom.show_card(words,cards[id] if cards.has(id) else _local.lookup(id,draft.revision))
	_lock(_sheet if _sheet else %Layout,true)

func _open_tool(tool: String) -> void:
	if _blocked(): return
	if tool in ["save","duel","draw"] and draft.external:
		_feedback(words["error.external_export"],true)
		return
	if tool in ["save","duel","draw"] and draft.violations>0:
		_feedback(words["error.rules_conflict"],true)
		return
	%Gesture.cancel()
	tools_requested.emit(tool)

func close_modal() -> bool:
	if canvas.has_node("WorkshopTools"): return canvas.get_node("WorkshopTools").close_modal()
	if is_instance_valid(_zoom):
		_lock(_sheet if _sheet else %Layout,false)
		_zoom.close()
		_zoom = null
		%Pool.scroll.set_deferred("scroll_vertical",_pool_offset)
		return true
	if is_instance_valid(_sheet):
		var focus := get_viewport().gui_get_focus_owner()
		if focus is LineEdit and _sheet.is_ancestor_of(focus):
			_sheet.focus_back()
			return true
		_lock(%Layout,false)
		_sheet.close()
		_sheet = null
		return true
	if %Pool.search.has_focus():
		%Pool.search.release_focus()
		_focus_editor()
		return true
	return false
