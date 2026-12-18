extends Button
## 可见范围内的单张挂牌。实体编号始终来自存档，筛选和翻页不改变它。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")

var key: String
var _title: Label
var _badge: Label
var _front := Face.new()

func setup(item: Dictionary, words: Dictionary, chosen: bool) -> void:
	key = item.key
	name = "DisplaySlot_"+key
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	var content := Skylight.column(Skylight.pad(self,9,9),4)
	content.get_parent().set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	content.get_parent().mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	var picture := Control.new()
	Skylight.fill(picture,true)
	content.add_child(picture)
	picture.add_child(_front)
	_front.style_override = Face.showcase_style(get_tree().root)
	_front.thumbnail_caption = false
	_front.compact_border = 4
	_front.setup(item.card,true)
	picture.resized.connect(func():
		var h := minf(picture.size.y,picture.size.x*1.4)
		_front.size = Vector2(h/1.4,h).floor()
		_front.position = ((picture.size-_front.size)*0.5).floor())
	_title = Skylight.label(item.name,18,Color.WHITE)
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	content.add_child(_title)
	var cost := Skylight.row(content,5)
	cost.alignment = BoxContainer.ALIGNMENT_CENTER
	var gem := TextureRect.new()
	gem.texture = Gem
	gem.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	gem.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	gem.custom_minimum_size.x = 20
	gem.modulate = Palette.glow()
	cost.add_child(gem)
	var price: String = words["singles.price"].format(item)
	var amount := Skylight.label(price,20 if price.length()<9 else 15,Palette.gold())
	if price.length() > 10:
		amount.custom_minimum_size.x = 86
		amount.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	cost.add_child(amount)
	var status: String = words["counter.limit"].format(item) if item.has("slot") else ""
	if not item.get("can_sell",true):
		status = words["counter.served" if item.served else "counter.over" if item.price > item.budget else "counter.closed"]
		_badge = Skylight.label(status,16,Color.WHITE)
		_badge.position = Vector2(4,8)
		var bg := Skylight.panel(Palette.deep() if item.served else Color("923d54"),5)
		bg.set_content_margin_all(4)
		_badge.add_theme_stylebox_override("normal",bg)
		_badge.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(_badge)
		_front.modulate.a = 0.62 if item.served else 0.88
	accessibility_name = "  ".join([item.name,words["singles.price"].format(item),status])
	tooltip_text = accessibility_name
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.border_color = Palette.glow()
	add_theme_stylebox_override("focus",ring)
	highlight(chosen)

func highlight(chosen: bool) -> void:
	_title.add_theme_color_override("font_color",Palette.gold() if chosen else Color.WHITE)
	for state in ["normal","hover","pressed"]:
		var panel := Skylight.panel(Palette.night().lerp(Palette.deep(),0.86 if chosen or state!="normal" else 0.32),9)
		panel.set_border_width_all(3 if chosen else 1)
		panel.border_color = Palette.gold() if chosen else Color(Palette.glow(),0.36 if state=="normal" else 1.0)
		add_theme_stylebox_override(state,panel)
