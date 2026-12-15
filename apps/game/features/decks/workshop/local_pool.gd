extends HBoxContainer
## 本地库仅取当前页，筛选交给索引。卡位、滚动与手势统一由右栏管理。

signal changed

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("editor_style.gd")
const KINDS := ["","monster","spell","trap"]

var query := ""
var page := 0
var cards: Array[Dictionary] = []
var empty_key := "workshop.no_result"
var _kind := ""
var _request: Callable
var _count: Label
var _count_format: String
var _total := 0
var _kinds: HBoxContainer
var _tabs: Array[Button] = []
var _before: Button
var _after: Button
var _number: Label
var _delay := Timer.new()
var _dirty := true

func setup(entry: Control, tools: Control, words: Dictionary, request: Callable) -> void:
	_request = request
	_count_format = words["workshop.local_count"]
	_count = Skylight.label("",17,Ui.MUTED)
	entry.add_child(_count)
	_kinds = Skylight.row(tools,4)
	Skylight.fill(_kinds)
	_kinds.size_flags_stretch_ratio = 4
	tools.move_child(_kinds,0)
	for kind: String in KINDS:
		var title: String = words["workshop.reset" if kind.is_empty() else "workshop.stat_"+kind]
		var tab := Ui.button(_kinds,"LocalPool"+("All" if kind.is_empty() else kind.capitalize()),title,false,true)
		tab.pressed.connect(_filter.bind(kind))
		_tabs.append(tab)
	_before = Ui.button(self,"LocalPoolPrev",words["workshop.ban_page_before"],false,true)
	_before.pressed.connect(_turn.bind(-1))
	_number = Skylight.label("",19,Ui.PAPER)
	_number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_number)
	add_child(_number)
	_after = Ui.button(self,"LocalPoolNext",words["workshop.ban_page_after"],false,true)
	_after.pressed.connect(_turn.bind(1))
	_delay.one_shot = true
	_delay.wait_time = 0.15
	_delay.timeout.connect(changed.emit)
	add_child(_delay)
	activate(false)

func activate(enabled: bool) -> void:
	visible = enabled
	_count.visible = enabled
	_kinds.visible = enabled
	if not enabled: _delay.stop()

func edit(value: String) -> void:
	query = value
	page = 0
	_dirty = true
	_count.modulate.a = 0.4
	_number.modulate.a = 0.4
	_before.disabled = true
	_after.disabled = true
	_delay.start()

func submit(value: String) -> void:
	if value!=query: edit(value)
	_delay.stop()
	changed.emit()
	_tabs[KINDS.find(_kind)].grab_focus.call_deferred()

func reset() -> void:
	query = ""
	_filter("")

func _filter(kind: String) -> void:
	_kind = kind
	page = 0
	_delay.stop()
	invalidate()
	changed.emit()

func _turn(step: int) -> void:
	if not _delay.is_stopped(): return
	page += step
	invalidate()
	changed.emit()
	if _before.disabled and _after.disabled: _tabs[KINDS.find(_kind)].grab_focus()
	elif step<0 and _before.disabled: _after.grab_focus()
	elif step>0 and _after.disabled: _before.grab_focus()

func invalidate() -> void:
	_dirty = true

func clear_catalog() -> void:
	_delay.stop()
	cards.clear()
	page = 0
	query = ""
	_kind = ""
	_dirty = true

func read_page() -> bool:
	if not _delay.is_stopped(): return false
	if not _dirty: return true
	_dirty = false
	var result: Dictionary = _request.call("local_search",page,_kind,query.strip_edges())
	page = result.get("page",0)
	var pages: int = result.get("pages",0)
	var matches: int = result.get("total",0)
	if _kind.is_empty() and query.strip_edges().is_empty(): _total = matches
	_count.modulate.a = 1.0
	_number.modulate.a = 1.0
	_count.text = _count_format.format({"matches":matches,"total":_total})
	_number.text = "" if matches==0 else "%d  /  %d" % [page+1,pages]
	_before.disabled = page<=0
	_after.disabled = page+1>=pages
	for i in KINDS.size(): Ui.select(_tabs[i],KINDS[i]==_kind)
	empty_key = result.get("error","workshop.no_result")
	cards.assign(result.get("cards",[]))
	return true

func card(code: int) -> Dictionary:
	if _dirty: return {}
	for item in cards:
		if item.id==code: return item
	return {}
