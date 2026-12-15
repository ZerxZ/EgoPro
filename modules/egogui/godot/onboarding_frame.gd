extends Control

const Palette := preload("res://generated/egogui/palette.gd")

## Address all controls in one design space. The caller has already inset the safe area.
signal intent(action: String, payload: Dictionary)

const Skylight = preload("res://generated/egogui/skin.gd")

@onready var frame: MarginContainer = $Frame
@onready var body: VBoxContainer = $Frame/Body


func configure_header(title: String, back_caption: String, step: int) -> HBoxContainer:
    var row := HBoxContainer.new()
    row.add_theme_constant_override("separation", 18)
    body.add_child(row)
    body.move_child(row, 0)
    var back := Skylight.button(back_caption)
    back.name = "Back"
    back.custom_minimum_size = Vector2(108, 62)
    back.pressed.connect(func() -> void: intent.emit("back", {}))
    row.add_child(back)
    var plate := PanelContainer.new()
    var style := Skylight.panel(Color(Palette.deep(),0.94), 12)
    style.content_margin_left = 24
    style.content_margin_right = 28
    style.border_width_left = 6
    style.border_color = Palette.primary()
    plate.add_theme_stylebox_override("panel", style)
    row.add_child(plate)
    var headline := HBoxContainer.new()
    headline.add_theme_constant_override("separation", 20)
    plate.add_child(headline)
    if step > 0:
        headline.add_child(Skylight.label("%02d / 02" % step, 19, Palette.glow()))
    headline.add_child(Skylight.label(title, 30, Color.WHITE))
    resized.connect(_fit)
    _fit()
    return row


func _fit() -> void:
    if size.x < 1 or size.y < 1:
        return
    var tall := size.y > size.x * 1.08
    var target := Vector2(850, 1320) if tall else Vector2(1200, 780)
    var zoom := minf(size.x / target.x, size.y / target.y)
    zoom = minf(zoom, 2.5 if tall else 1.0)
    var logical_size := size / zoom
    frame.scale = Vector2.ONE * zoom
    var side := roundi(maxf(38, (logical_size.x - 1560) / 2))
    var top := roundi(maxf(32, (logical_size.y - (1880 if tall else 1000)) / 2))
    frame.add_theme_constant_override("margin_left", side)
    frame.add_theme_constant_override("margin_right", side)
    frame.add_theme_constant_override("margin_top", top)
    frame.add_theme_constant_override("margin_bottom", top)
    _adapt(tall)
    frame.size = logical_size
    # Rotation can invalidate a nested container's previous minimum.
    frame.set_deferred("size", logical_size)


func _adapt(_tall: bool) -> void:
    pass
