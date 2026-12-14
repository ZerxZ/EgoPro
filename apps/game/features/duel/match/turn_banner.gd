extends PanelContainer
## 横幅只跟随已读到的新回合，不占用输入、询问票据或播放时钟。
const Style := preload("res://generated/egogui/skin.gd")
const Swords := preload("res://generated/starcity/art/icons/swords.svg")
var _ribbon := Style.panel(Color("0b4764ed"),0)
var _number := Style.label("",23,Style.SUN)
var _actor := Style.label("",30,Color.WHITE)
var _tween: Tween

func _ready() -> void:
	hide()
	z_index = 2
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	anchor_right = 1.0
	anchor_top = 0.5
	anchor_bottom = 0.5
	offset_top = -36
	offset_bottom = 36
	_ribbon.border_width_top = 2
	_ribbon.border_width_bottom = 2
	add_theme_stylebox_override("panel",_ribbon)
	var row := Style.row(self,22)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	var chip := Style.panel(Color("071930"),7)
	chip.content_margin_left = 18
	chip.content_margin_right = 18
	_number.add_theme_stylebox_override("normal",chip)
	_number.custom_minimum_size.y = 42
	_number.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(_number)
	var icon := TextureRect.new()
	icon.texture = Swords
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.custom_minimum_size.x = 32
	icon.self_modulate = Style.SUN
	row.add_child(icon)
	_actor.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(_actor)

func announce(words: Dictionary, frame: Dictionary, actor: String) -> void:
	if not frame.turn or not actor or get_tree().root.get_meta("reduce_motion",false): return
	clear()
	var enemy: bool = frame.team=="B"
	_ribbon.bg_color = Color("641931ed") if enemy else Color("0b456aed")
	_ribbon.border_color = Color("ff9cb2") if enemy else Color("94e6ff")
	_number.text = words["arena.turn"].format(frame)
	_actor.text = words["table.handoff"].format({"name":actor})
	var font := _actor.get_theme_font("font")
	var natural := font.get_string_size(_actor.text,HORIZONTAL_ALIGNMENT_LEFT,-1,30).x
	_actor.custom_minimum_size.x = minf(natural+4,maxf(190,size.x-290))
	modulate.a = 0.0
	show()
	_tween = create_tween()
	_tween.tween_property(self,"modulate:a",1.0,0.10)
	_tween.tween_interval(0.54)
	_tween.tween_property(self,"modulate:a",0.0,0.22)
	_tween.tween_callback(hide)

func clear() -> void:
	if _tween: _tween.kill()
	hide()
