extends PanelContainer
## 进度条的输入只提出目标帧，程序回写当前进度时不发出新的请求。

signal seek_requested(index: int)
signal toggle_requested
signal speed_requested

const Style := preload("res://generated/egogui/skin.gd")
const HUD := preload("../match/chrome.gd")
const SKIP := preload("res://generated/starcity/art/icons/skip-forward.svg")
const STEP := preload("res://generated/starcity/art/icons/chevron-right.svg")
const PLAY := preload("res://generated/starcity/art/icons/play.svg")
const PAUSE := preload("res://generated/starcity/art/icons/pause.svg")
const RESTART := preload("res://generated/starcity/art/icons/refresh-cw.svg")

var _words: Dictionary
var _end := 0
var _play: Button
var _speed: Button
var _position: Label
var _slider := HSlider.new()
var _steps: Array[Button] = []

func setup(words: Dictionary, length: int, personal: bool) -> void:
	_words = words
	_end = length-1
	HUD.panel(self,HUD.LIGHT,14)
	_step("ReplayFirst","first",SKIP,true,func(): seek_requested.emit(0))
	_step("ReplayPrev","prev",STEP,true,func(): seek_requested.emit(int(_slider.value)-1))
	_play = HUD.button(%Controls,"ReplayPlay","",toggle_requested.emit,true,56)
	_play.custom_minimum_size.x = 130
	_step("ReplayNext","next",STEP,false,func(): seek_requested.emit(int(_slider.value)+1))
	_step("ReplayLast","last",SKIP,false,func(): seek_requested.emit(_end))
	_speed = HUD.button(%Controls,"ReplaySpeed","",speed_requested.emit,false,56)
	_speed.icon = preload("res://generated/starcity/art/icons/fast-forward.svg")
	_speed.custom_minimum_size.x = 100
	_speed.tooltip_text = words["replay.speed"]
	var heading := Style.label(words["replay.self" if personal else "replay.loan"],20,HUD.LIGHT)
	%Track.add_child(heading)
	_slider.name = "ReplaySeek"
	_slider.accessibility_name = words["replay.seek"]
	_slider.custom_minimum_size = Vector2(140,46)
	_slider.max_value = _end
	_slider.step = 1
	_slider.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_slider.editable = _end>0
	for icon in ["grabber","grabber_highlight"]:
		_slider.add_theme_icon_override(icon,preload("res://generated/starcity/art/icons/gem.svg"))
	for state in ["slider","grabber_area","grabber_area_highlight"]:
		var ink := Color("24405a") if state=="slider" else HUD.LIGHT if state=="grabber_area" else HUD.GOLD
		var line := Style.panel(ink,4)
		line.content_margin_top = 4
		line.content_margin_bottom = 4
		_slider.add_theme_stylebox_override(state,line)
	Style.fill(_slider)
	%Track.add_child(_slider)
	_slider.drag_started.connect(func(): seek_requested.emit(int(_slider.value)))
	_slider.value_changed.connect(func(value: float): seek_requested.emit(roundi(value)))
	_position = Style.label("",21,HUD.FOREGROUND)
	_position.name = "ReplayPosition"
	_position.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_position.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	_position.custom_minimum_size.x = 120
	%Track.add_child(_position)

func _step(id: String, key: String, icon: Texture2D, reverse: bool, action: Callable) -> void:
	var button := HUD.button(%Controls,id,"",action,false,56)
	button.custom_minimum_size.x = 62
	button.accessibility_name = _words["replay."+key]
	button.tooltip_text = button.accessibility_name
	var glyph := TextureRect.new()
	glyph.texture = icon
	glyph.flip_h = reverse
	glyph.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	glyph.mouse_filter = MOUSE_FILTER_IGNORE
	button.add_child(glyph)
	glyph.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_steps.append(button)

func fit(portrait: bool) -> void:
	%Dock.vertical = portrait
	%Dock.add_theme_constant_override("separation",2 if portrait else 24)

func display(index: int, playing: bool, rate: int) -> void:
	_slider.set_value_no_signal(index)
	_position.text = "%d / %d" % [index+1,_end+1]
	_play.icon = PAUSE if playing else RESTART if index==_end else PLAY
	_play.text = _words["arena.pause" if playing else "replay.restart" if index==_end else "replay.play"]
	_play.disabled = _end==0
	_speed.text = str(rate)+"×"
	_speed.disabled = _end==0
	for i in _steps.size():
		var button := _steps[i]
		var inactive := index==0 if i<2 else index==_end
		if inactive and button.has_focus(): _play.grab_focus()
		button.disabled = inactive
		button.modulate.a = 0.48 if inactive else 1.0

func focus_play() -> void:
	_play.grab_focus.call_deferred()
