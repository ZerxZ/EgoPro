extends RefCounted

## 两个入口共用同一层焦点锁。只有玩家确认才向故事层发出意图。
signal intent(action: String, data: Dictionary)
const PanelView := preload("invite_panel.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _model: Dictionary
var _canvas: Control
var _source: Control
var _overlay: ColorRect
var _prior_focus: int

func setup(canvas: Control, model: Dictionary) -> void:
	_canvas = canvas
	_model = model

func _mount(view: ColorRect) -> void:
	_source = _canvas.get_viewport().gui_get_focus_owner()
	if not _source: _source = _canvas.find_child("PracticeInvite",true,false) as Control
	_prior_focus = _canvas.focus_behavior_recursive
	_canvas.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_overlay = view
	view.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_ENABLED
	_canvas.add_child(view)
	view.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

func show(actor: String = "") -> void:
	if _overlay or not _model.district.get("invite",{}): return
	var sheet := PanelView.new()
	_mount(sheet)
	sheet.closed.connect(close)
	sheet.chosen.connect(_submit)
	sheet.switched.connect(func(id: String):
		close()
		show(id))
	sheet.setup(_model,actor)

func close() -> bool:
	if not _overlay: return false
	_canvas.focus_behavior_recursive = _prior_focus
	_overlay.hide()
	_overlay.queue_free()
	_overlay = null
	if is_instance_valid(_source) and _source.is_visible_in_tree(): _source.grab_focus()
	return true

func _submit(action: String, data: Dictionary) -> void:
	if close(): intent.emit(action,data)

func forward(action: String, data: Dictionary) -> void:
	if _overlay: return
	if action == "district_wait" and _model.district.get("invite",{}).get("status") == "due":
		_confirm_wait()
	else:
		intent.emit(action,data)

func _confirm_wait() -> void:
	var words: Dictionary = _model.text
	var info: Dictionary = _model.district.invite.duplicate()
	info.next = _model.district.next
	var shade := ColorRect.new()
	shade.color = Color(Palette.night(),.56)
	_mount(shade)
	var center := CenterContainer.new()
	shade.add_child(center)
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.panel(Palette.paper(),14))
	center.add_child(panel)
	var column := Style.column(Style.pad(panel,38,32),22)
	column.add_child(Style.label(words["invite.wait"].format(info),25,Palette.ink()))
	var options := Style.row(column,16)
	var cancel := Style.button(words["common.cancel"])
	cancel.pressed.connect(close)
	options.add_child(cancel)
	var check := Style.button(words["invite.check"],true)
	check.pressed.connect(func():
		close()
		show())
	options.add_child(check)
	var space := Control.new()
	Style.fill(space)
	options.add_child(space)
	var skip := Style.button(words["invite.keep_waiting"].format(info))
	skip.name = "InviteWaitAnyway"
	skip.pressed.connect(_submit.bind("district_wait",{}))
	options.add_child(skip)
	cancel.grab_focus()
