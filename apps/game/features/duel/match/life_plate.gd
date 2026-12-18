extends Control
## 真人和观战共用。LP 数字随公开值立刻改变，只有血条残影参与补间。
const UI := preload("chrome.gd")
@onready var _glass: ShaderMaterial = $Glass.material
var _enemy := false
var _compact := false
var _tag := false
var _status: Label
var _life := -1
var _peak := 1
var _effect: Tween

func _ready() -> void:
	$Glass.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	$Glass.texture = UI.compass_texture()
	var figures: Font = get_tree().root.get_meta("card_numbers")
	%LP.add_theme_font_override("font", figures)
	%Value.add_theme_font_override("font", figures)
	%Change.add_theme_font_override("font", figures)
	%Caption.add_theme_font_override("font", get_tree().root.get_meta("card_heading"))
	$Dismiss.timeout.connect(%Change.hide)
	%Change.visibility_changed.connect(func(): %Hand.visible = not %Change.visible)
	resized.connect(_fit)

func setup(enemy: bool, caption: String, compact := false) -> void:
	_enemy = enemy
	_compact = compact
	var tint := UI.PINK if enemy else UI.LIGHT
	_glass.set_shader_parameter("enemy", enemy)
	%LP.add_theme_color_override("font_color", tint)
	%Caption.add_theme_color_override("font_color", UI.GOLD if compact else tint)
	set_caption(caption)
	if compact:
		custom_minimum_size.y = 63
		%Caption.add_theme_font_size_override("font_size", 15)
		%LP.add_theme_font_size_override("font_size", 19)
		$Inset/Line.add_theme_constant_override("separation", 6)
	if compact or enemy:
		$Inset/Line.move_child($Inset/Line/Identity, 2)
		%Caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		%Hand.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_fit()

func enable_tag() -> void:
	_tag = true
	%LP.add_theme_font_size_override("font_size",19)
	$Inset/Line.add_theme_constant_override("separation",6)
	%Caption.resized.connect(_fit_name)
	if not _enemy:
		_status = UI.Style.label("",16,UI.GOLD)
		_status.hide()
		%Hand.get_parent().add_child(_status)
		%Change.visibility_changed.connect(_fit_status)
	_fit()

func _fit_name() -> void:
	if %Caption.size.x<=0: return
	var px := 19
	var font: Font = %Caption.get_theme_font("font")
	while px>15 and font.get_string_size(%Caption.text,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x>%Caption.size.x-2:
		px -= 1
	if %Caption.get_theme_font_size("font_size")!=px:
		%Caption.add_theme_font_size_override("font_size",px)

func _fit_status() -> void:
	_status.visible = not _status.text.is_empty() and not %Change.visible

func _fit() -> void:
	var emblem := not _compact and size.x >= (360 if _tag else 295)
	_glass.set_shader_parameter("extent", size)
	_glass.set_shader_parameter("emblem", emblem)
	var start := roundi(size.y * 0.96) if emblem else 13
	$Inset.add_theme_constant_override("margin_left", 16 if _enemy else start)
	$Inset.add_theme_constant_override("margin_right", start if _enemy else 16)
	if _tag: _fit_value()

func _fit_value() -> void:
	var px := 37 if _compact else 46
	if _tag: px = 36 if size.x < 300 else 42
	var digits: int = %Value.text.length()
	%Value.add_theme_font_size_override("font_size", maxi(21, px - maxi(0, digits - 5) * 4))

func present(lp: int, hand: String, first := false) -> void:
	%Hand.text = hand
	if _compact: %Caption.visible = first
	if _life == lp: return
	var old := _life
	_life = lp
	_peak = maxi(_peak, lp)
	%Value.text = str(lp)
	_fit_value()
	var ratio := float(lp) / _peak
	_glass.set_shader_parameter("life", ratio)
	if _effect: _effect.kill()
	_trail(ratio)
	%Value.modulate = Color.WHITE
	if old <= 0: return
	var change := lp - old
	var tint := UI.PINK if change < 0 else Color("85ffc6")
	if not _compact:
		%Change.text = "LP  %+d" % change
		%Change.size_flags_horizontal = SIZE_EXPAND_FILL
		%Change.horizontal_alignment = %Hand.horizontal_alignment
		%Change.add_theme_color_override("font_color", tint)
		%Change.show()
		$Dismiss.start()
	if get_tree().root.get_meta("reduce_motion", false): return
	%Value.modulate = tint
	_effect = create_tween().set_parallel()
	_effect.tween_property(%Value, "modulate", Color.WHITE, 0.44)
	if change < 0:
		_trail(float(old) / _peak)
		_effect.tween_method(_trail, float(old) / _peak, ratio, 0.36).set_delay(0.12).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)

func change_life(delta: int, depleted := false) -> void:
	# 同批可能先有绝对 LP 更新，归零以收包时的确认结果为准。
	if depleted: present(0,%Hand.text)
	elif _life >= 0: present(maxi(0,_life+delta),%Hand.text)

func value_center() -> Vector2:
	return %Value.get_global_transform()*(%Value.size*.5)

func _trail(ratio: float) -> void:
	_glass.set_shader_parameter("trail", ratio)

func set_caption(caption: String, status := "") -> void:
	if %Caption.text!=caption:
		if _tag:
			$Dismiss.stop()
			%Change.hide()
		%Caption.text = caption
		%Caption.tooltip_text = caption
		if _tag: _fit_name()
	if _status and _status.text!=status:
		_status.text = status
		_fit_status()
