extends Control

const Foil := preload("packet.gdshader")
const DESIGN := Vector2(360,580)
const COLORS := {"N":Color("b8d0e1"),"R":Color("69e1ff"),"SR":Color("c3a6ff"),"UR":Color("ffdb78")}

var _print: TextureRect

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
