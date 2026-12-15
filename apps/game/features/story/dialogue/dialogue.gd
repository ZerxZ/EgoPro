extends "res://generated/egogui/page.gd"

var _card: PanelContainer
var _header: HBoxContainer
var _body: Label
var _history: PanelContainer
var _history_button: Button

func setup(model: Dictionary) -> void:
	mount(model)
	if model.has("group_art"):
		var shade := ColorRect.new()
		shade.name = "Shade"
		shade.color = Color("0d2b48d9")
		shade.mouse_filter = MOUSE_FILTER_IGNORE
		canvas.add_child(shade)
		shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		var image := TextureRect.new()
		image.name = "Group"
		image.texture = load(model.group_art)
		image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		image.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		image.mouse_filter = MOUSE_FILTER_IGNORE
		canvas.add_child(image)
	if model.has("portrait"):
		var portrait := TextureRect.new()
		portrait.name = "Actor"
		portrait.texture = load(model.portrait)
		portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		portrait.mouse_filter = MOUSE_FILTER_IGNORE
		canvas.add_child(portrait)
	_header = Skylight.row(canvas,14)
	action(_header,"Back","common.back","back")
	if model.activity.is_empty():
		action(_header,"Skip","dialogue.skip","skip")
	if not model.history.is_empty():
		_history_button = Skylight.button(words["dialogue.history"])
		_history_button.name = "History"
		_header.add_child(_history_button)
		_history_button.pressed.connect(_open_history.bind(model.history))
	_card = plate(Color("0b2643f3"))
	var style := _card.get_theme_stylebox("panel") as StyleBoxFlat
	style.border_width_top = 4
	style.border_color = Color("80ddff")
	var box := Skylight.column(Skylight.pad(_card,46,26),12)
	var info := Skylight.row(box,20)
	var speaker := Skylight.label(model.speaker,32,Color("89e9ff"))
	Skylight.fill(speaker)
	info.add_child(speaker)
	var location: String = model.activity if model.activity else model.get("location", words["title.issue"])
	info.add_child(Skylight.label(location,20,Skylight.SUN))
	_body = line("",31,Color.WHITE)
	_body.name = "Speech"
	_body.custom_minimum_size.y = 98
	box.add_child(_body)
	var controls := Skylight.row(box,16)
	var marker := Skylight.label("%02d    /    %02d" % [model.index+1,model.count],20,Color("93b3cc"))
	controls.add_child(marker)
	Skylight.fill(marker)
	var key := "dialogue.advance"
	var final: bool = model.index+1 == model.count
	if final:
		if model.has("end_key"): key = model.end_key
		elif model.activity: key = "dialogue.confirm"
		elif model.scene == "intro": key = "dialogue.choice"
		else: key = "dialogue.city"
	var advance := Skylight.button(words[key],true)
	advance.name = "Advance"
	controls.add_child(advance)
	advance.custom_minimum_size.x = 195
	if final and model.activity:
		advance.text += "    %+d DP" % model.change
	var playback := preload("res://features/story/dialogue/playback.gd").new()
	add_child(playback)
	playback.finished.connect(func() -> void: intent.emit("advance",{}))
	playback.start(_body,advance,model.beats,model.speed,words["dialogue.advance"])
	advance.grab_focus.call_deferred()
	_card.minimum_size_changed.connect(adapt)
	adapt()

func _open_history(entries: Array) -> void:
	if _history: return
	_card.hide()
	_header.hide()
	var panel := preload("res://features/story/dialogue/history.gd").new()
	_history = panel
	canvas.add_child(panel)
	panel.closed.connect(close_modal)
	panel.setup(entries,words)

func close_modal() -> bool:
	if not _history: return false
	_history.hide()
	_history.queue_free()
	_history = null
	_header.show()
	_card.show()
	_history_button.grab_focus()
	return true

func adapt() -> void:
	if not _body: return
	var w := minf(1320,canvas.size.x-90)
	_body.custom_minimum_size.y = 188 if tall else 98
	var actor := canvas.get_node_or_null("Actor") as TextureRect
	if actor:
		var height := minf(canvas.size.y*1.14,canvas.size.x*1.34)
		actor.size = Vector2(canvas.size.x,height)
		actor.position = Vector2(0,canvas.size.y*0.06)
	_header.position = Vector2(46,36)
	_card.size = Vector2(w,_card.get_combined_minimum_size().y)
	_card.position = Vector2((canvas.size.x-w)/2,canvas.size.y-_card.size.y-42)
	var group := canvas.get_node_or_null("Group") as TextureRect
	if group:
		group.visible = tall
		canvas.get_node("Shade").visible = tall
		if tall:
			group.size = Vector2(canvas.size.x,_card.position.y-130)
			group.position = Vector2(0,118)
