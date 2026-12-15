extends SubViewport
## 所有卡片共用一张透明图集。只有初始化和改变配色时重新渲染。
const Textures := preload("card_texture.gd")
const SHADER := preload("badge_color.gdshader")
const DEFAULTS := {
	"1": Color("d48643"), "2": Color("187efa"), "4": Color("fe3323"), "8": Color("0cb67b"),
	"16": Color("f5b322"), "32": Color("a14cfa"), "64": Color("e88227"), "0": Color("778da6"),
	"spell": Color("0ac6ad"), "trap": Color("fa4183"), "level": Color("ff3413"), "rank": Color("182241")
}
const CELL := 128
const COLUMNS := 4
const META := &"card_badges"
var _surface := Control.new()
var _colors := {}
var _regions := {}
var _paint := ShaderMaterial.new()
var _orb := Textures.read("res://generated/egogui/cards/icons/orb.png",true)
var _star := Textures.read("res://generated/egogui/cards/icons/star.png",true)

static func install(root: Window) -> void:
	if root.has_meta(META): return
	var atlas := new()
	root.set_meta(META,atlas)
	root.add_child.call_deferred(atlas)

func _init() -> void:
	name = "CardBadges"
	disable_3d = true
	transparent_bg = true
	gui_disable_input = true
	size = Vector2i(COLUMNS,ceili(float(DEFAULTS.size())/COLUMNS))*CELL
	_surface.size = size
	_surface.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_surface.texture_filter = Control.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_paint.shader = SHADER
	_surface.material = _paint
	_surface.draw.connect(_compose)
	add_child(_surface)
	for key in DEFAULTS:
		var i := _regions.size()
		var tile := Vector2(i%COLUMNS,floori(float(i)/COLUMNS))
		_regions[key] = Rect2(tile*CELL,Vector2.ONE*CELL)

func _ready() -> void:
	apply_palette({})

func apply_palette(overrides: Dictionary) -> void:
	_colors = DEFAULTS.duplicate()
	for key in overrides:
		if DEFAULTS.has(key): _colors[key] = Color(overrides[key])
	_paint.set_shader_parameter("star_color",Color(overrides.get("star",Color("ffc320"))))
	_surface.queue_redraw()
	render_target_update_mode = UPDATE_ONCE

func _compose() -> void:
	for key in _regions:
		var star: bool = key == "rank" or key == "level"
		var tint := Color(_colors[key],0.5 if star else 1.0)
		_surface.draw_texture_rect(_star if star else _orb,_regions[key],false,tint)

static func stamp(target: Control, center: Vector2, radius: float, key: String) -> void:
	var root := target.get_tree().root
	if not root.has_meta(META): install(root)
	var atlas: SubViewport = root.get_meta(META)
	var bounds := Rect2(center-Vector2.ONE*radius,Vector2.ONE*radius*2.0)
	target.draw_texture_rect_region(atlas.get_texture(),bounds,atlas._regions.get(key,atlas._regions["0"]))
