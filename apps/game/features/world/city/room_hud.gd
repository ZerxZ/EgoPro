extends Control

signal leave
signal mail
signal invite_requested
signal link_requested
signal rails_changed(shown: bool)
var rails_visible := true
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const SandboxMenu := preload("res://generated/egogui/sandbox_menu.gd")
const Tools := preload("city_tools.gd")
const ICONS := "res://generated/starcity/art/icons/"
var _switch: Button
var _navigation: Button
var _header := HBoxContainer.new()
var _where: Label
var _date: Label
var _notice: PanelContainer
var _message: Label
var _timeout: Tween

func setup(model: Dictionary, own: bool) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_header)
	_header.add_theme_constant_override("separation",20)
	var words: Dictionary = model.text
	var info := PanelContainer.new()
	var bg := Skylight.panel(Color(Palette.paper(),.94),10)
	bg.border_width_bottom = 1
	bg.border_color = Palette.primary()
	info.add_theme_stylebox_override("panel",bg)
	if not own:
		_navigation = _button("Back","return_route",words["flat.back_apartment"],leave.emit)
	_header.add_child(info)
	var row := Skylight.row(Skylight.pad(info,22,6),18)
	_where = Skylight.label("",23,Palette.ink())
	row.add_child(_where)
	_date = Skylight.label(words["city.day"].format(model)+"  "+model.district.weekday,20,Palette.muted())
	row.add_child(_date)
	var clock := Skylight.label(model.district.time,29,Palette.ink())
	clock.add_theme_font_override("font", get_tree().root.get_meta("card_emphasis"))
	row.add_child(clock)

	var funds := PanelContainer.new()
	funds.add_theme_stylebox_override("panel",bg)
	Skylight.pad(funds,20,0).add_child(Skylight.label("%d DP" % model.dp,23,Palette.ink()))
	_header.add_child(funds)
	var gap := Control.new()
	Skylight.fill(gap)
	_header.add_child(gap)
	rails_visible = not own or not model.get("panorama",false)
	_switch = Tools.secondary("Panels",words["room.collapse" if rails_visible else "room.expand"],
		preload("res://generated/starcity/art/icons/room_panels.svg"),_flip.bind(words))
	_header.add_child(_switch)
	if own:
		if model.district.get("invite",{}):
			_header.add_child(Tools.invitation(model,invite_requested.emit))
		if model.has("family"): _header.add_child(Tools.star_link(model,link_requested.emit))
		if model.can_reply: _header.add_child(Tools.mailbox(model,"Mail",mail.emit))
		_navigation = SandboxMenu.trigger(words["city.menu"],leave.emit)
		_header.add_child(_navigation)
	resized.connect(_arrange)
	_arrange()

func _button(key: String, icon: String, title: String, activate: Callable) -> Button:
	var item := Skylight.button(title)
	item.name = key
	item.accessibility_name = title
	item.pressed.connect(activate)
	Skylight.line_icon(item,load(ICONS+icon+".svg"),26)
	item.custom_minimum_size = Vector2(62,56)
	_header.add_child(item)
	preload("room_rail.gd").style_button(item)
	return item

func _flip(words: Dictionary) -> void:
	rails_visible = not rails_visible
	_switch.text = words["room.collapse" if rails_visible else "room.expand"]
	_switch.accessibility_name = _switch.text
	rails_changed.emit(rails_visible)

func location(title: String) -> void:
	_where.text = title
	if _notice: _notice.hide()
	_arrange()

func say(message: String) -> void:
	if _notice: _notice.queue_free()
	if _timeout: _timeout.kill()
	_notice = PanelContainer.new()
	_notice.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_notice.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),.9),9))
	add_child(_notice)
	_notice.resized.connect(_place_notice)
	_message = Skylight.label(message,23,Color.WHITE)
	_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_message.size.x = minf(780,size.x-72)-52
	_message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.pad(_notice,26,12).add_child(_message)
	_arrange()
	_timeout = create_tween()
	_timeout.tween_interval(clampf(message.length()*.13,2.4,6))
	if not get_tree().root.get_meta("reduce_motion",false):
		_timeout.tween_property(_notice,"modulate:a",0,.28)
	_timeout.tween_callback(_notice.hide)

func _arrange() -> void:
	_header.position = Vector2(26,22)
	_date.visible = size.x>1140
	_navigation.text = _navigation.accessibility_name if size.x > 1080 else ""
	_navigation.tooltip_text = _navigation.accessibility_name if _navigation.text.is_empty() else ""
	_switch.text = _switch.accessibility_name
	_header.add_theme_constant_override("separation",20)
	if _header.get_combined_minimum_size().x > size.x-52:
		_header.add_theme_constant_override("separation",12)
	if _header.get_combined_minimum_size().x > size.x-52: _switch.text = ""
	if _header.get_combined_minimum_size().x > size.x-52: _date.hide()
	_switch.tooltip_text = _switch.accessibility_name if not _switch.text else ""
	_header.set_deferred("size",Vector2(size.x-52,62))
	if _notice:
		var text_size := _message.get_theme_font("font").get_string_size(_message.text,HORIZONTAL_ALIGNMENT_LEFT,-1,23)
		var width := minf(minf(780,size.x-72),ceilf(text_size.x)+66)
		_message.size.x = width-52
		_notice.size = Vector2(width,0)
		_place_notice()

func _place_notice() -> void:
	if _notice:
		_notice.position = Vector2((size.x-_notice.size.x)*.5,size.y-_notice.size.y-28)
