extends PanelContainer
## 横幅只跟随已读到的新回合，不占用输入、询问票据或播放时钟。
const UI := preload("chrome.gd")
const Style := UI.Style
const Swords := preload("res://generated/starcity/art/icons/swords.svg")
const Pass := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Art := preload("../arena/seat_art.gd")
var _ribbon := Style.panel(Color("0b4764ed"),0)
var _number := Style.label("",23,UI.INK)
var _actor := Style.label("",30,Color.WHITE)
var _previous := Style.label("",24,Color("bdd4e4"))
var _status := Style.label("",21,UI.GOLD)
var _icon := TextureRect.new()
var _face := Control.new()
var _portrait: Texture2D
var _tween: Tween
var tempo := preload("duel_tempo.gd").new()

func _ready() -> void:
	hide()
	z_index = 2
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	anchor_right = 1.0
	anchor_top = 0.5
	anchor_bottom = 0.5
	offset_left = 22
	offset_right = -22
	offset_top = -36
	offset_bottom = 36
	_ribbon.border_width_top = 2
	_ribbon.border_width_bottom = 2
	_ribbon.skew.x = 0.35
	_ribbon.shadow_color = Color("02081487")
	_ribbon.shadow_offset = Vector2(0, 5)
	_ribbon.shadow_size = 12
	add_theme_stylebox_override("panel",_ribbon)
	var row := Style.row(self,15)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	var chip := Style.panel(UI.GOLD,3)
	chip.skew.x = 0.22
	chip.content_margin_left = 18
	chip.content_margin_right = 18
	_number.add_theme_stylebox_override("normal",chip)
	_number.custom_minimum_size.y = 42
	_number.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(_number)
	_previous.add_theme_font_override("font", get_tree().root.get_meta("card_numbers"))
	row.add_child(_previous)
	_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_icon.custom_minimum_size.x = 32
	_icon.self_modulate = Style.SUN
	row.add_child(_icon)
	_face.custom_minimum_size = Vector2(77,63)
	_face.size_flags_vertical = SIZE_SHRINK_CENTER
	_face.draw.connect(_draw_face)
	row.add_child(_face)
	_actor.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_actor.add_theme_font_override("font", get_tree().root.get_meta("card_heading"))
	row.add_child(_actor)
	row.add_child(_status)

func _draw_face() -> void:
	var area := Rect2(Vector2.ZERO,_face.size)
	if _portrait: Art.portrait(_face,_portrait,area,_ribbon.border_color)

func announce(words: Dictionary, frame: Dictionary, actor: String) -> void:
	if not frame.turn or not actor or get_tree().root.get_meta("reduce_motion",false): return
	clear()
	var enemy: bool = frame.team=="B"
	_ribbon.bg_color = Color("391932f4") if enemy else Color("072840f4")
	_ribbon.border_color = UI.PINK if enemy else UI.LIGHT
	_number.text = words["arena.turn"].format(frame)
	var handoff: bool = frame.has("handoff")
	# 换席与抽卡口上可以同时播放，交接条放在上半场，留出中央的角色特写。
	anchor_top = 0.18 if handoff else 0.5
	anchor_bottom = anchor_top
	offset_top = -39 if handoff else -36
	offset_bottom = -offset_top
	_previous.visible = handoff
	if handoff and not frame.has("draw_line"):
		_portrait = Art.texture(frame.handoff.portrait)
	_face.visible = _portrait!=null
	_status.visible = handoff and not frame.handoff.status.is_empty()
	_icon.texture = Pass if handoff else Swords
	if handoff:
		_previous.text = frame.handoff.previous
		_status.text = frame.handoff.status
		if _face.visible: _face.queue_redraw()
	_actor.text = actor if handoff else words["table.handoff"].format({"name":actor})
	var font := _actor.get_theme_font("font")
	var natural := font.get_string_size(_actor.text,HORIZONTAL_ALIGNMENT_LEFT,-1,30).x
	var reserve := 540 if handoff else 290
	_actor.custom_minimum_size.x = minf(natural+4,maxf(130,size.x-reserve))
	modulate.a = 0.24
	pivot_offset = size * 0.5
	scale = Vector2(0.91, 0.82)
	show()
	_tween = tempo.tween(self)
	_tween.tween_property(self, "scale", Vector2.ONE, 0.19).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
	_tween.parallel().tween_property(self,"modulate:a",1.0,0.10)
	_tween.tween_interval(0.94 if handoff else 0.45)
	_tween.tween_property(self,"modulate:a",0.0,0.22)
	_tween.tween_callback(hide)

func clear() -> void:
	if _tween: _tween.kill()
	_portrait = null
	hide()
