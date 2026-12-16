extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")
const Actions := preload("reading_actions.gd")
const ReadingBar := preload("reading_bar.gd")
const Playback := preload("playback.gd")
const PortraitLayer := preload("res://generated/egogui/portrait_layer.gd")

var _card: ReadingBar
var _header: HBoxContainer
var _body: Label
var _history: PanelContainer
var _history_button: Button
var _voice: AudioStreamPlayer
var _stage := preload("res://features/story/dialogue/stage.gd").new()
var _portrait_scene := ""
var _portrait_id := ""
var _portrait_index := -1

# 只交接画面上真实可见的上一句。跳读、续读和回看的起点直接显示目标表情。
func carry_portrait(next: Dictionary) -> void:
	if not next.has("portrait") or next.resumed or next.scene != _portrait_scene: return
	if next.index != _portrait_index + 1 or next.portrait_id != _portrait_id: return
	var actor := _stage.get_node_or_null("Actor") as TextureRect
	if actor and actor.is_visible_in_tree() and actor.texture and actor.texture.resource_path != next.portrait:
		next["previous_portrait"] = actor.texture
		next["previous_material"] = actor.material

func setup(model: Dictionary) -> void:
	mount(model)
	_stage.name = "Stage"
	canvas.add_child(_stage)
	_stage.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_stage.setup(model)
	if model.has("voice") and not model.resumed:
		_play_voice(model.voice)
	if model.has("group_art"):
		var shade := ColorRect.new()
		shade.name = "Shade"
		shade.color = Color(Palette.night(),0.85)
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
	if model.has("portrait") and not model.has("stage_cast"):
		_portrait_scene = model.scene
		_portrait_index = model.index
		_portrait_id = model.portrait_id
		var portrait := TextureRect.new()
		portrait.name = "Actor"
		var body := load(model.portrait_base) as Texture2D if model.has("portrait_base") else null
		PortraitLayer.show_on(portrait,load(model.portrait),body)
		portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		portrait.mouse_filter = MOUSE_FILTER_IGNORE
		_stage.add_child(portrait)
		if model.has("previous_portrait"):
			_stage.blend_portrait(portrait,model.previous_portrait,model.previous_material)
	var key := "dialogue.advance"
	var final: bool = model.index+1 == model.count
	if final:
		if model.has("end_key"): key = model.end_key
		elif model.activity: key = "dialogue.confirm"
		elif model.scene == "intro": key = "dialogue.choice"
		else: key = "dialogue.city"
	var caption: String = words[key]
	if final and model.activity: caption += "    %+d DP" % model.change
	_card = ReadingBar.new()
	canvas.add_child(_card)
	_card.setup(model,words,caption,final)
	_body = _card.body
	var playback := Playback.new()
	add_child(playback)
	_setup_header(model,playback,final)
	playback.voice_changed.connect(_play_voice)
	playback.directions_started.connect(_stage.present)
	playback.beat_started.connect(func(index: int) -> void:
		intent.emit("dialogue_beat", {"index": str(index)})
	)
	playback.finished.connect(func() -> void:
		intent.emit("advance_auto" if playback.automatic else "advance",{})
	)
	playback.start(_body,_card.advance,model.beats,model.speed,words["dialogue.advance"] if final else "",
		model.get("auto_seconds",0.0),model.auto_play,model.get("beat",0),model.resumed)
	_card.advance.grab_focus.call_deferred()
	adapt()

func _setup_header(model: Dictionary, playback: Playback, final: bool) -> void:
	_header = Skylight.row(canvas,12)
	_header.mouse_filter = MOUSE_FILTER_IGNORE
	Actions.decorate(action(_header,"Back","common.back","back"))
	var space := Control.new()
	space.mouse_filter = MOUSE_FILTER_IGNORE
	Skylight.fill(space)
	_header.add_child(space)
	if not final or not model.activity:
		var auto_button := Skylight.button(words["dialogue.auto"])
		auto_button.name = "AutoPlay"
		auto_button.toggle_mode = true
		auto_button.button_pressed = model.auto_play
		_header.add_child(auto_button)
		Actions.decorate(auto_button,Actions.Play,true)
		Actions.auto_state(auto_button,words,model.auto_play)
		auto_button.toggled.connect(func(enabled: bool) -> void:
			playback.set_automatic(enabled)
			Actions.auto_state(auto_button,words,enabled)
		)
	if not model.history.is_empty():
		_history_button = Skylight.button(words["dialogue.history"])
		_history_button.name = "History"
		_header.add_child(_history_button)
		Actions.decorate(_history_button,Actions.Book,false,true)
		_history_button.pressed.connect(_open_history.bind(model.history))
	if model.can_skip_read:
		var read := action(_header,"SkipRead","dialogue.skip_read","skip_read")
		Actions.decorate(read,Actions.Fast)
	if model.activity.is_empty():
		var skip := action(_header,"Skip","dialogue.skip","skip")
		Actions.decorate(skip,Actions.Skip,false,true)

func _play_voice(path: String) -> void:
	if _voice: _voice.stop()
	if path.is_empty(): return
	var stream := load(path) as AudioStream
	if not stream: return
	if not _voice:
		_voice = AudioStreamPlayer.new()
		_voice.name = "Voice"
		add_child(_voice)
	_voice.stream = stream
	_voice.play()

func _open_history(entries: Array) -> void:
	if _history: return
	if _voice: _voice.stream_paused = true
	_stage.suspend(true)
	_card.hide()
	_header.hide()
	var panel := preload("res://features/story/dialogue/history.gd").new()
	_history = panel
	canvas.add_child(panel)
	panel.closed.connect(close_modal)
	panel.rewind_requested.connect(func(index: int) -> void:
		intent.emit("rewind",{"index":str(index)})
	)
	panel.setup(entries,words)

func close_modal() -> bool:
	if not _history: return false
	if _voice: _voice.stream_paused = false
	_stage.suspend(false)
	_history.hide()
	_history.queue_free()
	_history = null
	_header.show()
	_card.show()
	_history_button.grab_focus()
	return true

func adapt() -> void:
	if not _body: return
	_card.arrange()
	var actor := _stage.get_node_or_null("Actor") as TextureRect
	if actor:
		var height := minf(canvas.size.y*1.14,canvas.size.x*1.34)
		actor.size = Vector2(canvas.size.x,height)
		actor.position = Vector2(0,canvas.size.y*0.06) + _stage.offset
	_header.position = Vector2(36,24)
	_header.size = Vector2(canvas.size.x-72,52)
	var group := canvas.get_node_or_null("Group") as TextureRect
	if group:
		group.visible = tall
		canvas.get_node("Shade").visible = tall
		if tall:
			group.size = Vector2(canvas.size.x,canvas.size.y-472)
			group.position = Vector2(0,96)
