extends CenterContainer
## 卡包沿用进货封装。自组使用存档配方的封面和两张不同插画，不读工坊草稿。

const Packet := preload("res://features/world/booster/packet.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const CASE := preload("res://generated/egogui/decks/deck_case.svg")
const BACK := "res://generated/starcity/art/scenes/tide_sleeve.png"

func setup(item: Dictionary, built: bool) -> void:
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	if not built and not item.cover.is_empty() and ResourceLoader.exists(item.cover):
		var pack := Packet.new()
		pack.custom_minimum_size = Vector2(90,145)
		add_child(pack)
		pack.setup(item.cover,item.name)
		return
	var art := [item.cover if not item.cover.is_empty() else BACK]
	for card in item.cards:
		if not card.art.is_empty() and not art.has(card.art): art.append(card.art)
		if art.size() >= 3: break
	var display := Control.new()
	display.custom_minimum_size = Vector2(160,145)
	add_child(display)
	var box := TextureRect.new()
	box.texture = CASE
	box.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	box.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	box.size = Vector2(100,78)
	box.position = Vector2(30,65)
	box.self_modulate = Palette.glow()
	display.add_child(box)
	for side in [-1,1,0]:
		var index: int = 0 if side == 0 else (1 if side == -1 else 2)
		var frame := PanelContainer.new()
		var style := Skylight.panel(Palette.night(),4)
		style.set_border_width_all(2)
		style.border_color = Palette.gold() if side == 0 else Palette.glow()
		style.shadow_color = Color(Palette.night(),0.55)
		style.shadow_size = 5
		frame.add_theme_stylebox_override("panel",style)
		frame.size = Vector2(64,90)
		frame.pivot_offset = frame.size/2
		frame.position = Vector2(48+side*35,9 if side == 0 else 21)
		frame.rotation_degrees = side*18
		display.add_child(frame)
		frame.add_child(thumbnail(art[index] if index < art.size() else BACK))

static func thumbnail(path: String) -> TextureRect:
	var art := TextureRect.new()
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.texture = CardTexture.read(path,true)
	if not art.texture: art.texture = CardTexture.read(BACK,true)
	return art
