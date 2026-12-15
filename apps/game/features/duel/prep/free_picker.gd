extends ColorRect
## 单打、双打和观战统一预选。双击可直接使用，退出或浏览来源不改变席位。
signal cancel
signal chosen(index: int)

const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Grid := preload("res://generated/egogui/decks/recipe_grid.gd")
const Origins := preload("res://generated/egogui/decks/deck_origins.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Finish := preload("res://generated/egogui/decks/picker_finish.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Tick := preload("res://generated/egogui/decks/picker_tick.svg")
const Chevron := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Layers := preload("res://generated/starcity/art/icons/layers.svg")

var _words: Dictionary
var _decks: Array
var _matches: Array
var _selected: int
var _tag: bool
var _sheet: PanelContainer
var _bar: HBoxContainer
var _origins := Origins.new()
var _grid := Grid.new()
var _search: LineEdit
var _count: Label
var _summary: Label
var _accept: Button
var _change: Tween
var _items: Dictionary:
	get: return _grid.tiles

func setup(words: Dictionary, decks: Array, selected: int, seat: String, tag: bool) -> void:
	_words = words
	_decks = decks
	_selected = selected
	_tag = tag
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	theme = Finish.make_theme(get_theme_default_font(),get_tree().root.get_meta("card_emphasis"))
	color = Color(Palette.night(),0.66 if Finish.dark() else 0.47)
	_sheet = PanelContainer.new()
	_sheet.add_theme_stylebox_override("panel",Finish.sheet())
	add_child(_sheet)
	var body := Skylight.column(_sheet,14)
	_header(body,seat)
	_bar = Skylight.row(body)
	_origins.setup(_bar,words,true,false)
	_bar.resized.connect(_origins.adapt.bind(_bar))
	_origins.update(decks,false)
	_origins.filtered.connect(_filter)
	_grid.tile_scene = preload("res://generated/egogui/decks/picker_tile.tscn")
	body.add_child(_grid)
	_grid.setup("Choice_",decks.front().cover,_present)
	var footer := Skylight.row(body,14)
	_summary = Skylight.label("",21,Palette.ink())
	_summary.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_summary.max_lines_visible = 2
	_summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_summary)
	footer.add_child(_summary)
	_accept = Ui.button(footer,"ConfirmDeck",words["prep.accept"],true)
	_accept.theme_type_variation = &"PickerAction"
	_accept.icon = Tick
	_accept.custom_minimum_size = Vector2(222,60)
	_accept.pressed.connect(func(): chosen.emit(_selected))
	resized.connect(_fit)
	_fit()
	_filter(true)

func _header(body: Control, seat: String) -> void:
	var top := Skylight.row(body,16)
	var back := Ui.button(top,"CancelPick" if _tag else "CancelDeck","")
	back.theme_type_variation = &"PickerBack"
	back.custom_minimum_size = Vector2(50,50)
	back.accessibility_name = _words["common.back"]
	back.tooltip_text = back.accessibility_name
	back.pressed.connect(cancel.emit)
	var arrow := _icon(back,Chevron)
	arrow.flip_h = true
	arrow.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	arrow.offset_left = 10
	arrow.offset_top = 10
	arrow.offset_right = -10
	arrow.offset_bottom = -10
	var key := "arena.pick_deck" if _tag else "prep.picker"
	var title := Skylight.label(_words[key].format({"side":seat,"seat":seat}),30,Palette.ink())
	title.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	top.add_child(title)
	var tally := Skylight.row(top,7)
	_icon(tally,Layers)
	_count = Skylight.label("",22,Finish.source_ink())
	tally.add_child(_count)
	_search = LineEdit.new()
	_search.name = "DeckSearch"
	_search.placeholder_text = _words["library.search"]
	_search.size_flags_stretch_ratio = 0.78
	Skylight.fill(_search)
	top.add_child(_search)
	Finish.search(_search)
	_search.text_changed.connect(func(_value: String): _filter())
	_search.text_submitted.connect(func(_value: String): _grid.focus_entry(0))

func _icon(parent: Control, image: Texture2D) -> TextureRect:
	var view := TextureRect.new()
	view.texture = image
	view.self_modulate = Finish.source_ink()
	view.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	view.custom_minimum_size = Vector2(26,26)
	view.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	view.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(view)
	return view

func _fit() -> void:
	_sheet.size = Vector2(minf(size.x-46,1370),minf(size.y-48,1240 if size.x<1050 else 840))
	_sheet.position = (size-_sheet.size)*0.5

func _filter(restore := false) -> void:
	var query := _search.text.strip_edges()
	_matches = _decks.filter(func(deck: Dictionary):
		return (_origins.selected=="all" or deck.source==_origins.selected) and (
			query.is_empty() or deck.name.findn(query)>=0 or deck.origin.findn(query)>=0))
	var index := _matches.find(_decks[_selected])
	if index<0 and not _matches.is_empty():
		index = 0
		var first := _matches.find_custom(func(deck: Dictionary): return not deck.has("issue"))
		_selected = _matches[maxi(0,first)].index
	_grid.display(_matches,index if restore else -1)
	_count.text = str(_matches.size())
	if not restore and not get_tree().root.get_meta("reduce_motion",false):
		if _change: _change.kill()
		_change = create_tween().set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
		_change.tween_property(_grid,"modulate:a",1.0,0.17).from(0.52)
	_details()

func _present(tile: Button, deck: Dictionary, cards: Array) -> void:
	if _tag: tile.name = ("Pick_"+str(deck.id)).validate_node_name()
	var counts := "%d   /   %d" % [deck.main_count,deck.extra_count]
	tile.setup(deck.name,cards,Color.from_string(deck.accent,Ui.CYAN),"",_words["prep.blocked"] if deck.has("issue") else counts)
	tile.set_source(deck.origin)
	tile.tooltip_text = ""
	tile.set_blocked(deck.has("issue"))
	tile.select(_selected==deck.index)
	tile.pressed.connect(_pick.bind(deck.index))
	tile.gui_input.connect(_quick_pick.bind(deck))

func _quick_pick(event: InputEvent, deck: Dictionary) -> void:
	if event is InputEventMouseButton and event.pressed and event.double_click and event.button_index==MOUSE_BUTTON_LEFT and not deck.has("issue"):
		accept_event()
		chosen.emit(deck.index)

func _pick(index: int) -> void:
	if index==_selected: return
	var previous := _selected
	_selected = index
	for i: int in _grid.tiles:
		var code: int = _matches[i].index
		if code==index or code==previous: _grid.tiles[i].select(code==index)
	_details()

func _details() -> void:
	_accept.disabled = _matches.is_empty() or _decks[_selected].has("issue")
	_summary.add_theme_color_override("font_color",Finish.warning() if _accept.disabled else Palette.ink())
	if _matches.is_empty():
		_summary.text = _words["arena.deck_empty"]
		_summary.tooltip_text = ""
		return
	var deck: Dictionary = _decks[_selected]
	if deck.has("issue"):
		_summary.text = deck.name+"    ·    "+_words.get(deck.issue,_words["prep.blocked"]).format(deck)
	else:
		_summary.text = deck.origin+"    ·    "+deck.name
	_summary.tooltip_text = _summary.text

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and not _sheet.get_rect().has_point(event.position):
		if event.button_index==MOUSE_BUTTON_LEFT:
			accept_event()
			cancel.emit()
