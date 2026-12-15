extends Button
## 牌图按询问姿态旋转，说明、数值和点击区域始终正向。
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const SWORDS := preload("res://generated/starcity/art/icons/swords.svg")
const SHIELD := preload("res://generated/starcity/art/icons/shield.svg")
const FORMS := ["FaceUpAttack","FaceDownAttack","FaceUpDefence","FaceDownDefence"]

var _body: VBoxContainer
var _carrier := Control.new()
var _preview: Control
var _halo := Panel.new()
var _defense := false
var _hover: Tween

func present(item: Dictionary, sleeve: Texture2D, width: float) -> void:
	var defense: bool = item.position in ["FaceUpDefence","FaceDownDefence"]
	_defense = defense
	var covered: bool = item.position in ["FaceDownAttack","FaceDownDefence"]
	var ink := UI.LIGHT if defense else UI.GOLD
	var stat := "def" if defense else "atk"
	var value: int = -1 if covered else item.card.get(stat,-1)
	var height := minf(204.0,width-38.0)
	custom_minimum_size = Vector2(width,height+92)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	accessibility_name = item.label
	if value >= 0: accessibility_description = stat.to_upper()+" "+str(value)
	for state in ["normal","hover","pressed","focus","hover_pressed"]:
		var focus: bool = state == "focus"
		var base := Color("102b43") if state=="normal" else Color("184260")
		var style := UI.Style.panel(Color.TRANSPARENT if focus else base.lerp(ink,0.055),7)
		style.set_border_width_all(2 if focus else 1)
		style.border_color = Color.WHITE if focus else Color(ink,0.48 if state=="normal" else 1.0)
		style.border_width_bottom = 3
		if focus: style.set_expand_margin_all(3)
		add_theme_stylebox_override(state,style)
	var body := UI.Style.column(self,6)
	_body = body
	body.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	body.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,12)
	var preview := CenterContainer.new()
	UI.Style.fill(preview,true)
	body.add_child(preview)
	var dim := Vector2(height*5.0/7.0,height)
	var card: Control
	if covered:
		var back := TextureRect.new()
		back.texture = sleeve
		back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		card = back
	else:
		var front := Face.new()
		front.compact_border = 4
		front.thumbnail_caption = false
		front.setup(item.card,true)
		card = front
	# 容器在每次排序时都会重置直接子节点的旋转。只让它摆放外层占位。
	var mount := Control.new()
	mount.custom_minimum_size = dim
	preview.add_child(mount)
	# 展开、悬停、协议姿态分层。按钮和焦点框不跟随预览运动。
	mount.add_child(_carrier)
	_carrier.size = dim
	_carrier.pivot_offset = dim*0.5
	card.name = "PositionCard"
	_preview = card
	_carrier.add_child(card)
	card.size = dim
	card.pivot_offset = dim*0.5
	card.rotation = PI/2 if defense else 0.0
	var glow := UI.Style.panel(Color("061323"),7)
	glow.shadow_color = Color(ink,0.64)
	glow.shadow_size = 18
	_halo.add_theme_stylebox_override("panel",glow)
	_halo.show_behind_parent = true
	card.add_child(_halo)
	_halo.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,2)
	_halo.modulate.a = 0.28
	mouse_entered.connect(_lift.bind(true))
	mouse_exited.connect(_lift.bind(false))
	var row := UI.Style.row(body,10)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	var icon := TextureRect.new()
	icon.texture = SHIELD if defense else SWORDS
	icon.custom_minimum_size = Vector2(26,26)
	icon.size_flags_vertical = SIZE_SHRINK_CENTER
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.self_modulate = ink
	row.add_child(icon)
	var label := UI.Style.label(item.label,22 if width>=235 else 18,ink)
	label.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	row.add_child(label)
	if value >= 0:
		var number := UI.Style.label(str(value),29 if width>=235 else 23,Color.WHITE)
		number.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
		row.add_child(number)

# 先从中心向外分牌，再转到横向守备。转动最宽时缩小牌角，避免压住下方数值。
func unfold(progress: float, side: float) -> void:
	var spread := 1.0 - pow(1.0-progress,3.0)
	var turn := smoothstep(0.08,0.96,progress)
	_carrier.position = Vector2(-side*42.0,13.0)*(1.0-spread)
	_carrier.rotation = (-PI*0.5 if _defense else -0.14)*(1.0-turn)
	var grow := smoothstep(0.02,1.0,progress)
	var tuck := 0.10*sin(PI*turn) if _defense else 0.0
	_carrier.scale = Vector2.ONE*(0.72+0.28*grow-tuck)
	_carrier.modulate.a = lerpf(0.48,1.0,smoothstep(0.0,0.53,progress))

func _lift(over: bool) -> void:
	if _hover: _hover.kill()
	if not is_inside_tree() or not _preview or get_tree().root.get_meta("reduce_motion",false): return
	_hover = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_hover.tween_property(_preview,"scale",Vector2.ONE*(1.045 if over else 1.0),0.23)
	_hover.tween_property(_preview,"position:y",-4.0 if over else 0.0,0.23)
	_hover.tween_property(_halo,"modulate:a",0.95 if over else 0.28,0.19)

func settle() -> void:
	if _hover: _hover.kill()
	unfold(1.0,0.0)
	_preview.scale = Vector2.ONE
	_preview.position = Vector2.ZERO
	_halo.modulate.a = 0.28

# 退场层只接收静态图文，原按钮和带票据的回调仍由询问窗口立即回收。
func transfer_visual(target: Control) -> void:
	if _hover: _hover.kill()
	_body.reparent(target,false)
	_body.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,12)
	_preview = null
