extends Button
## 展台只读取当前挂牌，价格与可成交状态由柜台提供。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const SLEEVE := preload("res://generated/starcity/art/scenes/tide_sleeve.png")

var _front := Face.new()
var _sleeve := TextureRect.new()
var _badge: Label
var _tag: Label
var _motion: Tween
var _current := 0
var _active := false

func setup(index: int, words: Dictionary) -> void:
	name = "DisplaySlot_"+str(index)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	Skylight.fill(self)
	add_theme_stylebox_override("focus",Palette.ring())
	_sleeve.texture = SLEEVE
	_sleeve.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_sleeve.mouse_filter = MOUSE_FILTER_IGNORE
	_sleeve.modulate = Color(0.7,0.88,1.0,0.30)
	add_child(_sleeve)
	_badge = Skylight.label("＋",54,Color.WHITE)
	_badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_badge.add_theme_stylebox_override("normal",Skylight.panel(Color("123855e6"),42))
	add_child(_badge)
	add_child(_front)
	_front.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	_front.style_override = Face.showcase_style(get_tree().root)
	_tag = Skylight.label(words["counter.add"],23)
	_tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_child(_tag)
	resized.connect(_arrange)
	mouse_entered.connect(_lift.bind(true))
	mouse_exited.connect(_lift.bind(false))

func present(words: Dictionary, listing: Dictionary, card: Dictionary, active: bool) -> void:
	_active = active
	var code := int(listing.get("code",0))
	_front.visible = code != 0
	_badge.visible = code == 0
	_sleeve.visible = code == 0
	if _current != code:
		_current = code
		_front.setup(card)
		_front.feature(code > 0 and not get_tree().root.get_meta("reduce_motion",false))
		if visible and code: _lift(true)
	_tag.text = words["singles.price"].format(listing) if code else words["counter.add"]
	accessibility_name = (card.get("name","")+" "+_tag.text).strip_edges()
	for state in ["normal","hover","pressed"]:
		var panel := Skylight.panel(Color(Palette.night(),0.74 if state=="normal" else 0.54),14)
		panel.set_border_width_all(3 if active else 1)
		panel.border_color = Palette.gold() if active else Color(Palette.glow(),0.66)
		if state != "normal": panel.border_color = Color.WHITE
		panel.shadow_size = 12
		panel.shadow_color = Color(Palette.night(),0.38)
		add_theme_stylebox_override(state,panel)
	_tag.add_theme_stylebox_override("normal",Skylight.panel(Palette.gold() if active else Palette.deep(),7))
	_tag.add_theme_color_override("font_color",Palette.on_gold() if active else Color.WHITE)
	_arrange()

func _arrange() -> void:
	var h := minf((size.x-28)*1.4,size.y-84)
	if h < 1: return
	var dims := Vector2(h/1.4,h)
	for item: Control in [_sleeve,_front]:
		item.size = dims
		item.position = (size-Vector2(0,54)-dims)*0.5
		item.pivot_offset = dims*0.5
	_badge.size = Vector2(82,82)
	_badge.position = (size-Vector2(0,54)-_badge.size)*0.5
	_tag.position = Vector2(11,size.y-59)
	_tag.size = Vector2(size.x-22,48)

func _lift(raised: bool) -> void:
	if get_tree().root.get_meta("reduce_motion",false): return
	if _motion: _motion.kill()
	var item: Control = _front if _current else _badge
	_motion = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	item.pivot_offset = item.size*0.5
	_motion.tween_property(item,"scale",Vector2.ONE*(1.055 if raised else 1.0),0.16)
	if raised: _motion.tween_property(item,"scale",Vector2.ONE,0.20)
