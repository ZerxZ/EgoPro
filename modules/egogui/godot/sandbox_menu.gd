extends ColorRect

## 菜单与确认都只在当前页上显示。只有确认按钮能发出离开请求。
signal assets_requested
signal dismissed
signal confirmed

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Play := preload("res://generated/starcity/art/icons/play.svg")
const Exit := preload("res://generated/starcity/art/icons/return_route.svg")
const Save := preload("res://generated/starcity/art/icons/save.svg")

var _words: Dictionary
var _source: Control
var _parent_focus: int
var _panel: PanelContainer
var _trigger: Button
var _has_cart := false

static func trigger(caption: String, on_open: Callable) -> Button:
	var button := Style.button(caption,true)
	button.name = "SandboxMenu"
	button.accessibility_name = caption
	Style.line_icon(button,preload("res://generated/starcity/art/icons/menu.svg"),26)
	button.pressed.connect(on_open)
	return button

func setup(model: Dictionary, signing := false) -> void:
	name = "SandboxOverlay"
	_words = model.text
	_has_cart = model.get("pending_cart",false)
	_source = get_viewport().gui_get_focus_owner()
	var workspace := get_parent() as Control
	_parent_focus = workspace.focus_behavior_recursive
	focus_behavior_recursive = Control.FOCUS_BEHAVIOR_ENABLED
	workspace.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if signing:
		_ask(true)
		return

	color = Color(Palette.night(),.36)
	_panel = PanelContainer.new()
	_panel.mouse_filter = MOUSE_FILTER_STOP
	add_child(_panel)
	# 对齐入口右缘。Esc 打开时，已有焦点可能在家具或地图上。
	var origin := workspace.find_child("SandboxMenu",true,false) as Button
	var inset := Vector2(30,102)
	if origin and origin.is_visible_in_tree():
		# 只提升入口的绘制顺序。点击仍由遮罩接收，防止点到后面的地点按钮。
		_trigger = origin
		_trigger.z_index += 1
		var corner := get_global_transform().affine_inverse() * origin.get_global_rect().end
		inset = Vector2(maxf(12,size.x-corner.x),corner.y+16)
	_panel.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_panel.grow_horizontal = GROW_DIRECTION_BEGIN
	_panel.offset_right = -inset.x
	_panel.offset_left = -inset.x
	_panel.offset_top = inset.y
	_panel.offset_bottom = inset.y
	_panel.custom_minimum_size.x = 322
	_panel.add_theme_stylebox_override("panel",Style.sheet())
	var list := Style.column(Style.pad(_panel,20,20),15)
	var state := Style.row(list,10)
	var icon := TextureRect.new()
	icon.texture = Save
	icon.modulate = Palette.accent()
	icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	state.add_child(icon)
	var saved := Style.label(_words["city.saved"],20,Palette.accent())
	Style.fill(saved)
	state.add_child(saved)
	state.add_child(Style.label(_words["city.day"].format(model),20,Palette.muted()))
	var resume := _button(list,"ResumeSandbox","city.resume",dismiss,true)
	Style.line_icon(resume,Play,24)
	if model.has("district") and model.has("estate"):
		var assets := _button(list,"ManageEstate","estate.menu",func():
			dismiss()
			assets_requested.emit())
		Style.line_icon(assets,preload("res://generated/starcity/art/icons/store.svg"),24)
	var leave := _button(list,"ReturnMain","city.return",_ask.bind(false))
	Style.line_icon(leave,Exit,24)
	resume.grab_focus()

func _button(parent: Control, id: String, key: String, action: Callable, primary := false) -> Button:
	var button := Style.button(_words[key],primary)
	button.name = id
	button.custom_minimum_size.y = 70
	parent.add_child(button)
	Style.fill(button)
	button.pressed.connect(action)
	return button

func _release_trigger() -> void:
	if is_instance_valid(_trigger):
		_trigger.z_index -= 1
	_trigger = null

func _ask(signing: bool) -> void:
	_release_trigger()
	if _panel:
		_panel.hide()
		_panel.queue_free()
	color = Color(Palette.night(),.60)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_panel = PanelContainer.new()
	_panel.mouse_filter = MOUSE_FILTER_STOP
	_panel.custom_minimum_size.x = 664
	_panel.add_theme_stylebox_override("panel",Style.sheet())
	center.add_child(_panel)
	var column := Style.column(Style.pad(_panel,40,34),24)
	var title := Style.label(_words["city.return_ask"],32,Palette.ink())
	title.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	column.add_child(title)
	var detail := Style.label(_words["city.return_intro" if signing else "city.return_hint"],24,Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)
	if _has_cart:
		var warning := Style.label(_words["city.return_cart"],23,Palette.ink())
		warning.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		column.add_child(warning)
	var row := Style.row(column,24)
	var cancel := _button(row,"CancelReturn","common.cancel",dismiss,true)
	_button(row,"ConfirmReturn","city.return_accept",confirmed.emit)
	cancel.grab_focus()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		accept_event()
		dismiss()

func dismiss() -> void:
	_release_trigger()
	hide()
	(get_parent() as Control).focus_behavior_recursive = _parent_focus
	if is_instance_valid(_source) and _source.is_visible_in_tree():
		_source.grab_focus()
	queue_free()
	dismissed.emit()
