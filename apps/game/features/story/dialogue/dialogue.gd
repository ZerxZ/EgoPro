extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")
const Actions := preload("reading_actions.gd")
const ReadingBar := preload("reading_bar.gd")
const Playback := preload("playback.gd")
const SandboxMenu := preload("res://generated/egogui/sandbox_menu.gd")

var _card: ReadingBar
var _body: Label
var _history: PanelContainer
var _menu := preload("reading_menu.gd").new()
var _signing := false
var _return_prompt: SandboxMenu
var _playback: Playback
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
		portrait.texture = load(model.portrait)
		portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		portrait.mouse_filter = MOUSE_FILTER_IGNORE
		_stage.add_child(portrait)
		if model.has("previous_portrait"):
			_stage.blend_portrait(portrait,model.previous_portrait)
	var key := "dialogue.advance"
	var final: bool = model.index+1 == model.count
	if final:
		if model.has("end_key"): key = model.end_key
		elif model.scene == "intro": key = "dialogue.choice"
		else: key = "dialogue.city"
	# 纯叙事的末句和前句一样点读。签约、选择与实际交易仍须明确按键。
	var confirm := final and (not str(model.activity).is_empty() or key in ["home.sign","dialogue.choice"])
	var caption: String = words[key] if confirm else words["dialogue.advance"]
	if final and model.activity:
		caption = words["flat.share"] if model.get("gift",false) else model.activity
		if not model.get("gift",false) and model.change:
			caption += "   %+d DP" % model.change
	if final and model.has("until"): caption += "    →  " + model.until
	_card = ReadingBar.new()
	canvas.add_child(_card)
	var status: String = words["dialogue.resumed"] if model.resumed else ""
	if final and model.has("miss_partner"): status = words["invite.conflict"].format(model)
	if not model.saved: status = words["dialogue.unsaved"]
	_card.setup(model.speaker,caption,confirm,status,not model.saved or model.has("miss_partner"))
	var at_risk := final and model.has("miss_family")
	if at_risk:
		var warning := Skylight.label(words["link.activity_warning"].format(model.miss_family),25,Palette.gold())
		warning.name = "FamilyConflict"
		warning.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_card.add_postscript(warning)
	_body = _card.body
	var playback := Playback.new()
	add_child(playback)
	_setup_tools(model,playback,final)
	playback.voice_changed.connect(_play_voice)
	playback.directions_started.connect(_stage.present)
	playback.beat_started.connect(func(index: int) -> void:
		intent.emit("dialogue_beat", {"index": str(index)})
	)
	playback.finished.connect(func() -> void:
		intent.emit("advance_auto" if playback.automatic else "advance",{})
	)
	playback.start(_body,_card.advance,model.beats,model.speed,words["dialogue.advance"] if confirm else "",
		0.0 if final else model.get("auto_seconds",0.0),model.auto_play and not final,model.get("beat",0),model.resumed)
	var focus := _card.alternative.get_node("Back") as Button if at_risk else _card.advance
	focus.grab_focus.call_deferred()
	adapt()

func _setup_tools(model: Dictionary, playback: Playback, final: bool) -> void:
	_signing = model.get("end_key","") == "home.sign"
	_playback = playback
	canvas.add_child(_menu)
	_menu.setup(words,final,model.auto_play)
	_menu.automatic.connect(playback.set_automatic)
	_menu.opened.connect(_suspend)
	_menu.chosen.connect(func(verb: String) -> void:
		if verb == "history": _open_history(model.history)
		elif verb == "return_main": _ask_return()
		else: intent.emit(verb,{})
	)
	if not model.history.is_empty():
		_menu.option("History",words["dialogue.history"],Actions.Book,"history")
	if not final:
		if model.can_skip_read:
			_menu.option("SkipRead",words["dialogue.skip_read"],Actions.Fast,"skip_read")
		if model.activity.is_empty():
			_menu.option("Skip",words["dialogue.skip"],Actions.Skip,"skip")
			if model.get("public_outing",false): _menu.note(words["dialogue.listen_note"])
	# 同一去向只给一个入口。涉及收支的末句始终明示撤回。
	if model.activity:
		if final: Actions.decorate(action(_card.alternative,"Back","dialogue.cancel","back"),Actions.Back)
		else: _menu.option("Back",words["dialogue.cancel"],Actions.Back,"back")
	elif _signing:
		_menu.option("ReturnMain",words["city.return"],Actions.Back,"return_main")
	elif model.scene == "intro":
		_menu.option("Back",words["dialogue.registration"],Actions.Back,"back")

func _suspend(open: bool) -> void:
	_playback.suspended = open
	_card.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if open else Control.FOCUS_BEHAVIOR_INHERITED
	_stage.suspend(open)
	if _voice: _voice.stream_paused = open

func _ask_return() -> void:
	_suspend(true)
	_return_prompt = SandboxMenu.new()
	canvas.add_child(_return_prompt)
	_return_prompt.dismissed.connect(func():
		_return_prompt = null
		_suspend(false)
		_menu.restore_focus())
	_return_prompt.confirmed.connect(func(): intent.emit("back",{}))
	_return_prompt.setup({"text":words},true)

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
	_menu.hide()
	var panel := preload("res://features/story/dialogue/history.gd").new()
	_history = panel
	canvas.add_child(panel)
	panel.closed.connect(close_modal)
	panel.rewind_requested.connect(func(index: int) -> void:
		intent.emit("rewind",{"index":str(index)})
	)
	panel.setup(entries,words)

func close_modal() -> bool:
	if _return_prompt:
		_return_prompt.dismiss()
		return true
	if _menu.close(): return true
	if not _history and _signing:
		_ask_return()
		return true
	if not _history: return false
	if _voice: _voice.stream_paused = false
	_stage.suspend(false)
	_history.hide()
	_history.queue_free()
	_history = null
	_card.show()
	_menu.show()
	_menu.restore_focus()
	return true

func adapt() -> void:
	if not _body: return
	_card.arrange()
	var actor := _stage.get_node_or_null("Actor") as TextureRect
	if actor: _stage.place_portrait(actor)
	var group := canvas.get_node_or_null("Group") as TextureRect
	if group:
		group.visible = tall
		canvas.get_node("Shade").visible = tall
		if tall:
			group.size = Vector2(canvas.size.x,canvas.size.y-472)
			group.position = Vector2(0,96)
