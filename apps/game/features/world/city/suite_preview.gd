extends RefCounted

## 套房装修的室内布景预览。复用 201 已有原画、采光和摆件，不含业务逻辑。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const RoomView := preload("room_view.gd")

const PRESETS := {
	"": {
		"layout": "lounge",
		"light": "natural",
		"items": []
	},
	"wood": {
		"layout": "bedroom2",
		"light": "warm",
		"items": [
			{"id": "lamp", "x": 240, "y": 540, "size": 240},
			{"id": "clock", "x": 500, "y": 300, "size": 170},
			{"id": "plant", "x": 790, "y": 660, "size": 310}
		]
	},
	"glass": {
		"layout": "bedroom4",
		"light": "cool",
		"items": [
			{"id": "plant", "x": 210, "y": 650, "size": 320},
			{"id": "boat", "x": 520, "y": 560, "size": 210},
			{"id": "lamp", "x": 800, "y": 530, "size": 230}
		]
	},
	"stars": {
		"layout": "bedroom6",
		"light": "dusk",
		"items": [
			{"id": "whale", "x": 260, "y": 420, "size": 200},
			{"id": "trophy", "x": 520, "y": 580, "size": 230},
			{"id": "clock", "x": 780, "y": 310, "size": 170}
		]
	}
}

static func style_design(style: String) -> Dictionary:
	return PRESETS.get(style, PRESETS[""])

static func style_name(words: Dictionary, style: String) -> String:
	if style.is_empty():
		return str(words.get("renovate.badge_none", ""))
	return str(words.get("renovate." + style + "_name", style))

static func style_desc(words: Dictionary, style: String) -> String:
	if style.is_empty():
		return ""
	return str(words.get("renovate." + style + "_desc", ""))

static func build_card(style: String, preview_size: Vector2) -> PanelContainer:
	var frame := PanelContainer.new()
	frame.custom_minimum_size = preview_size
	var border := Skylight.panel(Palette.night(), 8)
	border.border_width_bottom = 3
	border.border_color = Palette.gold() if not style.is_empty() else Color(Palette.glow(), 0.45)
	frame.add_theme_stylebox_override("panel", border)
	var pic := TextureRect.new()
	pic.name = "SuiteScenery"
	pic.set_meta("style", style)
	pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	pic.clip_contents = true
	pic.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(pic)
	Skylight.fill(pic, true)
	apply_style(pic, style)
	Skylight.pad(frame, 4, 4).add_child(pic)
	return frame

static func apply_style(pic: TextureRect, style: String) -> void:
	var preset: Dictionary = style_design(style)
	pic.set_meta("style", style)
	pic.texture = RoomView.picture(str(preset.layout), preset)
	RoomView.decorate(pic, preset)
