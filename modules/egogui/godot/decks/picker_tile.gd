extends "deck_tile.gd"
## 备战专用。共用牌盒的卡面、悬停、手柄焦点和资源请求，不改变工坊的牌盒样式。

const Finish := preload("picker_finish.gd")
const Tick := preload("picker_tick.svg")

var _stamp := PanelContainer.new()
var _blocked := false
var _pop: Tween


func _ready() -> void:
	super()
	_plate = ShaderMaterial.new()
	_plate.shader = preload("picker_tile.gdshader")
	_plate.set_shader_parameter("paper",Finish.tile())
	_plate.set_shader_parameter("sky",Finish.sky())
	$Surface.material = _plate
	$SourceBadge.add_theme_color_override("font_color",Finish.source_ink())
	var seal := Finish.Skylight.panel(Palette.gold(),15)
	seal.shadow_color = Color(Palette.night(),0.18)
	seal.shadow_size = 3
	seal.shadow_offset = Vector2(0,2)
	seal.set_content_margin_all(5)
	_stamp.add_theme_stylebox_override("panel",seal)
	_stamp.mouse_filter = MOUSE_FILTER_IGNORE
	_stamp.size = Vector2(30,30)
	_stamp.pivot_offset = _stamp.size*0.5
	_stamp.hide()
	add_child(_stamp)
	var tick := TextureRect.new()
	tick.texture = Tick
	tick.self_modulate = Palette.on_gold()
	tick.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	tick.mouse_filter = MOUSE_FILTER_IGNORE
	_stamp.add_child(tick)


func set_blocked(blocked: bool) -> void:
	_blocked = blocked
	$Display.modulate = Color(0.82,0.87,0.94,0.55) if blocked else Color.WHITE
	$Caption.add_theme_color_override("font_color",Finish.warning() if blocked else Finish.secondary())


func select(active: bool) -> void:
	var changed := active and not _chosen
	super(active)
	$Title.add_theme_color_override("font_color",Finish.secondary() if _blocked else Palette.ink())
	_stamp.visible = active and not _blocked
	_fit()
	if not changed or not _stamp.visible or get_tree().root.get_meta("reduce_motion",false): return
	if _pop: _pop.kill()
	_stamp.scale = Vector2.ONE*0.66
	_pop = create_tween().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_pop.tween_property(_stamp,"scale",Vector2.ONE,0.19)
	_pop.parallel().tween_method(_shine,-0.5,1.3,0.31).set_trans(Tween.TRANS_SINE)


func _shine(position_x: float) -> void:
	_plate.set_shader_parameter("sweep",position_x)


func _fit() -> void:
	if not is_node_ready() or minf(size.x,size.y)<10: return
	super()
	_stamp.position = Vector2(size.x-37,7)
	var available := size.x-(52 if _stamp.visible else 24)
	_fit_text($SourceBadge,available,16,14)
	$SourceBadge.position = Vector2(12,4)
	$SourceBadge.size = Vector2(available,24)
	# 为来源保留首行，牌盒上缘与三张封面绽开时都不越过文字。
	var base := size.y-55
	var zoom := minf((size.x-12)/180.0,(base-21)/134.0)
	$Display.scale = Vector2.ONE*zoom
	$Display.position = Vector2(size.x*0.5-100*zoom,base-134*zoom)
	$Title.position.y = base
	$Caption.position.y = base+25
