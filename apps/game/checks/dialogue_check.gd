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
	var initial := speech.text
	await test._press("Advance")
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
	await test._press("History")
	var history := current.find_child("HistoryLines",true,false)
	if not history or history.get_child_count() != 1 or second.is_visible_in_tree():
		test._fail("history must cover playback and show only completed lines")
		return
	if not history.get_child(0).get_child(1).text.begins_with(initial):
		test._fail("expected the first greeting in history")
		return
	var paused := second.text
	await test.get_tree().create_timer(0.4).timeout
	if second.text != paused or test.app.current != current:
		test._fail("opening history advanced the scene")
		return
	await test._press("CloseHistory")
	if not second.is_visible_in_tree() or not current.find_child("History",true,false).has_focus():
		test._fail("closing history must restore the same line and focus")
		return
	var error := _check_steps(test)
	if not error.is_empty():
		test._fail(error)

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
	return "" if sent.size() == 1 else "automatic continuation must fire exactly once"
