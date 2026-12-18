extends RefCounted

## 覆盖当前安全画布，离开后仍保留原来的场景与键盘焦点。
signal chosen(action: String, data: Dictionary)

var _surface: Control
var _source: Control
var _prior: int
var _overlay: Control

func show(canvas: Control, model: Dictionary) -> void:
	if _overlay: return
	_surface = canvas
	_prior = canvas.focus_behavior_recursive
	_source = canvas.get_viewport().gui_get_focus_owner()
	canvas.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	if model.has("warehouse"):
		_overlay = preload("basement.gd").new()
	else:
		_overlay = preload("estate_panel.gd").new()
	canvas.add_child(_overlay)
	_overlay.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_ENABLED
	_overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_overlay.closed.connect(_close)
	_overlay.chosen.connect(chosen.emit)
	_overlay.setup(model)

func cancel() -> bool:
	if not _overlay: return false
	if not _overlay.cancel(): _close()
	return true

func _close() -> void:
	_overlay.hide()
	_overlay.queue_free()
	_overlay = null
	_surface.focus_behavior_recursive = _prior
	if not is_instance_valid(_source):
		_source = _surface.find_child("OpenBasement",true,false) as Control
	if is_instance_valid(_source) and _source.is_visible_in_tree(): _source.grab_focus()
