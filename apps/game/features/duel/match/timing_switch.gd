extends PanelContainer
## 蓝色选中底始终标示常驻偏好，按住期间另以金色闪电标出实际响应方式。

signal chosen(mode: String)

const UI := preload("chrome.gd")
const Policy := preload("chain_policy.gd")
const Flash := preload("res://generated/starcity/art/icons/zap.svg")
const HEIGHT := 56.0
var _buttons: Dictionary[String, Button] = {}
var _title: Label

func setup(words: Dictionary) -> void:
	name = "TimingSwitch"
	tooltip_text = words["duel.chain_keys"]
	var panel := UI.Style.panel(UI.Palette.night(),6)
	panel.set_content_margin_all(4)
	panel.set_border_width_all(1)
	panel.border_color = Color(UI.Palette.glow(),0.50)
	panel.shadow_color = Color("030e20af")
	panel.shadow_size = 6
	panel.shadow_offset = Vector2(0,3)
	add_theme_stylebox_override("panel",panel)
	var row := UI.Style.row(self,4)
	_title = UI.Style.label(words["duel.timing"],16,UI.Palette.glow())
	_title.clip_text = true
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	row.add_child(_title)
	var group := ButtonGroup.new()
	for mode: String in Policy.MODES:
		var button := UI.button(row,mode.capitalize(),words["duel.timing."+mode],chosen.emit.bind(mode),false,46)
		UI.Style.fill(button)
		button.toggle_mode = true
		button.button_group = group
		button.accessibility_name = words["duel.chain_"+mode]
		button.tooltip_text = button.accessibility_name+"\n"+tooltip_text
		button.add_theme_constant_override("icon_max_width",15)
		button.add_theme_constant_override("h_separation",2)
		button.add_theme_font_size_override("font_size",17)
		_buttons[mode] = button

func arrange(dim: Vector2, full: bool, commands: Rect2) -> void:
	var width := 260.0 if full else minf(commands.size.x,440.0)
	_title.custom_minimum_size.x = 42 if full else 64
	size = Vector2(width,HEIGHT)
	position = Vector2(dim.x-274,dim.y-123) if full else Vector2(commands.end.x-width,commands.position.y-60)

func sync(preference: String, effective: String, held: bool) -> void:
	for mode: String in _buttons:
		var button: Button = _buttons[mode]
		var selected := mode == preference
		var temporary := held and mode == effective
		button.set_pressed_no_signal(selected)
		button.icon = Flash if temporary else null
		var ink := UI.Palette.on_gold() if temporary else UI.INK if selected else UI.FOREGROUND
		var fill := UI.Palette.gold() if temporary else UI.Palette.glow() if selected else UI.Palette.deep()
		for state: String in ["normal","hover","pressed","hover_pressed"]:
			var box := UI.Style.panel(fill.lightened(0.15) if state.begins_with("hover") else fill,5)
			box.skew.x = -0.10
			box.border_width_bottom = 2 if selected else 1
			box.border_color = fill.darkened(0.24)
			box.set_content_margin_all(3)
			button.add_theme_stylebox_override(state,box)
			button.add_theme_color_override("icon_"+state+"_color",ink)
			button.add_theme_color_override("font_color" if state=="normal" else "font_"+state+"_color",ink)
		button.add_theme_color_override("font_focus_color",ink)
		button.add_theme_color_override("icon_focus_color",ink)
