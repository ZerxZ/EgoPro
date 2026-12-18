extends HBoxContainer
## 未提交的勾选只在本次选卡期间存在。筛选不清空其他卡款。

signal changed
signal submitted(lines: String)

const Style := preload("counter_style.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var counts := {}
var remaining := 0
var _capacity := 0
var _words: Dictionary
var _results: Array
var _each: Button
var _clear: Button
var _status: Label
var _submit: Button

func setup(words: Dictionary) -> void:
	_words = words
	add_theme_constant_override("separation",10)
	_each = Style.button(self,"DisplayEach",words["counter.each"],_one_each)
	_clear = Style.button(self,"DisplayClear",words["counter.clear"],_reset)
	_status = Skylight.label("",19,Palette.ink())
	_status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_status)
	add_child(_status)
	_submit = Style.button(self,"DisplaySubmit","",_send)
	Style.paint(_submit,false,true)

func start(free: int) -> void:
	counts.clear()
	_capacity = free
	remaining = free

func show_results(rows: Array) -> void:
	_results = rows
	_refresh()

func set_amount(item: Dictionary, amount: int) -> void:
	var limit := mini(item.available,remaining+int(counts.get(item.key,0)))
	var value := clampi(amount,0,limit)
	if value: counts[item.key] = value
	else: counts.erase(item.key)
	_refresh()
	changed.emit()

func _one_each() -> void:
	var room := remaining
	for item: Dictionary in _results:
		if room <= 0: break
		if item.available > 0 and not counts.has(item.key):
			counts[item.key] = 1
			room -= 1
	_refresh()
	changed.emit()

func _reset() -> void:
	counts.clear()
	_refresh()
	changed.emit()

func _refresh() -> void:
	remaining = _capacity
	for count: int in counts.values(): remaining -= count
	_each.disabled = remaining == 0 or not _results.any(
			func(item): return item.available > 0 and not counts.has(item.key))
	_clear.disabled = counts.is_empty()
	_status.text = _words["counter.remaining"].format({"kinds":counts.size(),"free":remaining})
	_submit.disabled = counts.is_empty()
	_submit.text = _words["counter.submit"].format({"count":_capacity-remaining})
	if is_visible_in_tree() and not get_viewport().gui_get_focus_owner():
		if not _submit.disabled: _submit.grab_focus()
		elif not _each.disabled: _each.grab_focus()

func _send() -> void:
	var lines := PackedStringArray()
	for key: String in counts: lines.append(key+":"+str(counts[key]))
	if not lines.is_empty(): submitted.emit(",".join(lines))
