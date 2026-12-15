extends VBoxContainer
## 只在玩家进入客户端卡组后读已确认的来源。打开使用宿主发来的目录序号，过滤不改变序号。

signal applied(draft: Dictionary)
signal dismissed

const Style := preload("res://generated/egogui/skin.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Grid := preload("res://generated/egogui/decks/recipe_grid.gd")
const CLIENTS := ["all","mdpro","ygopro","ygopro2","master"]
const ACCENTS := {"mdpro":Ui.CYAN,"ygopro":Color("55e4ba"),"ygopro2":Ui.VIOLET,"master":Ui.GOLD}

var _words: Dictionary
var _edit: Callable
var _revision: int
var _entries: Array = []
var _matches: Array[Dictionary] = []
var _tabs: Dictionary[String,Button] = {}
var _selected := "all"
var _active := false
var _personal := false
var _search: LineEdit
var _state: Label
var _scan: Button
var _master: Button
var _poll := Timer.new()
var _scroll := Grid.new()

func setup(words: Dictionary, edit: Callable, revision: int, cover: Callable, personal := false) -> void:
	_personal = personal
	_words = words
	_edit = edit
	_revision = revision
	add_theme_constant_override("separation",14)
	var header := Style.row(self)
	var heading := Style.label(words["recipe.clients"],28,Ui.PAPER)
	header.add_child(heading)
	Style.fill(heading)
	var back := Ui.button(header,"ClientDecksBack",words["recipe.personal"])
	back.pressed.connect(dismissed.emit)
	var tools := Style.row(self,10)
	_search = Ui.entry(tools,"ClientSearch",words["recipe.clients_search"])
	_search.text_changed.connect(_filter.unbind(1))
	_scan = Ui.button(tools,"ClientScan",words["recipe.clients_scan"])
	_scan.icon = preload("res://generated/starcity/art/icons/refresh-cw.svg")
	_scan.pressed.connect(_start)
	_master = Ui.button(tools,"ClientMaster",words["recipe.clients_choose"])
	_master.icon = preload("res://generated/starcity/art/icons/folder-open.svg")
	_master.tooltip_text = words["recipe.clients_directory"]
	_master.pressed.connect(_pick)
	var tabs := Style.row(self,7)
	for id: String in CLIENTS:
		var tab := Ui.button(tabs,"ClientFilter_"+id,_caption(id),false,true)
		tab.pressed.connect(_select.bind(id))
		_tabs[id] = tab
	_state = Style.label("",19,Ui.MUTED)
	_state.name = "ClientStatus"
	_state.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_state)
	_scroll.name = "ClientList"
	add_child(_scroll)
	_scroll.setup("ClientOpen_",cover,_client_tile)
	_poll.wait_time = 0.1
	_poll.timeout.connect(_check)
	add_child(_poll)
	_start()

func _caption(id: String) -> String:
	if id=="all": return _words["workshop.reset"]
	if id=="master": return _words["recipe.clients_master"]
	return _words.get("workshop.local_"+id,_words["workshop.local_source"])

func _pick() -> void:
	var picker := FileDialog.new()
	picker.title = _words["recipe.clients_directory"]
	picker.access = FileDialog.ACCESS_FILESYSTEM
	picker.file_mode = FileDialog.FILE_MODE_OPEN_DIR
	picker.use_native_dialog = true
	picker.dir_selected.connect(_start)
	picker.dir_selected.connect(picker.queue_free.unbind(1))
	picker.canceled.connect(picker.queue_free)
	picker.canceled.connect(_master.grab_focus)
	add_child(picker)
	picker.popup_centered_ratio(0.8)

func _start(path := "") -> void:
	_active = true
	_selected = "all" if path.is_empty() else "master"
	_search.text = ""
	_entries = []
	_filter()
	_show(_edit.call(_revision,"decks_start",0,"",path))
	_search.grab_focus.call_deferred()

func _check() -> void:
	_show(_edit.call(_revision,"decks_poll",0,"",""))

func _show(result: Dictionary) -> void:
	var loading: bool = result.get("state","")=="loading"
	_scan.disabled = loading
	_master.disabled = loading
	if loading:
		_status(_words["recipe.clients_loading"],Ui.CYAN)
		if _poll.is_stopped(): _poll.start()
		return
	_poll.stop()
	if result.has("error"):
		_status(_words[result.error],Ui.WARNING)
		return
	_entries = result.entries
	_filter()

func _select(client: String) -> void:
	_selected = client
	_filter()

func _filter() -> void:
	var query := _search.text.strip_edges()
	var sources := {}
	_matches.clear()
	for item: Dictionary in _entries:
		sources[item.client] = true
		if _selected!="all" and item.client!=_selected: continue
		if not query.is_empty() and item.name.findn(query)<0: continue
		_matches.append(item)
	for id: String in _tabs:
		_tabs[id].disabled = id!="all" and not sources.has(id)
		Ui.select(_tabs[id],id==_selected)
	if _poll.is_stopped():
		if _entries.is_empty(): _status(_words["recipe.clients_empty"],Ui.MUTED)
		elif _matches.is_empty(): _status(_words["workshop.no_result"],Ui.MUTED)
		elif _personal: _status("%d / %d    %s" % [_matches.size(),_entries.size(),_words["personal.import"]],Ui.MUTED)
		else: _status(_words["recipe.clients_count"].format({"n":_matches.size(),"total":_entries.size()}),Ui.MUTED)
	_scroll.display(_matches)

func _status(message: String, ink: Color) -> void:
	_state.text = message
	_state.add_theme_color_override("font_color",ink)

func _client_tile(tile: Button, entry: Dictionary, cards: Array) -> void:
	var source := _caption(entry.client)
	var accent: Color = ACCENTS.get(entry.client,Ui.CYAN)
	var subtitle := "{main}  /  {extra}  /  {side}".format(entry)
	tile.disabled = not entry.error.is_empty()
	if tile.disabled:
		subtitle = _words["recipe.clients_"+str(entry.error)].format(entry)
		accent = Ui.WARNING
	tile.setup(entry.name,cards,accent,"",subtitle)
	tile.set_source(source)
	tile.pressed.connect(_open.bind(entry.index))
	var action: String = subtitle if tile.disabled else _words["recipe.clients_open"]
	tile.accessibility_name = "  ".join([entry.name,source,_words["recipe.stats"].format(entry),action])
	tile.tooltip_text = tile.accessibility_name

func _open(index: int) -> void:
	var result: Dictionary = _edit.call(_revision,"decks_open",index,"","")
	if result.has("error"):
		_status(_words.get(result.error,_words["error.local_decks"]),Ui.WARNING)
		return
	_active = false
	applied.emit(result)

func cancel() -> void:
	_poll.stop()
	if _active and _edit.is_valid(): _edit.call(_revision,"decks_cancel",0,"","")
	_active = false

func _exit_tree() -> void:
	cancel()
