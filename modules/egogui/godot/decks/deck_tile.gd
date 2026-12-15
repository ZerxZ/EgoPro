extends Button
## 牌盒只消费当前可见的三张封面。焦点、悬停和玩家选择各自独立。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const EMPHASIS := Color("edf7ff")

@onready var _plate: ShaderMaterial = $Surface.material
var _description := ""
var _chosen := false
var _create := false
var _over := false
var _lift := 0.0
var _motion: Tween

func _ready() -> void:
	_plate.set_shader_parameter("night",Palette.night())
	_plate.set_shader_parameter("glow_color",Palette.glow())
	_plate.set_shader_parameter("selection_color",Palette.gold())
	for state in ["normal","hover","pressed","hover_pressed","focus","disabled"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	$Title.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	$Title.add_theme_color_override("font_color",EMPHASIS)
	$Caption.add_theme_color_override("font_color",Color("bacce4"))
	$SourceBadge.add_theme_color_override("font_color",Palette.glow().lerp(EMPHASIS,0.28))
	$Badge.add_theme_font_size_override("font_size",14)
	$Badge.add_theme_color_override("font_color",Palette.glow())
	var tag := StyleBoxFlat.new()
	tag.bg_color = Color(Palette.deep(),0.97)
	tag.corner_radius_bottom_left = 9
	tag.corner_detail = 1
	tag.border_color = Color(Palette.glow(),0.55)
	tag.border_width_bottom = 1
	tag.border_width_left = 1
	tag.set_content_margin_all(3)
	tag.content_margin_left = 9
	tag.content_margin_right = 8
	$Badge.add_theme_stylebox_override("normal",tag)
	mouse_entered.connect(_hover.bind(true))
	mouse_exited.connect(_hover.bind(false))
	focus_entered.connect(_highlight)
	focus_exited.connect(_highlight)
	resized.connect(_fit)

func setup(title: String, cards: Array, accent: Color, badge := "", subtitle := "") -> void:
	$Title.text = title.replace(" · ","·")
	$Caption.text = subtitle
	$Caption.visible = not subtitle.is_empty()
	$Badge.text = badge
	$Badge.visible = not badge.is_empty()
	$Display/Case.self_modulate = accent.lerp(Color.WHITE,0.12)
	_plate.set_shader_parameter("accent",accent)
	_description = "  ".join([title,badge,subtitle]).strip_edges()
	set_cards(cards)
	set_source("")

## 来源独占封面上方左侧，状态留在右上角。空来源沿用原有封面大小。
func set_source(caption: String) -> void:
	$SourceBadge.text = caption
	$SourceBadge.visible = not caption.is_empty()
	accessibility_name = _description if caption.is_empty() else _description + "  " + caption
	tooltip_text = accessibility_name
	_fit()

func setup_create(title: String, resume: bool) -> void:
	_create = true
	_plate.set_shader_parameter("create_slot",true)
	$Display.hide()
	$Badge.hide()
	$SourceBadge.hide()
	$Caption.hide()
	$Title.visible = resume
	$Title.text = title
	accessibility_name = title
	tooltip_text = title
	var plus := TextureRect.new()
	plus.name = "Plus"
	plus.texture = preload("create.svg")
	plus.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	plus.mouse_filter = MOUSE_FILTER_IGNORE
	plus.self_modulate = Palette.glow()
	add_child(plus)
	_fit()

func set_cards(cards: Array) -> void:
	for old in %Covers.get_children():
		%Covers.remove_child(old)
		old.queue_free()
	for i in [2,1,0]:
		var face := Face.new()
		face.mouse_filter = MOUSE_FILTER_IGNORE
		face.size = Vector2(57,80)
		face.pivot_offset = face.size/2
		face.compact_border = 2.2
		face.thumbnail_caption = false
		%Covers.add_child(face)
		face.setup(cards[i] if i<cards.size() else {},true)
	_lift_cards(_lift)

func _lift_cards(amount: float) -> void:
	_lift = amount
	if _create: return
	for face: Control in %Covers.get_children():
		var side := 0 if face.get_index()==2 else (1 if face.get_index()==0 else -1)
		face.rotation = deg_to_rad(side*(23.0+amount*4.0))
		face.position = Vector2(100+side*(36+amount*4),54+absi(side)*11-amount*5)-face.pivot_offset

func _fit() -> void:
	if not is_node_ready() or minf(size.x,size.y)<10: return
	_plate.set_shader_parameter("extent",size)
	var compact: bool = $Caption.visible
	var base := size.y-(58 if compact else 41)
	var zoom := minf((size.x-12)/180.0,base/146.0)
	if $SourceBadge.visible:
		zoom = minf(zoom,(base-27)/134.0)
	$Display.scale = Vector2.ONE*zoom
	$Display.position = Vector2(size.x/2-100*zoom,base-134*zoom)
	var width := size.x-18
	_fit_text($Title,width,20,16)
	$Title.position = Vector2(9,base)
	$Title.size = Vector2(width,31)
	$Caption.add_theme_font_size_override("font_size",16)
	$Caption.position = Vector2(12,base+29)
	$Caption.size = Vector2(size.x-24,22)
	if $Badge.visible:
		var badge_font: Font = $Badge.get_theme_font("font")
		var badge_width := badge_font.get_string_size($Badge.text,HORIZONTAL_ALIGNMENT_LEFT,-1,14).x+20
		$Badge.size = Vector2(minf(size.x*0.58,badge_width),25)
		$Badge.position = Vector2(size.x-$Badge.size.x-4,3)
	if $SourceBadge.visible:
		var right: float = $Badge.position.x if $Badge.visible else size.x
		var available := maxf(0,right-24)
		_fit_text($SourceBadge,available,16,14)
		$SourceBadge.position = Vector2(17,5)
		$SourceBadge.size = Vector2(available,24)
	if _create and has_node("Plus"):
		var diameter := minf(size.x,size.y)*0.46
		$Plus.size = Vector2.ONE*diameter
		$Plus.position = (size-$Plus.size)*0.5-Vector2(0,12 if $Title.visible else 0)

func _fit_text(label: Label, width: float, points: int, minimum: int) -> void:
	var font := label.get_theme_font("font")
	while points>minimum and font.get_string_size(label.text,HORIZONTAL_ALIGNMENT_LEFT,-1,points).x>width:
		points -= 1
	label.add_theme_font_size_override("font_size",points)

func select(active: bool) -> void:
	_chosen = active
	_plate.set_shader_parameter("active",float(active))
	$Title.add_theme_color_override("font_color",Palette.gold() if active else EMPHASIS)
	_highlight()

func _hover(value: bool) -> void:
	_over = value
	_highlight()

func _highlight() -> void:
	# 长列表定位到新行时，上一行的牌盒可能先被回收，下一帧才收到焦点离开。
	if not is_inside_tree(): return
	var hot := not disabled and (_over or has_focus())
	_plate.set_shader_parameter("hover",float(hot))
	if _create: return
	var target := 1.0 if hot else (0.5 if _chosen else 0.0)
	if _motion: _motion.kill()
	if get_tree().root.get_meta("reduce_motion",false): _lift_cards(target)
	else:
		_motion = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_motion.tween_method(_lift_cards,_lift,target,0.16)
