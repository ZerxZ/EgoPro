extends VBoxContainer
## 只在事件实际播放到时登记一环。跟随处理顺序，跨询问保留同一条连锁。
signal inspect(card: Dictionary)
signal toggle
signal step

const UI := preload("chrome.gd")
const Art := preload("res://generated/egogui/cards/card_texture.gd")
const LocalPrint := preload("res://generated/egogui/cards/local_print.gd")
const Pause := preload("res://generated/starcity/art/icons/pause.svg")
const Play := preload("res://generated/starcity/art/icons/play.svg")
const Next := preload("res://generated/starcity/art/icons/skip-forward.svg")

var _words: Dictionary
var _links := {}
var _chain_id := 0
var _current := 0
var _tabs := HBoxContainer.new()
var _source := Button.new()
var _art := TextureRect.new()
var _request: Art.Request
var _art_card: Dictionary
var _side := UI.Style.label("",16,UI.GOLD)
var _title := UI.Style.label("",18,UI.FOREGROUND)
var _pause: Button
var _bar := ProgressBar.new()

func setup(words: Dictionary) -> void:
	_words = words
	z_index = 2
	mouse_filter = MOUSE_FILTER_IGNORE
	add_theme_constant_override("separation",6)
	add_child(_tabs)
	_tabs.add_theme_constant_override("separation",5)
	_source.name = "CueSource"
	UI.dress(_source,false,true)
	_source.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_source.custom_minimum_size.y = 76
	_source.pressed.connect(func(): _inspect(_current))
	add_child(_source)
	_art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_art.mouse_filter = MOUSE_FILTER_IGNORE
	_art.position = Vector2(6,5)
	_art.size = Vector2(59,66)
	_source.add_child(_art)
	var eye := TextureRect.new()
	eye.texture = preload("res://generated/starcity/art/icons/eye.svg")
	eye.mouse_filter = MOUSE_FILTER_IGNORE
	eye.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	eye.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	eye.self_modulate = UI.LIGHT
	_source.add_child(eye)
	eye.set_anchors_preset(PRESET_TOP_RIGHT)
	eye.position = Vector2(_source.size.x-30,5)
	eye.size = Vector2(18,18)
	for label in [_side,_title]:
		label.clip_text = true
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_source.add_child(label)
		label.set_anchors_preset(PRESET_TOP_WIDE)
		label.offset_left = 76
		label.offset_right = -36 if label==_side else -7
		label.offset_top = 2 if label==_side else 25
		label.offset_bottom = 27 if label==_side else 73
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_title.max_lines_visible = 2
	_title.add_theme_constant_override("line_spacing",-2)
	_title.resized.connect(_fit_title)
	_bar.show_percentage = false
	_bar.max_value = 1.0
	_bar.step = 0.0
	_bar.custom_minimum_size.y = 4
	_bar.add_theme_stylebox_override("background",UI.Style.panel(UI.INK,2))
	add_child(_bar)
	var row := UI.Style.row(self,7)
	_pause = UI.button(row,"PauseCue","",toggle.emit)
	_pause.tooltip_text = words["duel.cue.pause_hint"]
	var next := UI.button(row,"NextCue",words["duel.cue.next"],step.emit)
	next.icon = Next
	next.tooltip_text = words["duel.cue.next_hint"]
	for button in [_pause,next]:
		button.add_theme_constant_override("icon_max_width",20)
		button.add_theme_constant_override("h_separation",8)
		UI.Style.fill(button)
	set_paused(false)
	alignment = BoxContainer.ALIGNMENT_END
	grow_vertical = GROW_DIRECTION_BEGIN

func dock(dim: Vector2, timing: Rect2) -> void:
	# 横屏给查卡、手牌和阶段盘留空，竖屏使用时点下方的行动区。
	var wide := dim.x>=dim.y
	var width := 260.0 if wide else minf(440.0,dim.x-36)
	size = Vector2(width,get_combined_minimum_size().y)
	position = Vector2(timing.end.x-width,timing.position.y-12-size.y) if wide else Vector2((dim.x-width)*.5,dim.y-36-size.y)

func use_host_controls() -> void:
	_pause.get_parent().hide()

func sync(id: int) -> void:
	if _chain_id==id: return
	_chain_id = id
	_links.clear()
	_current = 0
	_cover({})

func reset() -> void:
	_chain_id = 0
	_links.clear()
	_current = 0
	_cover({})
	_tabs.hide()
	UI.empty(_tabs)
	_source.hide()
	_source.accessibility_name = ""
	_source.tooltip_text = ""
	_title.text = ""
	_side.text = ""
	set_paused(false)
	sample(0.)

func _cover(card: Dictionary) -> void:
	# 请求属于当前已公开的一环。切换来源或重开时，旧缩图不得改写后来的卡。
	if _request and _request.pending: _request.finished.disconnect(_loaded)
	_request = null
	_art_card = {}
	_art.texture = null
	if card.get("read_art",Callable()).is_valid():
		_art_card = card
		_request = card.read_art.call(true)
		if _request.pending: _request.finished.connect(_loaded,CONNECT_ONE_SHOT)
		_loaded()
		return
	_art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_art.texture = Art.read(card.get("art",""),true)
	if not _art.texture and card.has("full_art"):
		_art.texture = Art.read(card.full_art.portrait,true)

func _loaded() -> void:
	_art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_art.texture = LocalPrint.illustration(_request.texture,_art_card)

func present(cue: Dictionary, card: Dictionary) -> void:
	var id: int = cue.get("chain_id",0)
	if id>0: sync(id)
	_current = cue.get("link",0) if id else 0
	if _current and cue.kind=="activate" and card.get("id",0)>0 and card.has("name") and not card.get("hidden",false):
		_links[_current] = {"side":cue.side,"card":card,"void":"","pendulum":cue.pendulum,"done":false,
			"origin":preload("geometry.gd").key(cue.side,cue.zone,cue.slot)}
	_source.visible = _links.has(_current)
	_tabs.hide()
	if not _source.visible: return
	var source: Dictionary = _links[_current]
	for link in cue.finished:
		if _links.has(link): _links[link].done = true
	if cue.kind in ["negated","disabled"]: source.void = cue.kind
	var tint := UI.PINK if source.side=="B" else UI.LIGHT
	var line: String = _words["duel.cue.source"].format({
		"side":_words["duel.enemy" if source.side=="B" else "duel.you"],"n":_current})
	var title: String = source.card.name
	_source.accessibility_name = line+"  "+title
	_source.tooltip_text = title
	var plate := UI.Style.panel(UI.INK,5)
	plate.border_width_left = 3
	plate.border_color = tint
	plate.shadow_size = 8
	plate.shadow_color = Color(tint,.25)
	_source.add_theme_stylebox_override("normal",plate)
	_cover(source.card)
	_art.modulate = Color("8997a9") if source.void else Color.WHITE
	_side.text = line if not source.void else _words["duel.cue."+source.void]
	_side.add_theme_color_override("font_color",tint if not source.void else UI.PINK)
	# 大卡亮相时已写明名称。这里提供效果段落，横幅退出后再接替它标明来源。
	if cue.kind=="activate":
		if cue.pendulum: _side.text = _words["duel.choice_pendulum"]
		elif cue.index>=0: _side.text = _words["duel.choice_effect"].format({"n":cue.index+1})
		_title.text = _words["inspect.zoom"]
	else: _title.text = title
	_fit_title()
	if _links.size()>1: _show_links(cue.resolving)

func _fit_title() -> void:
	if not _title.text or _title.size.x<=0: return
	var font := _title.get_theme_font("font")
	var px := 17
	for candidate in [19,18,17,16]:
		if font.get_string_size(_title.text,HORIZONTAL_ALIGNMENT_LEFT,-1,candidate).x<=_title.size.x-1:
			px = candidate
			break
	if _title.get_theme_font_size("font_size")!=px: _title.add_theme_font_size_override("font_size",px)

func current_source() -> Dictionary:
	return _links.get(_current,{})

# 同一环已经实际离场的格子。来源随 sync/reset 清空，不记录卡号或下一条事件。
func remember_departure(key: String, tint: Color) -> void:
	var source := current_source()
	if not source or source.void or source.done: return
	var gone: Dictionary = source.get("departed",{})
	gone.erase(key)
	gone[key] = tint
	if gone.size()>4: gone.erase(gone.keys().front())
	source.departed = gone

func window(processing := 0) -> Dictionary:
	# 环数超出可用宽度时，保留被无效的环和实际处理环。不为未确认的效果补位。
	var order := _links.keys()
	order.sort()
	var start := clampi(order.find(_current)-2,0,maxi(0,order.size()-5))
	var shown := order.slice(start,start+5)
	if _links.has(processing) and processing not in shown:
		shown[0 if processing<_current else -1] = processing
	var result := {}
	for link in shown: result[link] = _links[link]
	return result

func _show_links(processing: int) -> void:
	UI.empty(_tabs)
	_tabs.show()
	for link in window(processing):
		var source: Dictionary = _links[link]
		var label := ("×" if source.void else "✓" if source.done else "")+str(link)
		var focus := processing if _links.has(processing) else _current
		var button := UI.button(_tabs,"Link"+str(link),label,_inspect.bind(link),link==focus,42)
		if source.void:
			var tint := preload("chain_tile.gd").tone(source.void)
			button.add_theme_color_override("font_color",tint)
			button.get_theme_stylebox("normal").border_color = tint
		button.add_theme_font_size_override("font_size",15 if link>9 else 17)
		button.tooltip_text = source.card.name
		button.accessibility_name = _words["duel.cue.link"].format({"n":link})+"  "+button.tooltip_text
		UI.Style.fill(button)

func _inspect(link: int) -> void:
	if _links.has(link): inspect.emit(_links[link].card)

func set_paused(paused: bool) -> void:
	_pause.icon = Play if paused else Pause
	_pause.text = _words["duel.cue.resume" if paused else "duel.cue.pause"]
	UI.dress(_pause,paused)
	_bar.add_theme_stylebox_override("fill",UI.Style.panel(UI.GOLD if paused else UI.LIGHT,2))

func sample(value: float) -> void:
	_bar.value = value
