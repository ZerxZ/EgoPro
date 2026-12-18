extends Label
## 固定使用已结算的伤害量。落点只认受伤方，不以相邻消息推测伤害来自哪张卡。
const CONTACT := .52
var _depleted := false

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	add_theme_font_size_override("font_size",74)
	add_theme_color_override("font_color",Color("ff5548"))
	add_theme_color_override("font_outline_color",Color("350e24"))
	add_theme_constant_override("outline_size",13)
	add_theme_color_override("font_shadow_color",Color("ff301b99"))
	add_theme_constant_override("shadow_outline_size",19)
	add_theme_constant_override("shadow_offset_x",0)
	add_theme_constant_override("shadow_offset_y",0)
	hide()

func begin(amount: int, depleted: bool) -> void:
	_depleted = depleted
	add_theme_color_override("font_color",Color("fff3bf") if depleted else Color("ff5548"))
	add_theme_font_size_override("font_size",90 if depleted else 74)
	text = "LP -"+str(amount)
	reset_size()
	pivot_offset = size*.5
	show()

func sample(origin: Vector2, dest: Vector2, t: float) -> void:
	var rise := 1.-smoothstep(.0,.13,t)
	var travel := smoothstep(.33 if _depleted else .29,CONTACT,t)
	var axis := origin.direction_to(dest)
	var end := dest-axis*84.
	var pos := origin.lerp(end,travel)
	pos.y += rise*28.0-38.0*travel*(1.-travel)
	var dim := get_parent_control().size
	scale = Vector2.ONE*(1.+.51*rise-.48*travel)
	var pad := pivot_offset*scale
	position = pos.clamp(pad,dim-pad)-pivot_offset
	modulate.a = smoothstep(.0,.065,t)*(1.-smoothstep(.47,.59,t))
