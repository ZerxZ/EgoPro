extends CenterContainer

signal applied(draft: Dictionary)
signal edited(draft: Dictionary)
signal dismissed

const Style := preload("res://generated/egogui/skin.gd")
const Thumbnail := preload("thumbnail.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Clients := preload("local_recipes.gd")
const Grid := preload("res://generated/egogui/decks/recipe_grid.gd")
var _words: Dictionary
var _source: Dictionary
var _edit: Callable
var _sheet: PanelContainer
var _message: Label
var _title: LineEdit
var _accept: Button
var _saving: bool
var _thumbnails := {}
var _cover: Callable
var _body: VBoxContainer
var _clients: Clients
var _client_button: Button

func setup(words: Dictionary, edit: Callable, draft: Dictionary, saving: bool, cards: Dictionary, cover: Callable) -> void:
	_words = words
	_edit = edit
	_cover = cover
	_source = draft
	_saving = saving
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_sheet = PanelContainer.new()
	add_child(_sheet)
	_sheet.add_theme_stylebox_override("panel",Ui.pane(0,0.99))
	var body := Style.column(Style.pad(_sheet,28,22),18)
	_body = body
	var header := Style.row(body)
	var title := Style.label(words["recipe.save_title" if saving else "recipe.title"],30,Ui.PAPER)
	Style.fill(title)
	header.add_child(title)
	if not saving and OS.get_name() in ["Windows","macOS","Linux","FreeBSD","OpenBSD","NetBSD","BSD"]:
		_client_button = Ui.button(header,"ClientDecks",words["recipe.clients"],true)
		_client_button.icon = preload("res://generated/starcity/art/icons/folder-open.svg")
		_client_button.tooltip_text = words["recipe.clients_hint" if draft.mounted else "recipe.clients_required"]
		_client_button.pressed.connect(_show_clients)
	var back := Ui.button(header,"CloseRecipes",words["common.back"])
	back.pressed.connect(dismissed.emit)
	_message = Style.label("",21,Ui.MUTED)
	_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_message)
	resized.connect(_fit)
	_fit()
	if saving: _name_entry(body,cards)
	else: _browse(body)

func _show_clients() -> void:
	if not _source.mounted:
		_problem("recipe.clients_required")
		return
	_body.hide()
	_clients = Clients.new()
	_body.get_parent().add_child(_clients)
	_clients.dismissed.connect(close_modal)
	_clients.applied.connect(applied.emit)
	_clients.setup(_words,_edit,_source.revision,_cover,_source.has("owned"))

func close_modal() -> bool:
	if not is_instance_valid(_clients): return false
	_clients.cancel()
	_clients.hide()
	_clients.queue_free()
	_clients = null
	_body.show()
	_client_button.grab_focus.call_deferred()
	return true

func _fit() -> void:
	var width := minf(880 if _saving else 1190,size.x-48)
	_sheet.custom_minimum_size = Vector2(width,0 if _saving else minf(1360 if size.y>size.x else 862,size.y-48))

func _name_entry(body: VBoxContainer, cards: Dictionary) -> void:
	var complete: bool = _source.get("drawable",_source.ready)
	_message.text = _words["recipe.save_hint" if complete else "recipe.incomplete"]
	if _source.external:
		_message.text = _words["recipe.external_hint" if complete else "recipe.external_incomplete"]
	_title = Ui.entry(body,"RecipeName",_words["recipe.name"])
	_title.max_length = 36
	_title.custom_minimum_size.y = 70
	_title.add_theme_font_size_override("font_size",26)
	_title.text = _source.name if _source.local else _words["recipe.copy_name"].format({"title":_source.name})
	if _source.id.begins_with("draft:"):
		_title.text = "" if _source.name==_words["recipe.untitled"] else _source.name
	if _source.main.size()+_source.extra.size(): _covers(body,cards)
	var row := Style.row(body)
	var counts := Style.label(_words["recipe.stats"].format({"main":_source.main.size(),
		"extra":_source.extra.size(),"side":_source.side.size()}),21,Ui.CYAN)
	Style.fill(counts)
	row.add_child(counts)
	_accept = Ui.button(row,"SaveRecipe","",true)
	_accept.custom_minimum_size = Vector2(158,56)
	_accept.pressed.connect(_save)
	_title.text_submitted.connect(func(_value: String): _save())
	_title.text_changed.connect(_refresh)
	_refresh(_title.text)
	_title.grab_focus.call_deferred()
	_title.select_all.call_deferred()

func _covers(body: VBoxContainer, cards: Dictionary) -> void:
	body.add_child(Style.label(_words["recipe.covers"],19,Ui.CYAN))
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
		var badge := Style.label("",18,Ui.Palette.on_gold())
		badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		badge.size = Vector2(31,30)
		badge.add_theme_stylebox_override("normal",Style.panel(Ui.Palette.gold(),4))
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
		var background := Style.panel(Ui.Palette.gold() if index>=0 else Ui.Palette.deep(),6)
		tile.add_theme_stylebox_override("normal",background)
		tile.add_theme_stylebox_override("hover",Style.panel(Ui.Palette.glow(),6))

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
	var personal := _source.has("owned")
	_message.text = _words["personal.import" if personal else "recipe.browse"]
	if library.unavailable: _message.text += " "+_words["recipe.unavailable"].format({"n":library.unavailable})
	var grid := Grid.new()
	grid.name = "RecipeList"
	body.add_child(grid)
	grid.setup("Recipe_",_cover,_recipe_tile)
	var selected := 0 if personal and not library.entries.is_empty() else -1
	if personal and library.entries.is_empty() and _client_button: _message.text += " "+_client_button.tooltip_text
	if not personal:
		for i in library.entries.size():
			if library.entries[i].id==_source.id:
				selected = i
				break
	grid.display(library.entries,selected)
	var footer := Style.row(body)
	var focus: Button
	if not personal:
		var blank := Ui.button(footer,"EmptyRecipe",_words["recipe.resume" if library.blank_dirty else "recipe.new"],false,true)
		blank.pressed.connect(_apply.bind("new",""))
		focus = blank
	var reset := Ui.button(footer,"RestoreRecipe",_words["recipe.restore"],false,personal)
	reset.disabled = not _source.dirty
	reset.pressed.connect(_apply.bind("reset",""))
	if selected<0:
		if not focus: focus = _client_button if _client_button else find_child("CloseRecipes",true,false) as Button
		focus.grab_focus.call_deferred()

func _recipe_tile(tile: Button, entry: Dictionary, cards: Array) -> void:
	var badge := "recipe.saved" if entry.local else "recipe.preset"
	var accent := Ui.VIOLET if entry.local else Ui.CYAN
	if entry.external:
		badge = "recipe.external"
		accent = Ui.KIND_COLORS.spell
	if not entry.complete:
		badge = "recipe.pending"
		accent = Ui.WARNING
	if entry.dirty:
		badge = "recipe.draft"
		accent = Ui.GOLD
	tile.setup(entry.name,cards,accent,_words[badge],"{main}  /  {extra}  /  {side}".format(entry))
	var origin: String = _words["library.mine" if entry.local else "library.base"]
	if not entry.addon.is_empty(): origin = _words["library.addon"].format({"name":entry.addon})
	tile.set_source(origin)
	tile.select(entry.id==_source.id)
	tile.pressed.connect(_apply.bind("open",entry.id))
	tile.accessibility_name = "  ".join([entry.name,origin,_words[badge],_words["recipe.stats"].format(entry)])
	tile.tooltip_text = tile.accessibility_name

func _apply(action: String, text: String) -> void:
	var result: Dictionary = _edit.call(_source.revision,action,0,"",text)
	if result.has("error"): _problem(result.error)
	else: applied.emit(result)

func _problem(key: String) -> void:
	GameSfx.play(self,&"error")
	_message.text = _words.get(key,_words["error.draft_action"])
	_message.add_theme_color_override("font_color",Ui.WARNING)
