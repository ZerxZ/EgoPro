extends RefCounted
## 卡框画布统一按 500 × 700 排版。文字和插画共用一套缩放，避免列表与放大图使用两套素材。

const Badges := preload("badge_atlas.gd")
const SIZE := Vector2(500, 700)
const PAPER := Color("fbf6ed")
const NIGHT := Color("09192c")
const GOLD := Color("fbd991")
const PALETTE := {
	"monster": Color("e4824c"), "normal": Color("f1c05f"),
	"synchro": Color("eaf3ff"), "rank": Color("141421"),
	"fusion": Color("ae7ad5"), "ritual": Color("76a2e3"), "link": Color("1256a2"),
	"spell": Color("1cb797"), "trap": Color("d95397")
}

var canvas: Control
var data: Dictionary
var active := PackedInt32Array()
var texture: Texture2D
var trim: Texture2D
var serif: Font
var heading: Font
var numbers: Font
var body: Font
var print_face: Font
var emphasis: Font
var frame: String
var accent: Color
var lower: Color
var spark: Color
var dark: bool
var pendulum: bool
var bounds: Rect2
var _scale: float


func _init(target: Control, card: Dictionary, art: Texture2D, edge: Texture2D) -> void:
	canvas = target
	data = card
	texture = art
	trim = edge
	var root := target.get_tree().root
	var fallback := target.get_theme_default_font()
	heading = root.get_meta("card_heading", fallback)
	serif = root.get_meta("card_serif",heading)
	body = root.get_meta("card_body", fallback)
	print_face = root.get_meta("card_print",body)
	emphasis = root.get_meta("card_emphasis",heading)
	numbers = root.get_meta("card_numbers", fallback)
	frame = data.get("frame", data.get("format", ""))
	accent = PALETTE.get(frame, Color("9cd8fc"))
	pendulum = data.get("pendulum", false)
	lower = PALETTE.spell if pendulum else accent
	spark = lower.lightened(0.35) if pendulum else Color("ffce54")
	dark = frame in ["rank", "link"]
	fit(Rect2(Vector2.ZERO,canvas.size))


func fit(area: Rect2) -> void:
	_scale = minf(area.size.x / SIZE.x, area.size.y / SIZE.y)
	bounds = Rect2(area.position+(area.size-SIZE*_scale)*0.5, SIZE*_scale)
	_reset()


func _reset() -> void:
	canvas.draw_set_transform(bounds.position, 0, Vector2.ONE * _scale)


func render_area(rect: Rect2) -> Rect2:
	return Rect2(bounds.position + rect.position * _scale, rect.size * _scale)


func gradient(rect: Rect2, a: Color, b: Color, c: Color, d: Color) -> void:
	var start := rect.position
	var end := rect.end
	canvas.draw_polygon([start, Vector2(end.x, start.y), end, Vector2(start.x, end.y)], [a,b,c,d])


func rim(rect: Rect2, color: Color, thickness := 3.0) -> void:
	canvas.draw_rect(rect.grow(-thickness * 0.5), color, false, thickness)


func foil_edge(rect: Rect2, color: Color) -> void:
	var light := color.lightened(0.44)
	var shade := color.darkened(0.46)
	gradient(rect, light, shade, light, shade)
	rim(rect, color.darkened(0.6), 2)


func illustration(rect: Rect2) -> void:
	canvas.draw_rect(rect, NIGHT)
	if not texture: return
	var source := texture.get_size()
	var factor := maxf(rect.size.x / source.x, rect.size.y / source.y)
	var crop := rect.size / factor
	canvas.draw_texture_rect_region(texture, rect, Rect2((source - crop) * 0.5, crop))


func band(text: String, rect: Rect2, pixels: int, color: Color, align := HORIZONTAL_ALIGNMENT_CENTER, override_font: Font = null) -> void:
	if text.is_empty(): return
	var font := numbers if text.to_utf8_buffer().size() == text.length() else heading
	if override_font: font = override_font
	var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x
	if width <= 0.0: return
	var fit := minf(1, rect.size.x / width)
	var x := rect.position.x
	if align == HORIZONTAL_ALIGNMENT_CENTER: x += (rect.size.x - fit * width) * 0.5
	if align == HORIZONTAL_ALIGNMENT_RIGHT: x = rect.end.x - fit * width
	var y := rect.get_center().y + (font.get_ascent(pixels) - font.get_descent(pixels)) * 0.5
	canvas.draw_set_transform(bounds.position + Vector2(x, y) * _scale, 0, Vector2(fit, 1) * _scale)
	canvas.draw_string(font, Vector2.ZERO, text, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels, color)
	_reset()


func print_lines(paragraph: TextParagraph, at: Vector2, squeeze: float, ink: Color) -> void:
	canvas.draw_set_transform(bounds.position + at * _scale, 0, Vector2(1,squeeze) * _scale)
	paragraph.draw(canvas.get_canvas_item(),Vector2.ZERO,ink)
	_reset()


func crest(center: Vector2, radius: float) -> void:
	var mark: String = data.get("attribute_text", "")
	if mark.is_empty(): return
	var key := frame if frame in ["spell","trap"] else str(data.get("attribute",0))
	Badges.stamp(canvas,center,radius*1.07,key)
	var box := Rect2(center-Vector2.ONE*radius*0.68,Vector2.ONE*radius*1.36)
	var pixels := roundi(radius*1.27)
	band(mark,Rect2(box.position+Vector2.DOWN*radius*0.065,box.size),pixels,NIGHT,HORIZONTAL_ALIGNMENT_CENTER,serif)
	band(mark,box,pixels,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER,serif)


func speed_icon(center: Vector2, radius: float) -> void:
	if not data.get("quick",false): return
	Badges.stamp(canvas,center,radius*1.10,"0")
	var bolt := PackedVector2Array()
	for p in [Vector2(0,-0.83),Vector2(0.51,-0.83),Vector2(0.1,-0.17),Vector2(0.61,-0.17),
		Vector2(-0.3,0.89),Vector2(-0.11,0.14),Vector2(-0.52,0.14)]: bolt.append(center+p*radius)
	canvas.draw_colored_polygon(bolt,spark)
