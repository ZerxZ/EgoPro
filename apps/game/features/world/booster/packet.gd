extends Control

const Foil := preload("packet.gdshader")
const DESIGN := Vector2(360,580)
const COLORS := {"N":Color("b8d0e1"),"R":Color("69e1ff"),"SR":Color("c3a6ff"),"UR":Color("ffdb78")}

var _print: TextureRect
var _fan: Array[TextureRect] = []
var _spread: Tween

func setup(cover: String, title: String) -> void:
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	_print = TextureRect.new()
	_print.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_print.texture = load(cover)
	_print.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_print.size = DESIGN
	var foil := ShaderMaterial.new()
	foil.shader = Foil
	var root := (Engine.get_main_loop() as SceneTree).root
	foil.set_shader_parameter("glint",not root.get_meta("reduce_motion",false))
	_print.material = foil
	add_child(_print)
	var nameplate := Label.new()
	nameplate.text = title
	nameplate.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	nameplate.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	nameplate.add_theme_font_size_override("font_size",clampi(314/maxi(1,title.length()),20,46))
	if root.has_meta("album_title"): nameplate.add_theme_font_override("font",root.get_meta("album_title"))
	nameplate.add_theme_color_override("font_color",Color("fff0bb"))
	nameplate.add_theme_color_override("font_shadow_color",Color("060d38"))
	nameplate.add_theme_constant_override("shadow_offset_y",3)
	nameplate.position = Vector2(14,424)
	nameplate.size = Vector2(332,96)
	nameplate.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_print.add_child(nameplate)
	resized.connect(_fit)
	_fit()

func _fit() -> void:
	_print.scale = size/DESIGN
	if _spread: _spread.kill()
	for i in _fan.size():
		var copy := _fan[i]
		copy.scale = _print.scale
		copy.position = copy.get_meta("shift",Vector2.ZERO)*size
		copy.rotation_degrees = copy.get_meta("angle",0.0)
		copy.modulate.a = float(copy.rotation_degrees != 0)

func stack(count: int) -> void:
	if _spread: _spread.kill()
	var animate := not bool(get_tree().root.get_meta("reduce_motion",false))
	if animate: _spread = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	for i in 2:
		if _fan.size() <= i:
			var copy := TextureRect.new()
			copy.texture = _print.texture
			copy.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			copy.size = DESIGN
			copy.scale = _print.scale
			copy.material = _print.material
			copy.modulate = Color("c2d4eb")
			add_child(copy)
			move_child(copy,0)
			_fan.append(copy)
		var sheet := _fan[i]
		# 两侧封套复用同一张印刷材质，数量变化时只改变展开角度。
		var angle := (8.0 + minf(count,10)*0.45) * (1 if i == 0 else -1)
		if count < (2 if i == 0 else 5): angle = 0.0
		var shift := Vector2(0.145 if i == 0 else -0.145,-0.05) if angle != 0.0 else Vector2.ZERO
		sheet.set_meta("shift",shift)
		sheet.set_meta("angle",angle)
		if animate:
			_spread.tween_property(sheet,"rotation_degrees",angle,0.22)
			_spread.tween_property(sheet,"position",shift*size,0.22)
			_spread.tween_property(sheet,"modulate:a",float(angle != 0),0.18)
		else:
			sheet.rotation_degrees = angle
			sheet.position = shift*size
			sheet.modulate.a = float(angle != 0)
