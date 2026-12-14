extends "res://frontend/rpg/stage_panel.gd"
## 只读通讯记录，不提供再次执行历史选项的入口。
signal closed
var _scroll_view: ScrollContainer
var _lines: Array


func invalidate() -> void:
	_lines.clear()


func refresh(colors: Dictionary, zoom: float, safe: Vector4) -> void:
	var current := _scroll_view.scroll_vertical if is_instance_valid(_scroll_view) else 0
	_c = colors
	_scale = zoom
	color = _c.canvas
	_setup_font()
	var dim := get_parent_control().size
	var factor := clampf(dim.y / dim.x, 1.0, 2.0)
	scale = Vector2.ONE * factor
	size = dim / factor
	safe /= factor
	for child in get_children():
		remove_child(child)
		child.queue_free()
	var margin := MarginContainer.new()
	add_child(margin)
	margin.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for i in 4:
		var side: String = ["left", "top", "right", "bottom"][i]
		var pad := maxf(20, (size.x - 1100) / 2) if i % 2 == 0 else 24.0
		margin.add_theme_constant_override("margin_" + side, ceili(pad + safe[i]))
	var box := _column(margin, 18)
	var bar := _bar(box)
	_label(bar, BackendBridge.ui_text("circuit.correspondence"), 26, _c.ink, true)
	var back := _button(bar, BackendBridge.ui_text("circuit.thread"), close, true)
	back.custom_minimum_size.x = minf(200 * _scale, size.x * 0.4)
	back.size_flags_horizontal = SIZE_SHRINK_END
	var scroll := _scroll(box)
	var flow := _column(scroll, 20)
	_scroll_view = scroll
	if _lines.is_empty(): _lines = BackendBridge.circuit_history()
	for line: Dictionary in _lines:
		_line(flow, line)
	back.grab_focus()
	scroll.set_deferred("scroll_vertical", current)


func _line(flow: Control, line: Dictionary) -> void:
	var row := _bar(flow)
	var spacer := Control.new()
	spacer.size_flags_horizontal = SIZE_EXPAND_FILL
	spacer.size_flags_stretch_ratio = 0.20
	if line.sent: row.add_child(spacer)
	var entry := _column(row, 6)
	var heading := _label(entry, line.name + "     " + line.date, 16, _c.muted, true, true)
	if line.sent: heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var bubble := PanelContainer.new()
	entry.add_child(bubble)
	var fill := StageSkin.box(_c.primary if line.sent else _c.paper, _c.line, 1, 10)
	fill.set_content_margin_all(18)
	bubble.add_theme_stylebox_override("panel", fill)
	_label(bubble, line.body, 20, _c.on_primary if line.sent else _c.ink, false, true)
	if not line.sent: row.add_child(spacer)


func close() -> void:
	hide()
	closed.emit()
	queue_free()
