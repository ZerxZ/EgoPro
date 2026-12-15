extends HBoxContainer
## 选目录只载入候选项。加载失败保持禁用，不能悄悄用原阵容开局。

signal changed(local: bool, choices: Array)

const Formation := preload("../formation/formation.gd")
const HUD := preload("../match/chrome.gd")
const Style := preload("res://generated/egogui/skin.gd")

var directory := ""
var active := false
var busy := false
var blocked: bool:
	get:
		return _toggle.button_pressed and not active
var decks: Array = []
var _words: Dictionary
var _request: Callable
var _poll := Timer.new()
var _toggle: Button
var _folder: Button
var _status: Label
var _detail: Label
var _pool_title: String

func setup(model: Dictionary, request: Callable) -> void:
	_words = model.text
	var available: Array = model.decks.filter(func(deck: Dictionary): return not deck.has("issue"))
	_pool_title = _words["arena.mixed"].format({"count":available.size()})
	if model.get("roster_issue","")!="": _pool_title = _words[model.roster_issue]
	_request = request
	directory = model.get("ygopro2_root","")
	add_theme_constant_override("separation",10)
	size_flags_vertical = SIZE_SHRINK_CENTER
	_toggle = HUD.button(self,"YgoPro2",_words["arena.local_source"],_switch,false,60)
	_toggle.toggle_mode = true
	_toggle.custom_minimum_size.x = 184
	_toggle.tooltip_text = _words["arena.local_toggle"]
	_toggle.icon = preload("res://generated/starcity/art/icons/square-stack.svg")
	_folder = HUD.button(self,"YgoPro2Folder","",_browse,false,60)
	_folder.custom_minimum_size.x = 64
	_folder.icon = preload("res://generated/starcity/art/icons/folder-open.svg")
	_folder.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_folder.accessibility_name = _words["arena.local_folder"]
	for button in [_toggle,_folder]:
		Formation.paint(button,"tab" if button==_toggle else "tool")
	var labels := Style.column(self,2)
	labels.alignment = BoxContainer.ALIGNMENT_CENTER
	Style.fill(labels)
	_status = Style.label("",20,HUD.FOREGROUND)
	_status.name = "YgoPro2Status"
	_detail = Style.label("",17,HUD.Palette.muted())
	for line in [_status,_detail]:
		line.mouse_filter = MOUSE_FILTER_PASS
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		labels.add_child(line)
	_poll.wait_time = 0.1
	_poll.timeout.connect(_read)
	add_child(_poll)
	_show_status(_pool_title)

func _show_status(message: String, ink := HUD.FOREGROUND) -> void:
	_status.text = message
	_status.tooltip_text = message
	_status.add_theme_color_override("font_color",HUD.Palette.accent() if ink!=HUD.GOLD else Color("ad3c5a") if HUD.Palette.ink()!=Color.WHITE else HUD.GOLD)
	_detail.text = directory
	_detail.tooltip_text = directory
	_detail.visible = _toggle.button_pressed and not directory.is_empty()
	_folder.tooltip_text = _words["arena.local_folder"]+"\n"+directory

func _browse() -> void:
	var picker := FileDialog.new()
	picker.access = FileDialog.ACCESS_FILESYSTEM
	picker.file_mode = FileDialog.FILE_MODE_OPEN_DIR
	picker.title = _words["arena.local_folder"]
	picker.use_native_dialog = true
	if not directory.is_empty(): picker.current_dir = directory
	picker.dir_selected.connect(_load_directory)
	picker.dir_selected.connect(picker.queue_free.unbind(1))
	picker.canceled.connect(picker.queue_free)
	picker.canceled.connect(_folder.grab_focus)
	add_child(picker)
	picker.popup_centered_ratio(0.8)

func _switch() -> void:
	if _toggle.button_pressed:
		_load_directory(directory)
		return
	_poll.stop()
	_request.call("clear","")
	busy = false
	active = false
	decks = []
	_show_status(_pool_title)
	changed.emit(false,decks)

func _load_directory(path: String) -> void:
	_poll.stop()
	directory = path
	_toggle.set_pressed_no_signal(true)
	active = false
	busy = true
	decks = []
	_show_status(_words["arena.local_loading"],HUD.LIGHT)
	changed.emit(true,decks)
	_receive(_request.call("load",path))

func _read() -> void:
	_receive(_request.call("poll",""))

func _receive(result: Dictionary) -> void:
	if result.get("state")=="loading":
		if _poll.is_stopped(): _poll.start()
		return
	_poll.stop()
	busy = false
	if result.get("state")!="ready" or result.get("decks",[]).is_empty():
		_show_status(_words.get(result.get("error","arena.local_empty"),_words["arena.local_invalid"]),HUD.GOLD)
		changed.emit(true,decks)
		return
	directory = result.directory
	decks = result.decks
	active = true
	var summary: String = _words["arena.local_ready"].format({"count":decks.size()})
	if result.skipped>0:
		summary += "    ·    "+_words["arena.local_skipped"].format({"count":result.skipped})
	_show_status(summary,HUD.LIGHT)
	changed.emit(true,decks)
