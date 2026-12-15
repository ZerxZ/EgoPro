extends Control
## 横幅只消费已公开的发动记录。所有动作都采样同一段外部进度，暂停和快进不依赖系统时钟。
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Sheet := preload("res://generated/egogui/cards/card_sheet.gd")
const Art := preload("res://generated/egogui/cards/card_texture.gd")
const Band := preload("effect_cut_in.gdshader")
const LIFT := 0.15

var _band := ShaderMaterial.new()
var _mount := Panel.new()
var _rim := UI.Style.panel(UI.INK,9)
var _card: Control
var _copy := VBoxContainer.new()
var _tab := PanelContainer.new()
var _plate := UI.Style.panel(UI.LIGHT,3)
var _bolt := TextureRect.new()
var _event := UI.Style.label("",23,UI.INK)
var _title := UI.Style.label("",53,Color.WHITE)
var _detail := UI.Style.label("",27,Color("e4f6ff"))
var _center := Vector2.ZERO
var _line := Vector2.ZERO
var _unit := 1.0
var _time := 0.0
var origin := Rect2()

func _ready() -> void:
	hide()
	z_index = 2
	mouse_filter = MOUSE_FILTER_IGNORE
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	var strip := ColorRect.new()
	_band.shader = Band
	strip.material = _band
	add_child(strip)
	strip.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_mount.size = Sheet.SIZE
	_mount.pivot_offset = Sheet.SIZE/2
	_rim.set_border_width_all(3)
	_rim.set_expand_margin_all(3)
	_rim.shadow_size = 34
	_mount.add_theme_stylebox_override("panel",_rim)
	add_child(_mount)
	add_child(_copy)
	_copy.alignment = BoxContainer.ALIGNMENT_CENTER
	_tab.size_flags_horizontal = SIZE_SHRINK_BEGIN
	_plate.skew.x = 0.26
	_plate.content_margin_left = 18
	_plate.content_margin_right = 18
	_plate.content_margin_top = 4
	_plate.content_margin_bottom = 4
	_tab.add_theme_stylebox_override("panel",_plate)
	_copy.add_child(_tab)
	var row := UI.Style.row(_tab,8)
	_bolt.texture = preload("res://generated/starcity/art/icons/zap.svg")
	_bolt.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_bolt.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_bolt.self_modulate = UI.INK
	row.add_child(_bolt)
	row.add_child(_event)
	_event.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_detail.max_lines_visible = 3
	_detail.add_theme_constant_override("line_spacing",5)
	for label in [_title,_detail]:
		label.clip_text = label == _title
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.add_theme_color_override("font_shadow_color",Color("01091fe6"))
		label.add_theme_constant_override("shadow_offset_y",3)
		_copy.add_child(label)
	resized.connect(_fit)

func begin(cue: Dictionary, words: Dictionary) -> void:
	finish()
	var card: Dictionary = cue.get("card",{})
	if card.get("hidden",false) or card.get("id",0)<=0 or not card.has("name") or cue.side not in ["A","B"]: return
	var enemy: bool = cue.side=="B"
	var tint := UI.PINK if enemy else UI.LIGHT
	_plate.bg_color = tint
	_rim.border_color = tint.lightened(0.35)
	_rim.shadow_color = Color(tint,0.64)
	_event.text = words["duel.trigger"].format({"side":words["duel.enemy" if enemy else "duel.you"],"n":cue.link})
	_title.text = card.name
	_detail.text = effect_text(card,cue)
	# 本机卡库只有整段卡文时可用于阅读，不能据此推断某一效果的序号。
	if cue.index<0 and card.get("external",false) and card.get("printed",[]).size()==1:
		_detail.text = card.printed[0]
	_detail.visible = not _detail.text.is_empty()
	var picture := Art.read(card.get("art",""))
	var face := Face.new()
	face.style_override = Face.showcase_style(get_tree().root)
	_mount.add_child(face)
	face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	face.setup(card,false,picture)
	_card = face
	if not picture and card.has("full_art"): picture = Art.read(card.full_art.portrait)
	_band.set_shader_parameter("picture",picture)
	_band.set_shader_parameter("has_picture",picture!=null)
	_band.set_shader_parameter("ratio",picture.get_size().aspect() if picture else 1.0)
	_band.set_shader_parameter("tint",tint)
	_time = 0.0
	show()
	_fit()

static func effect_text(card: Dictionary, cue: Dictionary) -> String:
	if cue.pendulum: return card.get("pendulum_effect","")
	var i: int = cue.index
	var printed: PackedStringArray = card.get("printed",PackedStringArray())
	return printed[i] if i>=0 and i<printed.size() else ""

func _fit() -> void:
	if not _card or size.x<=0 or size.y<=0: return
	_unit = minf(size.y/900.0,size.x/1350.0)
	var span := 372.0*_unit
	var width := minf(size.x*0.88,1260.0*_unit)
	var mid := size*Vector2(0.5,0.45)
	var left := mid.x-width*0.5
	_center = Vector2(left+188.0*_unit,mid.y+span*0.057)
	var copy_width := width-457.0*_unit
	_line = Vector2(left+457.0*_unit,mid.y-span*0.46)
	_copy.add_theme_constant_override("separation",roundi(10.0*_unit))
	_bolt.custom_minimum_size.x = 25.0*_unit
	_event.add_theme_font_size_override("font_size",roundi(23.0*_unit))
	var heading := _title.get_theme_font("font")
	var natural := heading.get_string_size(_title.text,HORIZONTAL_ALIGNMENT_LEFT,-1,50).x
	var px := clampf(50.0*copy_width/maxf(natural+4,1.0),35.0*_unit,54.0*_unit)
	_title.add_theme_font_size_override("font_size",floori(px))
	_detail.add_theme_font_size_override("font_size",roundi(27.0*_unit))
	_detail.custom_minimum_size.y = 112.0*_unit
	_copy.size = Vector2(copy_width,span*0.84)
	_band.set_shader_parameter("extent",size)
	_band.set_shader_parameter("span",span)
	_band.set_shader_parameter("stage_x",_center.x)
	animate(_time)

func animate(t: float) -> void:
	if not _card: return
	_time = clampf(t,0.0,1.0)
	var on_field := origin.has_area()
	var stage := maxf(0.,(_time-LIFT)/(1.-LIFT)) if on_field else _time
	_band.set_shader_parameter("progress",stage)
	var slide := 1.0-pow(1.0-minf(1.0,stage/0.22),3.0)
	var out := smoothstep(0.84,1.0,stage)
	var bloom := sin(PI*smoothstep(0.06,0.32,stage))
	var drift := Vector2(300.0*(slide-1.0)+110.0*out,12.0*cos(stage*PI))
	var center := _center+drift*_unit
	var zoom := Vector2.ONE*_unit*(0.59+0.155*slide+0.04*bloom-0.09*out)
	var angle := lerpf(-0.25,-0.085,slide)+0.04*out
	var reveal := smoothstep(.025,.12,stage)
	if on_field:
		# 只从已确认的场格起飞。同名卡、手牌和未知来源都不反查位置。
		var fly := smoothstep(.13,.31,_time)
		var rise := smoothstep(.02,.13,_time)
		var height := origin.size.y*(.83+.29*rise)
		var start := origin.get_center()+Vector2.UP*(.11*rise*origin.size.y)
		center = start.lerp(_center+Vector2(110.*out,drift.y)*_unit,fly)
		zoom = (Vector2(maxf(.001,smoothstep(.02,.094,_time)),1.)*height/Sheet.SIZE.y).lerp(zoom,fly)
		angle *= fly
		bloom += 2.4*sin(PI*smoothstep(.02,.195,_time))
		reveal = smoothstep(.022,.067,_time)
	_mount.position = center-_mount.pivot_offset
	_mount.scale = zoom
	_mount.rotation = angle
	_mount.modulate = Color(1.0+bloom*0.14,1.0+bloom*0.1,1.0+bloom*0.08,reveal*(1.0-out))
	_copy.position = _line+Vector2.RIGHT*_unit*(70.0*(1.0-smoothstep(0.03,0.18,stage))+105.0*out)
	_tab.modulate.a = smoothstep(.035,.11,stage)*(1.0-out)
	_title.modulate.a = smoothstep(.055,.135,stage)*(1.0-out)
	_detail.modulate.a = smoothstep(.085,.18,stage)*(1.0-out)

func finish() -> void:
	hide()
	origin = Rect2()
	if _card:
		_card.hide()
		_card.queue_free()
		_card = null
	_band.set_shader_parameter("picture",null)
	_event.text = ""
	_title.text = ""
	_detail.text = ""
