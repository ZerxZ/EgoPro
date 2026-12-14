extends CenterContainer

signal applied(draft: Dictionary)
signal edited(draft: Dictionary)
signal dismissed

const Style := preload("res://generated/egogui/skin.gd")
const Thumbnail := preload("thumbnail.gd")
var _words: Dictionary
var _source: Dictionary
var _edit: Callable
var _sheet: PanelContainer
var _message: Label
var _title: LineEdit
var _accept: Button
var _saving: bool
var _thumbnails := {}

func setup(words: Dictionary, edit: Callable, draft: Dictionary, saving: bool, cards: Dictionary) -> void:
	_words = words
	_edit = edit
	_source = draft
	_saving = saving
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_sheet = PanelContainer.new()
	add_child(_sheet)
	_sheet.add_theme_stylebox_override("panel",Style.panel(Color("e5f5ff")))
	var body := Style.column(Style.pad(_sheet,28,22),18)
	var header := Style.row(body)
	var title := Style.label(words["recipe.save_title" if saving else "recipe.title"],32)
	Style.fill(title)
	header.add_child(title)
	var back := Style.button(words["common.back"])
	back.name = "CloseRecipes"
	back.pressed.connect(dismissed.emit)
	header.add_child(back)
	_message = Style.label("",21,Style.DIM)
	_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_message)
	resized.connect(_fit)
	_fit()
	if saving: _name_entry(body,cards)
	else: _browse(body)

func _fit() -> void:
	var width := minf(880 if _saving else 1050, size.x-48)
	_sheet.custom_minimum_size = Vector2(width,0 if _saving else minf(1180 if size.y>size.x else 780,size.y-64))

func _name_entry(body: VBoxContainer, cards: Dictionary) -> void:
	_message.text = _words["recipe.save_hint" if _source.ready else "recipe.incomplete"]
	_title = LineEdit.new()
	_title.name = "RecipeName"
	_title.placeholder_text = _words["recipe.name"]
	_title.max_length = 36
	_title.custom_minimum_size.y = 70
	_title.add_theme_font_size_override("font_size",26)
	_title.add_theme_color_override("font_color",Color.WHITE)
	_title.add_theme_color_override("caret_color",Style.SUN)
	var input := Style.panel(Color("133654"),10)
	input.set_content_margin_all(15)
	_title.add_theme_stylebox_override("normal",input)
	_title.add_theme_stylebox_override("focus",Style.panel(Color.TRANSPARENT))
	body.add_child(_title)
	_title.text = _source.name if _source.local else _words["recipe.copy_name"].format({"title":_source.name})
	if _source.id.begins_with("draft:"): _title.text = ""
	if _source.main.size()+_source.extra.size(): _covers(body,cards)
	var row := Style.row(body)
	var counts := Style.label(_words["recipe.stats"].format({"main":_source.main.size(),
		"extra":_source.extra.size(),"side":_source.side.size()}),21,Style.BLUE)
	Style.fill(counts)
	row.add_child(counts)
	_accept = Style.button("",true)
	_accept.name = "SaveRecipe"
	_accept.pressed.connect(_save)
	row.add_child(_accept)
	_title.text_submitted.connect(func(_value: String): _save())
	_title.text_changed.connect(_refresh)
	_refresh(_title.text)
	_title.grab_focus.call_deferred()
	_title.select_all.call_deferred()

func _covers(body: VBoxContainer, cards: Dictionary) -> void:
	body.add_child(Style.label(_words["recipe.covers"],19,Style.BLUE))
	var scroll := ScrollContainer.new()
	scroll.follow_focus = true
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.custom_minimum_size.y = 152
	body.add_child(scroll)
	var row := Style.row(scroll,8)
	for id: int in _source.main + _source.extra:
		if _thumbnails.has(id): continue
		var tile := Button.new()
		tile.name = "Cover_"+str(id)
		tile.tooltip_text = cards[id].name
		tile.accessibility_name = tile.tooltip_text
		tile.custom_minimum_size = Vector2(96,130)
		tile.pressed.connect(_pick.bind(id))
		tile.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		row.add_child(tile)
		var pic := Thumbnail.new()
		pic.setup(cards[id])
		tile.add_child(pic)
		pic.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT,Control.PRESET_MODE_MINSIZE,4)
		var badge := Style.label("",18)
		badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		badge.size = Vector2(31,30)
		badge.add_theme_stylebox_override("normal",Style.panel(Style.SUN,4))
		tile.add_child(badge)
		_thumbnails[id] = [tile,badge]
	_refresh_covers()

func _pick(id: int) -> void:
	var result: Dictionary = _edit.call(_source.revision,"pickup",id,"","")
	if result.has("error"):
		_problem(result.error)
		return
	_source = result
	edited.emit(result)
	_refresh_covers()

func _refresh_covers() -> void:
	for id: int in _thumbnails:
		var tile: Button = _thumbnails[id][0]
		var badge: Label = _thumbnails[id][1]
		var index: int = _source.pickups.find(id)
		badge.visible = index>=0
		badge.text = str(index+1)
		var background := Style.panel(Style.SUN if index>=0 else Color("779cbe"),6)
		tile.add_theme_stylebox_override("normal",background)
		tile.add_theme_stylebox_override("hover",Style.panel(Style.BLUE,6))

func _refresh(value: String) -> void:
	var trimmed := value.strip_edges()
	_accept.disabled = trimmed.is_empty()
	_accept.text = _words["recipe.update" if _source.local and trimmed==_source.name else "recipe.save_as"]

func _save() -> void:
	if not _accept.disabled: _apply("save",_title.text)

func _browse(body: VBoxContainer) -> void:
	var library: Dictionary = _edit.call(_source.revision,"recipes",0,"","")
	if library.has("error"):
		_problem(library.error)
		find_child("CloseRecipes",true,false).grab_focus.call_deferred()
		return
	_message.text = _words["recipe.browse"]
	if library.unavailable: _message.text = _words["recipe.unavailable"].format({"n":library.unavailable})
	var scroll := ScrollContainer.new()
	scroll.name = "RecipeList"
	scroll.follow_focus = true
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Style.fill(scroll,true)
	body.add_child(scroll)
	var list := Style.column(scroll,10)
	Style.fill(list)
	var selected: Button
	for i in library.entries.size():
		var entry: Dictionary = library.entries[i]
		var current: bool = entry.id == _source.id
		var row := Style.button("",current)
		row.name = "Recipe_%s" % i
		row.custom_minimum_size.y = 98
		row.pressed.connect(_apply.bind("open",entry.id))
		list.add_child(row)
		_row_contents(row,entry,current)
		if current: selected = row
	var footer := Style.row(body)
	var blank := Style.button(_words["recipe.resume" if library.blank_dirty else "recipe.new"])
	blank.name = "EmptyRecipe"
	blank.pressed.connect(_apply.bind("new",""))
	Style.fill(blank)
	footer.add_child(blank)
	var reset := Style.button(_words["recipe.restore"])
	reset.name = "RestoreRecipe"
	reset.disabled = not _source.dirty
	reset.pressed.connect(_apply.bind("reset",""))
	footer.add_child(reset)
	var focus := selected if selected else blank
	focus.grab_focus.call_deferred()
	await get_tree().process_frame
	if is_inside_tree() and selected:
		scroll.ensure_control_visible.call_deferred(selected)

func _row_contents(button: Button, entry: Dictionary, selected: bool) -> void:
	var pad := Style.pad(button,16,8)
	pad.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var line := Style.row(pad,20)
	var fan := Control.new()
	fan.custom_minimum_size.x = 126
	line.add_child(fan)
	var paths: PackedStringArray = entry.covers if entry.covers.size() else PackedStringArray([entry.art])
	for i in paths.size():
		if paths[i].is_empty(): continue
		var art := TextureRect.new()
		art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		art.texture = load(paths[i])
		var offset := i-(paths.size()-1)*0.5
		art.size = Vector2(56,73)
		art.pivot_offset = art.size/2
		art.rotation = offset*0.16
		art.position = Vector2(35+offset*33,3+absf(offset)*4)
		fan.add_child(art)
	var labels := Style.column(line,3)
	Style.fill(labels)
	var title := Style.label(entry.name,24,Color.WHITE if selected else Style.INK)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	labels.add_child(title)
	labels.add_child(Style.label(_words["recipe.stats"].format(entry),19,Color("d4f4ff") if selected else Style.DIM))
	var status := "recipe.saved" if entry.local else "recipe.preset"
	if not entry.ready: status = "recipe.pending"
	if entry.dirty: status = "recipe.draft"
	line.add_child(Style.label(_words[status],21,Style.SUN if selected else Style.BLUE))

func _apply(action: String, text: String) -> void:
	var result: Dictionary = _edit.call(_source.revision,action,0,"",text)
	if result.has("error"): _problem(result.error)
	else: applied.emit(result)

func _problem(key: String) -> void:
	_message.text = _words.get(key,_words["error.draft_action"])
	_message.add_theme_color_override("font_color",Color("9b2442"))
