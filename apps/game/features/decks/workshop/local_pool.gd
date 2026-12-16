extends Node
## 右栏只保留检索条件。滚动区域与内置卡池共用同一组可见卡位。

signal changed

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("res://generated/egogui/decks/editor_style.gd")
const Results := preload("local_results.gd")
const KINDS := ["","monster","spell","trap"]

var results := Results.new()
var catalog := Results.new()
var _catalog_key := ""
var query := ""
var _kind := ""
var _request: Callable
var _count: Label
var _count_format: String
var _total := 0
var _kinds: HBoxContainer
var _tabs: Array[Button] = []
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
	_delay.one_shot = true
	_delay.wait_time = 0.15
	_delay.timeout.connect(changed.emit)
	add_child(_delay)
	activate(false)

func activate(enabled: bool) -> void:
	_count.visible = enabled
	_kinds.visible = enabled
	if not enabled: _delay.stop()

func bookmark() -> Dictionary:
	return {"query":query,"kind":_kind}

func restore(state: Dictionary) -> void:
	_delay.stop()
	query = state.query
	_kind = state.kind
	invalidate()

func edit(value: String) -> void:
	query = value
	_dirty = true
	queue_search()

func queue_search() -> void:
	_count.modulate.a = 0.4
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
	_delay.stop()
	invalidate()
	changed.emit()

func invalidate() -> void:
	_dirty = true
	results.invalidate()
	_catalog_key = ""
	catalog.invalidate()

func clear_catalog() -> void:
	_delay.stop()
	_count.hide()
	query = ""
	_kind = ""
	_total = 0
	invalidate()

func refresh_catalog(value: String, filters: Dictionary, order: String, limit: int, package_size: int) -> bool:
	_delay.stop()
	var options := filters.duplicate()
	options.query = value.strip_edges()
	options["sort"] = order
	options.limit = limit
	var key := JSON.stringify(options)
	var changed_query := _catalog_key!=key
	if changed_query:
		_catalog_key = key
		catalog.search(_request,"catalog",key)
		_total = catalog.local_total
	_count.modulate.a = 1.0
	_count.visible = catalog.total!=package_size+_total
	_count.text = _count_format.format({"matches":catalog.total,"total":package_size+_total})
	return changed_query

func catalog_size(package_size: int) -> int:
	return package_size+_total

func refresh() -> bool:
	if not _delay.is_stopped(): return false
	if not _dirty: return true
	_dirty = false
	results.search(_request,_kind,query)
	if _kind.is_empty() and query.strip_edges().is_empty(): _total = results.total
	_count.modulate.a = 1.0
	_count.text = _count_format.format({"matches":results.total,"total":_total})
	for i in KINDS.size(): Ui.select(_tabs[i],KINDS[i]==_kind)
	return true
