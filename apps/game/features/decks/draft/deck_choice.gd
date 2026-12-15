extends Button

const Palette := preload("res://generated/egogui/palette.gd")

## A deck can receive keyboard focus without changing the saved selection.
@onready var _cover: TextureRect = $Cover
@onready var _canvas: Control = $Overlay
var _title: String
var _tag: String
var _number: String
var _accent: Color
var _selected := false
var _tall := false
var _fade: GradientTexture2D
var _highlight: Tween


func _ready() -> void:
    for key in ["normal", "hover", "pressed", "focus"]:
        add_theme_stylebox_override(key, StyleBoxEmpty.new())
    _canvas.draw.connect(_paint)
    _canvas.resized.connect(_canvas.queue_redraw)
    focus_entered.connect(_canvas.queue_redraw)
    focus_exited.connect(_canvas.queue_redraw)
    mouse_entered.connect(_illuminate)
    mouse_exited.connect(_illuminate)
    _fade = GradientTexture2D.new()
    _fade.gradient = Gradient.new()
    _fade.gradient.offsets = PackedFloat32Array([0.0, 0.53, 0.82, 1.0])
    _fade.gradient.colors = PackedColorArray([
        Color("05152b34"), Color("05152b00"), Color("05152bd9"), Color("04142dfc")
    ])
    $Fade.texture = _fade


func setup(deck: Dictionary, index: int) -> void:
    _title = deck.name
    _tag = deck.tag
    _accent = Color.from_string(deck.accent, Color("69a5d3"))
    _number = "%02d" % (index + 1)
    if ResourceLoader.exists(deck.art):
        _cover.texture = load(deck.art) as Texture2D
    tooltip_text = _title
    _canvas.queue_redraw()


func set_vertical_list(tall: bool) -> void:
    _tall = tall
    _cover.anchor_right = 0.57 if tall else 1.0
    _fade.fill_to = Vector2.RIGHT if tall else Vector2.DOWN
    _fade.gradient.offsets = PackedFloat32Array([0.0, 0.23, 0.53, 1.0] if tall else [0.0, 0.53, 0.82, 1.0])
    _canvas.queue_redraw()


func select(on: bool) -> void:
    _selected = on
    _illuminate()
    _canvas.queue_redraw()


func _illuminate() -> void:
    if _highlight:
        _highlight.kill()
    var color := Color.WHITE if _selected or is_hovered() else Color("c3d1e2")
    _highlight = create_tween().set_trans(Tween.TRANS_SINE)
    _highlight.tween_property(_cover, "self_modulate", color, 0.14)


func _paint() -> void:
    var w := size.x
    var h := size.y
    if w < 1.0 or h < 1.0:
        return
    var edge := Rect2(Vector2.ZERO, size)
    if _tall:
        _canvas.draw_rect(Rect2(w * 0.57, 0, w * 0.43, h), Palette.night())
    var ink := Palette.deep()
    _canvas.draw_colored_polygon(PackedVector2Array([
        Vector2.ZERO, Vector2(98, 0), Vector2(79, 56), Vector2(0, 56)
    ]), ink)
    _canvas.draw_line(Vector2(96, 0), Vector2(77, 56), _accent, 6, true)
    var font := get_theme_font("font")
    _canvas.draw_string(font, Vector2(23, 38), _number, HORIZONTAL_ALIGNMENT_LEFT, -1, 26, Color.WHITE)
    if _selected:
        var center := Vector2(w - 43, 42)
        _canvas.draw_circle(center, 24, Palette.gold(), true, -1.0, true)
        _canvas.draw_polyline(PackedVector2Array([
            center + Vector2(-11, 0), center + Vector2(-3, 8), center + Vector2(12, -9)
        ]), Palette.on_gold(), 5, true)
    var x := w * 0.48 if _tall else 28.0
    var y := (h * 0.5) if _tall else (h - 69)
    var available := maxf(1, w - x - 24)
    var title_size := 32
    while title_size > 18 and font.get_string_size(_title, HORIZONTAL_ALIGNMENT_LEFT, -1, title_size).x > available:
        title_size -= 1
    _canvas.draw_rect(Rect2(x, y - title_size - 13, 54, 4), _accent)
    _canvas.draw_string(font, Vector2(x, y), _title, HORIZONTAL_ALIGNMENT_LEFT, available, title_size, Color.WHITE)
    _canvas.draw_string(font, Vector2(x, y + 38), _tag, HORIZONTAL_ALIGNMENT_LEFT, available, 22, Color("cae9ff"))
    var stroke := 6.0 if _selected else 2.0
    _canvas.draw_rect(edge.grow(-stroke * 0.5), _accent if _selected else Color("e4f6ffd4"), false, stroke)
    if has_focus():
        _canvas.draw_rect(edge.grow(-10), Palette.gold(), false, 2.5)
