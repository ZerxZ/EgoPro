extends Button
## 不可出售的卡仍能查阅，弱化插画和金额，保留焦点及完整商品名。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const Packet := preload("packet.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")

var key: String
var _title: Label
var _rarity: Color
var _quantity: Label


func setup(item: Dictionary, words: Dictionary, chosen: bool) -> void:
	key = item.key
	var price: String = words["singles.price"].format(item)
	_rarity = Packet.COLORS.get(item.rarity,Palette.glow())
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	accessibility_name = "  ".join([item.name,item.rarity,item.caption,price])
	tooltip_text = accessibility_name
	var pad := Skylight.pad(self,9,8)
	pad.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	var row := Skylight.row(pad,12)
	var art := TextureRect.new()
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.custom_minimum_size.x = 78
	art.texture = CardTexture.read(item.art,true)
	if item.disabled: art.modulate = Color("a8bdcebd")
	row.add_child(art)
	var body := Skylight.column(row,4)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(body)
	_title = Skylight.label(item.name,21,Color.WHITE)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body.add_child(_title)
	var details := Skylight.row(body,9)
	var grade := Skylight.label(item.rarity,16,Color("07192a"))
	grade.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	grade.custom_minimum_size.x = 38
	var tag := Skylight.panel(_rarity,2)
	tag.skew = Vector2(-0.1,0)
	grade.add_theme_stylebox_override("normal",tag)
	details.add_child(grade)
	var caption := Skylight.label(item.caption,17,Color("c1d9e8"))
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(caption)
	details.add_child(caption)
	var cost := Skylight.row(body,7)
	var gem := TextureRect.new()
	gem.texture = Gem
	gem.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	gem.custom_minimum_size.x = 20
	gem.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	gem.modulate = Palette.glow()
	cost.add_child(gem)
	var amount := Skylight.label(price,22,Palette.gold())
	amount.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(amount)
	cost.add_child(amount)
	if item.disabled: cost.modulate.a = 0.6
	if item.mode == "list":
		_quantity = Skylight.label("",18,Palette.on_gold())
		_quantity.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_quantity.custom_minimum_size.x = 62
		cost.add_child(_quantity)
		quantity(item.get("picked",0))
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.border_color = Palette.glow()
	add_theme_stylebox_override("focus",ring)
	highlight(chosen)

func quantity(value: int) -> void:
	if not _quantity: return
	_quantity.text = "✓ ×"+str(value) if value else "＋"
	var chip := Skylight.panel(Palette.gold() if value else Palette.deep(),5)
	chip.set_border_width_all(1)
	chip.border_color = Palette.gold() if value else Palette.glow()
	_quantity.add_theme_stylebox_override("normal",chip)
	_quantity.add_theme_color_override("font_color",Palette.on_gold() if value else Color.WHITE)


func highlight(chosen: bool) -> void:
	_title.add_theme_color_override("font_color",Palette.gold() if chosen else Color.WHITE)
	var base := Palette.night().lerp(Palette.deep(),0.42)
	for state in ["normal","hover","pressed"]:
		var active: bool = state != "normal"
		var tint := Palette.gold() if chosen else Palette.glow()
		var bg := Skylight.panel(base.lerp(tint,0.12 if active else 0.06 if chosen else 0.0),7)
		bg.set_border_width_all(2 if active or chosen else 1)
		bg.border_width_left = 4
		bg.border_color = tint if active or chosen else Color(_rarity,0.43)
		if chosen:
			bg.shadow_color = Color(Palette.gold(),0.19)
			bg.shadow_size = 6
		add_theme_stylebox_override(state,bg)
