extends Button
## 卡面进入详情，右下角单独加购。横幅滚动回收，卡图共用缩图缓存。

signal added

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")
const Banner := preload("product_tile.gdshader")

var _ink := ShaderMaterial.new()
var _surface := ColorRect.new()
var _heading: HBoxContainer
var _kind: Label
var _summary: Label
var _price: HBoxContainer
var _motion: Tween
var _add: Button
var _cart_key := ""


func setup(item: Dictionary, words: Dictionary, bounds: Vector2) -> void:
	size = bounds
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","disabled","focus","hover_pressed"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	_ink.shader = Banner
	_ink.set_shader_parameter("hot",0.0)
	_ink.set_shader_parameter("night",Palette.night())
	_ink.set_shader_parameter("glow",Palette.glow())
	_ink.set_shader_parameter("gold",Palette.gold())
	_ink.set_shader_parameter("accent",Color.from_string(item.accent,Palette.glow()))
	for i in 3:
		var path: String = item.arts[i] if i < item.arts.size() else item.art
		_ink.set_shader_parameter(["left_art","hero_art","right_art"][i],CardTexture.read(path,true))
	_surface.material = _ink
	_surface.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	add_child(_surface)
	_surface.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_heading = Skylight.row(_surface,8)
	var title := Skylight.label(item.name,22,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	_heading.add_child(title)
	var stock := ""
	if item.quantity > 0:
		stock = "×"+str(item.quantity)
		var count := Skylight.label(stock,18,Palette.on_gold())
		count.size_flags_vertical = SIZE_SHRINK_CENTER
		count.add_theme_stylebox_override("normal",_chip(Palette.gold()))
		_heading.add_child(count)
	_kind = Skylight.label(item.label,16,Palette.glow())
	_kind.add_theme_stylebox_override("normal",_chip(Color(Palette.night(),0.93)))
	_surface.add_child(_kind)
	_summary = Skylight.label(item.summary,18,Skylight.FOG)
	_summary.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_surface.add_child(_summary)
	_price = Skylight.row(_surface,8)
	_price.alignment = BoxContainer.ALIGNMENT_CENTER
	var gem := TextureRect.new()
	gem.texture = Gem
	gem.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	gem.modulate = Palette.glow()
	_price.add_child(gem)
	var price: String = words["booster.tile_price"].format(item) if item.price else words["retail.discontinued"]
	_price.add_child(Skylight.label(price,24,Palette.gold()))
	accessibility_name = "  ".join([item.name,item.label,item.summary,price,stock]).strip_edges()
	tooltip_text = accessibility_name
	if item.price:
		_cart_key = item.key
		_add = Skylight.button("",true)
		_add.name = "Add_"+name
		_add.icon = preload("res://generated/starcity/art/icons/cart.svg")
		_add.add_theme_font_size_override("font_size",18)
		_add.custom_minimum_size = Vector2(68,52)
		_add.accessibility_name = words["booster.add"]+"  "+item.name
		_add.pressed.connect(added.emit)
		for mode in ["normal","hover","pressed","hover_pressed","disabled"]:
			var plate := _add.get_theme_stylebox(mode).duplicate() as StyleBoxFlat
			plate.content_margin_left = 7
			plate.content_margin_right = 7
			_add.add_theme_stylebox_override(mode,plate)
		for mode in ["icon_normal_color","icon_hover_color","icon_pressed_color","icon_focus_color"]:
			_add.add_theme_color_override(mode,Palette.on_primary())
		_add.add_theme_color_override("icon_disabled_color",Palette.muted())
		add_child(_add)
	for changed in [mouse_entered,mouse_exited,focus_entered,focus_exited]:
		changed.connect(_highlight)
	resized.connect(_fit)
	_fit()

func show_count(counts: Dictionary, maximum: int, words: Dictionary) -> void:
	if not _add: return
	var n: int = counts.get(_cart_key,0)
	_add.add_theme_font_size_override("font_size",15 if n >= 100 else 18)
	_add.text = str(n) if n else "＋"
	_add.disabled = n >= maximum
	_add.tooltip_text = words["booster.in_cart"].format({"count":n}) if n else words["booster.add"]

func _chip(fill: Color) -> StyleBoxFlat:
	var panel := Skylight.panel(fill,3)
	panel.content_margin_left = 10
	panel.content_margin_right = 10
	panel.skew = Vector2(-0.1,0)
	return panel


func _fit() -> void:
	_ink.set_shader_parameter("extent",size)
	_heading.position = Vector2(17,1)
	_heading.size = Vector2(size.x-29,42)
	_kind.position = Vector2(8,size.y-103)
	_summary.position = Vector2(10,size.y-71)
	_summary.size = Vector2(size.x-(90 if _add else 20),31)
	_price.position = Vector2(10,size.y-42)
	_price.size = Vector2(_summary.size.x,36)
	if _add:
		_add.position = Vector2(size.x-80,size.y-64)
		_add.size = _add.custom_minimum_size


func _highlight() -> void:
	if not is_inside_tree(): return
	var hot := 1.0 if not disabled and (is_hovered() or has_focus()) else 0.0
	_ink.set_shader_parameter("focused",has_focus())
	if _motion: _motion.kill()
	if get_tree().root.get_meta("reduce_motion",false):
		_ink.set_shader_parameter("hot",hot)
	else:
		_motion = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_motion.tween_property(_ink,"shader_parameter/hot",hot,0.19)
