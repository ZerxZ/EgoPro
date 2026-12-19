extends RefCounted

static func run(test: Node) -> void:
	var page: Control = test.app.current
	var speech := page.find_child("Speech",true,false) as Label
	if not speech or speech.text.is_empty() or "[" in speech.text:
		test._fail("expected the first visible part of the greeting")
		return
	if page.find_child("History",true,false):
		test._fail("the first sentence must not expose future lines")
		return
	var stage = page.find_child("Stage", true, false)
	if not stage or not stage._background or (not stage._actor and not stage.has_node("Actor")):
		test._fail("the introduction needs both its scene and speaker artwork")
		return
	var initial := speech.text
	await test._press("Advance")
	if not test.get_tree().root.get_meta("reduce_motion", false) and stage.offset.y <= 0.0:
		test._fail("the confirmation should start the speaker gesture")
		return
	if test.app.current != page or speech.text == initial or not speech.text.begins_with(initial):
		test._fail("inline confirmation must append text on the same page")
		return
	await test._press("Advance")
	if test.app.current == page:
		test._fail("the next confirmation must advance the story")
		return
	var second := test.app.current.find_child("Speech",true,false) as Label
	if not second or "[" in second.text:
		test._fail("the timer must never be shown as text")
		return
	var current: Control = test.app.current
	var pair = current.find_child("Stage", true, false)
	if pair._cast.members.size() != 2 or pair._cast.members.shiori.x > 0.01 or pair._cast.members.hayate.x < 0.99:
		test._fail("expected the guest at left and the first speaker at right")
		return
	var listener: Dictionary = pair._cast.members.hayate
	if listener.expression != "confident" or not listener.texture.resource_path.ends_with("/confident.webp"):
		test._fail("expected the listener's complete confident portrait")
		return
	await test.capture_frame("03-pair")
	await test._press("Menu")
	await test._press("History")
	var history := current.find_child("HistoryLines",true,false)
	if not history or history.get_child_count() != 1 or second.is_visible_in_tree():
		test._fail("history must cover playback and show only completed lines")
		return
	if not history.get_child(0).find_children("*","Label",true,false).back().text.begins_with(initial):
		test._fail("expected the first greeting in history")
		return
	var paused := second.text
	await test.get_tree().create_timer(0.4).timeout
	if second.text != paused or test.app.current != current:
		test._fail("opening history advanced the scene")
		return
	await test._press("CloseHistory")
	if not second.is_visible_in_tree() or not current.find_child("Menu",true,false).has_focus():
		test._fail("closing history must restore the same line and focus")
		return
	await test.get_tree().create_timer(0.55).timeout
	if not pair._camera.is_equal_approx(Vector2(0.0, 1.12)):
		test._fail("the camera must finish on the guest after closing history")
		return
	if pair._cast.members.hayate.expression != "normal" or pair._cast.members.hayate.x < 0.99:
		test._fail("the listener must change expression without moving")
		return
	await test.capture_frame("03-focus")
	await test._press("AutoPlay")
	var toggle := current.find_child("AutoPlay",true,false) as Button
	if not toggle or not toggle.button_pressed:
		test._fail("expected automatic reading to turn on")
		return
	await test._press("AutoPlay")
	await test._press("Menu")
	await test._press("Back")
	await test._press("Continue")
	await test._press("Menu")
	await test._press("SkipRead")
	if not test.app.current.find_child("History",true,false) or test.app.current.find_child("SkipRead",true,false):
		test._fail("read skip must stop on the first unread sentence")
		return
	await test._press("Menu")
	await test._press("History")
	await test._press("Rewind0")
	var replay := test.app.current.find_child("Speech",true,false) as Label
	if not replay or replay.text != initial or test.app.current.find_child("History",true,false):
		test._fail("rewind must restart the chosen line at its first beat")
		return
	if (test.app.current.find_child("AutoPlay",true,false) as Button).button_pressed:
		test._fail("rewind must disable automatic reading")
		return
	await test._press("Menu")
	await test._press("SkipRead")
	if not test.app.current.find_child("History",true,false) or test.app.current.find_child("SkipRead",true,false):
		test._fail("rewind lost the previous read boundary")
		return
	await test.get_tree().create_timer(0.7).timeout
	await test._press("Advance")
	var next_stage = test.app.current.find_child("Stage", true, false)
	if not next_stage or next_stage._transition != "wipe_left":
		test._fail("reading the letter should wipe to the shop")
		return
	await test.capture_frame("03-wipe")
	await test.get_tree().create_timer(0.7).timeout
	if next_stage._previous or not next_stage._background.resource_path.ends_with("/card_shop.png"):
		test._fail("the shop must replace the harbor when the wipe ends")
		return
	await test.capture_frame("03-letter")
	var stage_error := _check_stage(test)
	if not stage_error.is_empty():
		test._fail(stage_error)
		return
	var resume_error := _check_resume(test)
	if not resume_error.is_empty():
		test._fail(resume_error)
		return
	var error := _check_steps(test)
	if not error.is_empty():
		test._fail(error)

static func _check_stage(test: Node) -> String:
	var layer := preload("res://features/story/dialogue/stage.gd").new()
	test.add_child(layer)
	layer.setup({})
	var root := test.get_tree().root
	var reduced: bool = root.get_meta("reduce_motion", false)
	root.set_meta("reduce_motion", false)
	layer.present([{"camera":{"anchor":"left","zoom":1.3,"seconds":2.0}}])
	layer.present([])
	var committed := layer._camera.is_equal_approx(Vector2(0.0, 1.3))
	var blended := _check_appearance(layer)
	var size := Vector2(640, 480)
	var wipe := preload("res://features/story/dialogue/stage_backdrop.gd")
	var left := wipe.reveal(size, "wipe_left", 0.25)
	var right := wipe.reveal(size, "wipe_right", 0.25)
	var clipped := left == Rect2(480, 0, 160, 480) and right == Rect2(0, 0, 160, 480)
	root.set_meta("reduce_motion", true)
	layer.present([{"camera":{"anchor":"center","zoom":1.0,"seconds":2.0},
		"cast":[],"motion":"shake","seconds":0.5}])
	var restored := layer._camera == Vector2(0.5, 1.0) and layer.offset.is_zero_approx()
	var hidden := layer._cast.explicit and layer._cast.members.is_empty()
	root.set_meta("reduce_motion", reduced)
	layer.free()
	if not blended or not clipped: return "portrait blend or background crop is incorrect"
	return "" if committed and restored and hidden else "interrupt, reduced motion or hide all lost the target composition"

static func _check_appearance(layer: Control) -> bool:
	# 两张现有纹理用于验证混合进度，角色和外观的资源归属由内容测试覆盖。
	var actor := {"id":"test", "position":"right", "seconds":0.0, "blend":0.0,
		"appearance":"default", "expression":"normal", "illustration":true,
		"texture":"res://generated/starcity/art/scenes/hayate.png"}
	layer._cast.arrange([actor])
	actor.texture = "res://generated/starcity/art/scenes/shiori.png"
	actor.appearance = "coat"
	actor.blend = 0.4
	layer._cast.arrange([actor])
	layer._cast.advance(0.2)
	var state: Dictionary = layer._cast.members.test
	if not state.previous or not is_equal_approx(state.mix, 0.5): return false
	layer._cast.advance(INF)
	return state.previous == null and state.appearance == "coat" and state.texture.resource_path == actor.texture

static func _check_resume(test: Node) -> String:
	var playback := preload("res://features/story/dialogue/playback.gd").new()
	var body := Label.new()
	var button := Button.new()
	test.add_child(playback)
	playback.add_child(body)
	playback.add_child(button)
	var events: Array = []
	playback.voice_changed.connect(func(path: String) -> void: events.append(path))
	playback.directions_started.connect(func(group: Array) -> void: events.append(group))
	playback.beat_started.connect(func(index: int) -> void: events.append(index))
	var beats := [{"text":"a","clear":false},{"text":"b","clear":true},
		{"text":"c","clear":false,"voice":"skip"},{"text":"d","clear":false,"voice":"next"}]
	playback.start(body,button,beats,1.0,"next",0.0,false,2,true)
	if body.text != "bc" or not events.is_empty(): return "resume replayed an effect or ignored clear"
	button.pressed.emit()
	var ok := body.text == "bcd" and events == [3,"next",[]]
	playback.free()
	return "" if ok else "resume failed to continue on the following beat"

static func _check_steps(test: Node) -> String:
	# 同帧注入时间步长，确认、定时和自动继续不依赖机器帧率。
	var playback := preload("res://features/story/dialogue/playback.gd").new()
	var body := Label.new()
	var button := Button.new()
	test.add_child(playback)
	playback.add_child(body)
	playback.add_child(button)
	var sent: Array[bool] = []
	playback.finished.connect(func() -> void: sent.append(true))
	playback.start(body,button,[
		{"text":"a","clear":false,"delay":0.5},
		{"text":"b","clear":false},
		{"text":"c","clear":true,"delay":0.0}
	],1.0,"next")
	button.pressed.emit()
	body.hide()
	playback._process(1.0)
	if body.text != "a": return "history must pause timed waits"
	body.show()
	playback._process(0.25)
	if body.text != "a": return "timed wait ended early"
	playback._process(0.25)
	playback._process(2.0)
	if body.text != "ab" or not sent.is_empty(): return "explicit confirmation was skipped"
	button.pressed.emit()
	if body.text != "c": return "clear did not replace the previous fragment"
	playback._process(1.0)
	button.pressed.emit()
	playback._process(1.0)
	playback.free()
	if sent.size() != 1: return "automatic continuation must fire exactly once"
	return _check_auto(test)

static func _check_auto(test: Node) -> String:
	var playback := preload("res://features/story/dialogue/playback.gd").new()
	var body := Label.new()
	var button := Button.new()
	test.add_child(playback)
	playback.add_child(body)
	playback.add_child(button)
	var sent: Array[bool] = []
	playback.finished.connect(func() -> void: sent.append(true))
	playback.start(body,button,[{"text":"a","clear":false},{"text":"b","clear":false}],1.0,"next",1.0,true)
	playback._process(2.0)
	if body.text != "a": return "auto must respect explicit pauses"
	button.pressed.emit()
	body.hide()
	playback._process(2.0)
	body.show()
	playback.set_automatic(false)
	playback._process(2.0)
	if not sent.is_empty(): return "history and turning auto off must stop the timer"
	playback.set_automatic(true)
	playback._process(0.9)
	if not sent.is_empty(): return "auto ended early"
	playback._process(0.2)
	playback.free()
	return "" if sent.size() == 1 else "expected one timed advance"
