extends Control
## 横幅只显示已选中的一句话。计时、暂停和退出由各自的播放队列负责。
const UI := preload("../match/chrome.gd")
const Art := preload("../arena/seat_art.gd")
enum Stage { TURN, EFFECT, WATCH, HANDOFF }

var _surface := ColorRect.new()
var _shader := ShaderMaterial.new()
var _actor := UI.Style.label("",23,UI.GOLD)
var _words := UI.Style.label("",34,Color.WHITE)
var _picture: Texture2D
var _stage := Stage.EFFECT
var _place := Vector2.ZERO
var _time := 0.0
var _unit := 1.0
var _enemy := true
var _side := false
var _watch_slot: Rect2

func dock_watch(slot: Rect2) -> void:
	if slot==_watch_slot: return
	_watch_slot = slot
	_fit()

func _ready() -> void:
	hide()
	mouse_filter = MOUSE_FILTER_IGNORE
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_shader.shader = preload("portrait_band.gdshader")
	_surface.material = _shader
	add_child(_surface)
	_actor.add_theme_font_override("font", get_tree().root.get_meta("card_emphasis"))
	_words.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_words.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_words.max_lines_visible = 2
	for label in [_actor,_words]:
		label.clip_text = true
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.add_theme_color_override("font_shadow_color",Color("010617"))
		label.add_theme_constant_override("shadow_offset_y",2)
		label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		_surface.add_child(label)
	resized.connect(_fit)

func begin(speech: Dictionary, stage: Stage, caption: String, enemy := true) -> void:
	_stage = stage
	_enemy = enemy
	_actor.text = speech.name if caption.is_empty() else speech.name+"    ·    "+caption
	_words.text = speech.text
	_picture = Art.texture(speech.portrait)
	var tint := UI.PINK if enemy else UI.LIGHT
	_shader.set_shader_parameter("portrait",_picture)
	_shader.set_shader_parameter("accent",tint)
	_shader.set_shader_parameter("has_portrait",_picture!=null)
	_shader.set_shader_parameter("still",stage!=Stage.TURN)
	_time = 0.0
	show()
	_fit()

func _fit() -> void:
	if not visible or size.x<=0 or size.y<=0: return
	var wide := size.x>=size.y
	_side = _stage==Stage.WATCH and wide and size.x>size.y*1.35
	_shader.set_shader_parameter("stacked",_side)
	if _side:
		_side_layout()
		animate(_time)
		return
	_unit = minf(size.x/1390.0,size.y/900.0)
	var span := Vector2(1020,230) if _stage==Stage.TURN else Vector2(620,138)
	if _stage==Stage.HANDOFF: span = Vector2(754,166)
	if _stage==Stage.WATCH: span = Vector2(614,128)
	if not wide: _unit = minf(size.x*(0.78 if _stage==Stage.EFFECT else 0.93)/span.x,1.45)
	_surface.size = span*_unit
	_place = (size-_surface.size)*0.5
	if _stage==Stage.EFFECT:
		_place.y = size.y*0.45+190*_unit if wide else size.y*0.45+size.x*0.23
		# 右侧留给连锁来源和逐步播放，口上在卡文下方独立进出。
		if wide: _place.x = minf(_place.x+165*_unit,size.x-290-_surface.size.x)
	elif _stage==Stage.WATCH:
		_place.y = 78*_unit if wide else size.y*0.22
	var box := _surface.size
	if _picture:
		var ratio := _picture.get_size().aspect()
		var crop := 0.62 if ratio>1.0 else 0.36
		var focus := Vector2(0.7,0.31) if ratio>1.0 else Vector2(0.5,0.18)
		_shader.set_shader_parameter("window_size",Vector2(box.aspect()*0.374*crop/ratio,crop))
		_shader.set_shader_parameter("focus",focus)
	var left := box.x*0.107
	var room := box.x*(0.515 if _picture else 0.78)
	_actor.position = Vector2(left,box.y*0.12)
	_actor.size = Vector2(room,box.y*0.27)
	_actor.add_theme_font_size_override("font_size",roundi(box.y*0.144))
	_words.position = Vector2(left,box.y*0.36)
	_words.size = Vector2(room,box.y*0.52)
	var font := _words.get_theme_font("font")
	var natural := font.get_string_size(_words.text,HORIZONTAL_ALIGNMENT_LEFT,-1,36).x
	var px := clampf(36*(room-2)/maxf(natural,1),box.y*0.157,box.y*0.214)
	_words.add_theme_font_size_override("font_size",floori(px))
	animate(_time)

func _side_layout() -> void:
	# 战报留出的独立位置不遮住效果、卡文和场格。
	_unit = _watch_slot.size.y/222. if _watch_slot.has_area() else minf(size.x*0.204/320.0,size.y/830.0)
	var box := Vector2(274,222)*_unit
	_surface.size = box
	_place = _watch_slot.get_center()-box*.5 if _watch_slot.has_area() else Vector2(size.x-box.x-10 if _enemy else 10,size.y*0.50-box.y/2)
	if _picture:
		var ratio := _picture.get_size().aspect()
		var crop := 0.62 if ratio>1.0 else 0.40
		var window := Vector2(box.aspect()*crop/(0.61*ratio),crop)
		# 横幅角色多在画面右边，取景止于原图右缘，避免出现一截底色。
		var center := clampf(1.0-window.x*0.5,0.5,0.69) if ratio>1.0 else 0.5
		_shader.set_shader_parameter("window_size",window)
		_shader.set_shader_parameter("focus",Vector2(center,crop*0.5))
	_actor.position = Vector2(26,113)*_unit
	_actor.size = Vector2(228,34)*_unit
	_actor.add_theme_font_size_override("font_size",roundi(19*_unit))
	_words.position = Vector2(24,145)*_unit
	_words.size = Vector2(226,66)*_unit
	var font := _words.get_theme_font("font")
	var width := font.get_string_size(_words.text,HORIZONTAL_ALIGNMENT_LEFT,-1,24).x
	var pixels := clampf(24.0*222.0/maxf(1.0,width),19,24)
	_words.add_theme_font_size_override("font_size",floori(pixels*_unit))

func animate(t: float) -> void:
	_time = t
	var out := smoothstep(0.85,1.0,t)
	modulate.a = smoothstep(0.0,0.10,t)*(1.0-out)
	if _stage==Stage.WATCH:
		_surface.position = _place
		return
	var intro := 1.0-pow(1.0-minf(t/0.18,1.0),3.0)
	_shader.set_shader_parameter("time_in_shot",t)
	if _stage==Stage.EFFECT:
		_surface.position = _place+Vector2.DOWN*((1.0-intro)*42.0+out*20.0)*_unit
		return
	_surface.position = _place+Vector2.RIGHT*((1.0-intro)*192.0+out*84.0)*_unit

func finish() -> void:
	hide()
	_shader.set_shader_parameter("portrait",null)
	_picture = null
	_actor.text = ""
	_words.text = ""
