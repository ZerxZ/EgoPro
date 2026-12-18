extends "res://generated/egogui/page.gd"
## 战备页里浏览和筛选只改变预选项，切换出战卡组要由玩家确认。
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Sources := preload("../workshop/local_sources.gd")
const Browser := preload("../workshop/local_browser.gd")
const Sheet := preload("res://generated/egogui/decks/editor_sheet.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const Origins := preload("res://generated/egogui/decks/deck_origins.gd")

var _all: Array
var _entries: Array
var _choice := ""
var _equipped := ""
var _resume := false
var _origins := Origins.new()
var _request: Callable
var _cover: Callable
var _sheet: Sheet
var _zoom: Zoom
var _loading := false
var _client := false
var _issue := ""

func bind_library(request: Callable, cover: Callable) -> void:
	_request = request
	_cover = cover

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	canvas.theme = Ui.make_theme(get_theme_default_font(),get_tree().root.get_meta("card_emphasis"))
	$Workspace/Night.material.set_shader_parameter("still",get_tree().root.get_meta("reduce_motion",false))
	%Title.text = words["library.title"]
	%Title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	%Back.accessibility_name = words["draft.back"]
	%Back.pressed.connect(func(): intent.emit("back",{}))
	%Empty.text = words["library.empty"]
	%ManageSources.visible = _request.is_valid()
	%ManageSources.text = words["library.sources"]
	%ManageSources.tooltip_text = words["library.origin_hint"]
	%ManageSources.icon = load(model.icons+"settings.svg")
	%ManageSources.pressed.connect(_configure_sources)
	%BrowseLibrary.icon = load(model.icons+"eye.svg")
	%BrowseLibrary.accessibility_name = words["workshop.local_title"]
	%BrowseLibrary.pressed.connect(_browse_library)
	_origins.setup(%Origins,words,_request.is_valid() and OS.get_name()!="Android")
	_origins.filtered.connect(_populate.bind(false))
	_origins.configure.connect(_configure_sources)
	%EditDeck.text = words["library.edit"]
	%EditDeck.icon = load(model.icons+"pencil.svg")
	%EditDeck.pressed.connect(_edit)
	%ConfirmDeck.icon = load(model.icons+"square-stack.svg")
	%ConfirmDeck.pressed.connect(_equip)
	%SearchDeck.placeholder_text = words["library.search"]
	%SearchDeck.right_icon = preload("search.svg")
	%SearchDeck.text_changed.connect(func(_value: String): _populate(false))
	%SearchDeck.text_submitted.connect(_focus_result)
	_skin()
	%DeckGrid.setup("Choice_",_cover,_present)
	_choice = model.deck_id
	if _request.is_valid(): _scan(model)
	else: _update(model,true)

func _skin() -> void:
	var glow := Ui.Palette.glow()
	var plate: ShaderMaterial = $Workspace/Night.material
	plate.set_shader_parameter("night",Ui.Palette.night())
	plate.set_shader_parameter("glow_color",glow)
	plate.set_shader_parameter("spark",Ui.Palette.gold())
	Ui.dress_entry(%SearchDeck)
	for button: Button in [%ManageSources,%BrowseLibrary,%EditDeck,%ConfirmDeck]:
		button.theme_type_variation = &"WorkshopGold" if button==%ConfirmDeck else &"WorkshopButton"
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.add_theme_font_size_override("font_size",21)
		button.add_theme_constant_override("h_separation",12)
		button.add_theme_constant_override("icon_max_width",24)
	for state in ["normal","focus","hover","hover_pressed","pressed"]:
		%Back.add_theme_color_override("icon_"+state+"_color",glow if state=="normal" else Ui.Palette.gold())
	%Back.add_theme_stylebox_override("focus",Ui.Palette.ring())
	%Title.add_theme_color_override("font_color",Ui.PAPER)
	%Count.add_theme_color_override("font_color",glow)
	%Stats.add_theme_color_override("font_color",Ui.PAPER)
	%Empty.add_theme_color_override("font_color",Ui.MUTED)

func adapt() -> void:
	if not canvas: return
	$Workspace/Night.material.set_shader_parameter("size",canvas.size)
	var margin := roundf(canvas.size.x*(0.033 if tall else 0.057))
	%DeckGrid.offset_left = margin
	%DeckGrid.offset_right = -margin+12
	%Origins.offset_left = margin+8
	%Origins.offset_right = -margin
	_origins.adapt(%Origins)
	%Footer.offset_left = margin+8
	%Footer.offset_right = -margin
	%Header.add_theme_constant_override("separation",12 if tall else 22)
	%SearchDeck.custom_minimum_size.x = 204 if tall else 274
	%ManageSources.custom_minimum_size.x = 134 if tall else 168
	%BrowseLibrary.custom_minimum_size.x = 58 if tall else 104
	%BrowseLibrary.text = "" if tall else words["library.browse"]
	%BrowseLibrary.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER if tall else HORIZONTAL_ALIGNMENT_LEFT
	for button: Button in [%EditDeck,%ConfirmDeck]:
		button.custom_minimum_size.x = 191 if tall else minf(canvas.size.x*0.25,390)

func _scan(initial := {}) -> void:
	_loading = true
	%ManageSources.disabled = true
	%BrowseLibrary.hide()
	var response: Dictionary = _request.call("list",0,"","")
	if response.get("loading",false):
		if not initial.is_empty(): _update(initial,true)
		else:
			_origins.update(_all,true)
			%Count.text = words["library.reading"]
		var before := _choice
		while response.get("loading",false):
			await get_tree().create_timer(0.09).timeout
			if not is_visible_in_tree(): return
			response = _request.call("list",0,"","")
		if before!=_choice: initial = {}
	_loading = false
	%ManageSources.disabled = false
	var state: Dictionary = _request.call("local_state",0,"","")
	%BrowseLibrary.visible = state.get("total",0)>0
	%BrowseLibrary.tooltip_text = words["library.browse_hint"].format(state)
	if initial.is_empty() and not get_viewport().gui_get_focus_owner(): %ManageSources.grab_focus()
	_issue = response.get("issue",response.get("error",_issue))
	if response.has("decks"):
		if not initial.is_empty():
			_choice = response.deck_id
			if _all.is_empty():
				_update(response,true)
				return
		refresh_story_cards(response)
	elif not initial.is_empty(): _update(initial,true)
	else:
		_origins.update(_all,false)
		_populate(false)

func _lock(control: Control, locked: bool) -> void:
	control.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if locked else Control.FOCUS_BEHAVIOR_INHERITED
	control.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED if locked else Control.MOUSE_BEHAVIOR_INHERITED

func _open_sheet(sheet: Sheet, fallback: Button) -> void:
	_sheet = sheet
	sheet.restore = get_viewport().gui_get_focus_owner()
	if not sheet.restore: sheet.restore = fallback
	for control: Control in [%Header,%Origins,%DeckGrid,%Footer]: _lock(control,true)
	canvas.add_child(sheet)
	sheet.dismissed.connect(close_modal)

func _configure_sources() -> void:
	if _loading or _sheet or not _request.is_valid(): return
	var sources := Sources.new()
	_open_sheet(sources,%ManageSources)
	sources.applied.connect(_applied)
	sources.setup(words,_request)

func _browse_library() -> void:
	if _loading or _sheet or not _request.is_valid(): return
	var browser := Browser.new()
	_open_sheet(browser,%BrowseLibrary)
	browser.inspect.connect(_inspect)
	browser.setup(words,_request,true)

func _inspect(code: int) -> void:
	if _zoom or not _sheet is Browser: return
	var card: Dictionary = _request.call("local_card",code,"","")
	if card.get("id")!=code: return
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(words,card)
	_lock(_sheet,true)

func _applied(result: Dictionary) -> void:
	close_modal()
	_issue = ""
	if result.get("deferred",false): _issue = "workshop.sources_deferred"
	elif result.get("issues",0)>0: _issue = "library.source_error"
	_scan()

func refresh_story_cards(model: Dictionary) -> void:
	var focus := get_viewport().gui_get_focus_owner()
	var restore := focus and %DeckGrid.is_ancestor_of(focus)
	var offset: int = %DeckGrid.scroll_vertical
	_update(model,restore)
	if not restore: %DeckGrid.set_deferred("scroll_vertical",offset)

func _update(model: Dictionary, restore: bool) -> void:
	_equipped = model.equipped_id
	_resume = model.blank_dirty
	_all = model.decks
	for i in _all.size(): _all[i].index = i
	_origins.update(_all,_loading)
	%Count.tooltip_text = ""
	if model.get("loading_cards",false): %Count.tooltip_text = words["library.waiting"]
	elif model.unavailable: %Count.tooltip_text = words["recipe.unavailable"].format({"n":model.unavailable})
	%Count.mouse_filter = MOUSE_FILTER_PASS
	_populate(restore)

func _focus_result(_query: String) -> void:
	var index := _entries.find_custom(func(row: Dictionary): return row.get("id","")==_choice)
	if not _entries.is_empty(): %DeckGrid.focus_entry(maxi(0,index))

func _populate(restore: bool) -> void:
	var query: String = %SearchDeck.text.strip_edges()
	var rows := []
	var index := -1
	if query.is_empty() and _origins.selected in ["all","personal"]: rows.append({"index":-1})
	for item: Dictionary in _all:
		if _origins.selected!="all" and item.source!=_origins.selected: continue
		if not query.is_empty() and item.name.findn(query)<0 and item.get("tag","").findn(query)<0 and item.origin.findn(query)<0: continue
		if item.id==_choice: index = rows.size()
		rows.append(item)
	_entries = rows
	var first := 1 if not rows.is_empty() and rows[0].index<0 else 0
	if index<0 and rows.size()>first: index = first
	_choice = rows[index].id if index>=0 else ""
	%Count.text = words["library.reading"] if _loading else words["library.count"].format({"count":rows.size()-first})
	%Empty.visible = rows.is_empty()
	%DeckGrid.display(rows,maxi(index,0) if restore else -1)
	_show_details(rows[index] if index>=0 else {})

func _present(tile: Button, item: Dictionary, cards: Array) -> void:
	if item.index<0:
		tile.name = "NewDeck"
		tile.setup_create(words["recipe.resume" if _resume else "library.new"],_resume)
		tile.pressed.connect(func(): intent.emit("new_deck",{}))
		return
	var badge := ""
	if item.dirty: badge = words["recipe.draft"]
	elif item.id==_equipped: badge = words["library.equipped"]
	elif item.get("issue","")!="": badge = _problem(item)
	elif item.source not in Origins.CLIENTS:
		if item.external: badge = words["library.external"]
		elif not item.ready: badge = words["recipe.pending"]
	tile.setup(item.name,cards,Color.from_string(item.accent,Color("65b9ff")),badge)
	tile.set_source(item.origin)
	tile.tooltip_text = (item.name+"\n"+item.origin+"\n"+item.get("description","")).strip_edges()
	tile.select(_choice==item.id)
	tile.pressed.connect(_select.bind(item))
	tile.gui_input.connect(_quick_edit.bind(item))

func _select(item: Dictionary) -> void:
	_choice = item.id
	for i: int in %DeckGrid.tiles:
		if _entries[i].index>=0: %DeckGrid.tiles[i].select(_entries[i].id==_choice)
	_show_details(item)

func _problem(item: Dictionary) -> String:
	return words["recipe.clients_"+item.issue].format({"missing":item.missing})

func _show_details(item: Dictionary) -> void:
	_client = item.get("source","") in Origins.CLIENTS
	var blocked: bool = item.get("issue","")!=""
	%EditDeck.visible = not _client
	%EditDeck.disabled = item.is_empty() or blocked
	var equipped: bool = not item.is_empty() and not _client and item.id == _equipped and not item.dirty
	%ConfirmDeck.disabled = item.is_empty() or equipped or (not _client and not item.ready)
	%ConfirmDeck.text = words["library.sources" if blocked else ("library.open" if _client else "loadout.confirm")]
	if equipped: %ConfirmDeck.text = words["library.equipped"]
	%ConfirmDeck.tooltip_text = words["library.copy"] if _client and not blocked else ""
	%Stats.text = ""
	%Stats.tooltip_text = ""
	%Stats.add_theme_color_override("font_color",Ui.WARNING if blocked or _issue else Ui.PAPER)
	if _issue and not blocked:
		%Stats.text = words[_issue]
		%Stats.tooltip_text = %Stats.text
		return
	if item.is_empty(): return
	var counts: String = words["recipe.stats"].format({"main":item.main_count,"extra":item.extra_count,"side":item.side_count})
	%Stats.text = item.origin+"    "+(_problem(item) if blocked else counts)
	%Stats.tooltip_text = item.name+"\n"+%Stats.text
	%Stats.mouse_filter = MOUSE_FILTER_PASS

func _quick_edit(event: InputEvent, item: Dictionary) -> void:
	if event is InputEventMouseButton and event.pressed and event.double_click and event.button_index==MOUSE_BUTTON_LEFT:
		_select(item)
		_edit()

func _edit() -> void:
	if _choice and not %EditDeck.disabled: intent.emit("edit_client" if _client else "edit",{"deck_id":_choice})

func _equip() -> void:
	if _client:
		if %EditDeck.disabled: _configure_sources()
		else: _edit()
		return
	if _choice and not %ConfirmDeck.disabled: intent.emit("choose",{"deck_id":_choice})

func close_modal() -> bool:
	if _zoom:
		_lock(_sheet,false)
		_zoom.close()
		_zoom = null
		return true
	if _sheet:
		for control: Control in [%Header,%Origins,%DeckGrid,%Footer]: _lock(control,false)
		_sheet.close()
		_sheet = null
		return true
	if %SearchDeck.has_focus() or not %SearchDeck.text.is_empty():
		%SearchDeck.clear()
		_populate(true)
		%SearchDeck.release_focus()
		if _entries.is_empty(): %Back.grab_focus()
		return true
	return false
