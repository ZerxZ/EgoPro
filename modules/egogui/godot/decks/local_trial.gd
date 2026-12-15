extends "editor_sheet.gd"
## 仅本局授权。加载卡库或浏览配方不会触发脚本读取。
signal accepted

var _edit: Callable
var _revision: int
var _index := -1
var _buttons := {}
var _notice: Label
var _start: Button
var _poll := Timer.new()
var _accepted := false
var _match: Callable

func setup_match(text: Dictionary, request: Callable) -> void:
	add_child(_poll)
	_match = request
	var options := _call("trial_sources")
	open_sheet(text,"prep.approve","TrialBack")
	resized.connect(_size_panel)
	_size_panel()
	var teams: PackedStringArray = options.get("teams",PackedStringArray())
	var half := teams.size() >> 1
	if half>0:
		_line(words["arena.team_a"]+"    "+"  /  ".join(teams.slice(0,half)),Ui.CYAN,22)
		_line(words["arena.team_b"]+"    "+"  /  ".join(teams.slice(half)),Ui.PAPER,22)
	_options(options)

func setup(text: Dictionary, edit: Callable, draft: Dictionary) -> void:
	add_child(_poll)
	_edit = edit
	_revision = draft.revision
	var options := _call("trial_sources")
	open_sheet(text,"trial.story" if options.get("story",false) else "trial.title","TrialBack")
	resized.connect(_size_panel)
	_size_panel()
	_line(draft.name,Ui.CYAN,26)
	_line(words["recipe.stats"].format({"main":draft.main.size(),"extra":draft.extra.size(),"side":draft.side.size()}),Ui.MUTED)
	_options(options)

func _options(options: Dictionary) -> void:
	if options.has("error"):
		_line(words[options.error],Ui.WARNING)
		return
	if options.story: _line(words["trial.first"],Ui.GOLD)
	if options.count:
		if options.sources.is_empty():
			_line(words["trial.missing"],Ui.GOLD)
			return
		_line(words["trial.origin"].format(options),Ui.PAPER)
		for row: Dictionary in options.sources:
			var folder: String = words["trial.default"] if row.directory.is_empty() else row.directory
			var detail: String = words["trial.incomplete"].format({"count":row.missing}) if row.missing else folder
			if not row.missing and row.series:
				detail = words["trial.series"].format({"count":row.series})+"    ·    "+folder
			var btn := Ui.button(content,"Trial_"+row.client,words["workshop.local_"+row.client]+"    ·    "+detail)
			btn.custom_minimum_size.y = 56
			btn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			btn.tooltip_text = folder
			if row.missing:
				btn.disabled = true
				continue
			btn.pressed.connect(_select.bind(row.index))
			_buttons[row.index] = btn
		if _buttons.is_empty():
			_line(words["trial.no_source"],Ui.GOLD)
			return
		_select(_buttons.keys()[0])
		_line(words["trial.confirm"],Ui.GOLD)
	else: _line(words["trial.none"],Ui.MUTED)
	_notice = _line("",Ui.WARNING)
	_start = Ui.button(body,"TrialStart",words["trial.start"],true)
	_start.custom_minimum_size.y = 64
	_start.pressed.connect(_begin)
	_poll.wait_time = 0.06
	_poll.timeout.connect(func(): _update(_call("trial_poll")))

func _size_panel() -> void:
	_panel.custom_minimum_size = Vector2(minf(size.x-54.0,896.0),minf(size.y-60.0,710.0))

func _line(value: String, tint: Color, font_size := 21) -> Label:
	var label := Skylight.label(value,font_size,tint)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	content.add_child(label)
	return label

func _select(index: int) -> void:
	_index = index
	for id in _buttons: Ui.select(_buttons[id],id==index)

func _call(action: String) -> Dictionary:
	if _match.is_valid(): return _match.call(action,_index)
	return _edit.call(_revision,action,_index,"","")

func _begin() -> void:
	_start.disabled = true
	for btn: Button in _buttons.values(): btn.disabled = true
	_update(_call("trial_prepare"))

func _update(result: Dictionary) -> void:
	if result.get("state","")=="loading":
		_start.text = words["trial.wait"]
		_notice.text = ""
		_poll.start()
		return
	_poll.stop()
	if result.get("state","")=="ready":
		_accepted = true
		accepted.emit()
		return
	_notice.text = words[result.get("error","trial.mismatch")]
	_start.text = words["trial.start"]
	_start.disabled = false
	for btn: Button in _buttons.values(): btn.disabled = false

func close() -> void:
	_poll.stop()
	if not _accepted: _call("trial_cancel")
	super.close()
