extends Node

var app: Node
var snapshots := OS.get_environment("EGOPRO_GAME_SHOTS")
var shot_names := OS.get_environment("EGOPRO_SHOT_NAMES").split(",", false)
var failed := false

func _ready() -> void:
	if OS.get_environment("EGOPRO_GAME_SLOTS").is_empty():
		push_error("A disposable EGOPRO_GAME_SLOTS is required")
		get_tree().quit(2)
		return
	call_deferred("_exercise")

func _exercise() -> void:
	await get_tree().process_frame
	app = get_tree().current_scene
	if app == self:
		app = load("res://bootstrap/entry.tscn").instantiate()
		add_child(app)
	await _page("title","01-title")
	await _press("Enter")
	await _page("home","01a-home")
	if get_tree().root.get_meta("card_frame") != "full":
		_fail("fresh profile should use full art")
		return
	await _press("Settings")
	for expected in ["full_rules","framed","full"]:
		await _press("ChangeFrame")
		if get_tree().root.get_meta("card_frame") != expected:
			_fail("cannot switch print style to " + expected)
			return
	var sleeve: String = get_tree().root.get_meta("sleeve_id")
	await _press("ChangeSleeve")
	if get_tree().root.get_meta("sleeve_id") == sleeve:
		_fail("sleeve did not change")
		return
	await _press("ChangeSleeve")
	await _press("Dismiss")
	await _press("Reload")
	await _page("home")
	if get_tree().root.get_meta("sleeve_id") != sleeve or get_tree().root.get_meta("card_frame") != "full":
		_fail("sleeve or print selection lost")
		return
	if OS.get_environment("EGOPRO_TEST_ARENA") == "1":
		await preload("res://checks/arena_check.gd").new(self).run()
		return
	if OS.get_environment("EGOPRO_TEST_ARENA") == "player":
		await preload("res://checks/player_check.gd").run(self)
		return
	await _press("Chapter")
	await _page("home","01a-intro")
	await _press("CloseJournal")
	await _press("Swap")
	await _page("home","01b-picker")
	if app.current.find_child("OpenAlbum",true,false):
		await _press("OpenAlbum")
		await _page("home","01b-keepsakes")
		if app.current.find_child("SwitchPrints",true,false):
			await _press("SwitchPrints")
			if app.current.find_child("ChangePrintStyle",true,false):
				await _page("home","01b-full")
				await _press("ChangePrintStyle")
				await _page("home","01b-full-rules")
				await _press("ChangePrintStyle")
			await _page("home","01b-monsters")
		var next := app.current.find_child("NextPrints",true,false) as Button
		if next and next.is_visible_in_tree():
			await _press("NextPrints")
			await _press("PreviousPrints")
		await _press("LeaveAlbum")
		if failed: return
		if get_tree().root.gui_get_focus_owner() != app.current.find_child("OpenAlbum",true,false):
			_fail("album lost the picker focus")
			return
	if app.current.find_child("Family_1",true,false):
		await _press("Family_1")
		await _press("ConfirmCast")
		await _page("home","01c-ryugu")
		await _press("Greet")
		await _page("dialogue","01d-ryugu")
		await _press("Skip")
		await _press("Swap")
		await _press("ClearCast")
		await _press("Resident_3")
		await _press("ConfirmCast")
		await _press("Greet")
		await _page("dialogue","01d-single")
		await _press("Back")
		await _press("Swap")
		await _press("ClearCast")
		await _press("Resident_0")
		await _press("Resident_3")
		await _press("ConfirmCast")
		await _page("home","01d-mixed")
		await _check_swipe()
		if failed: return
		await _press("Swap")
		await _press("Family_0")
		await _press("ConfirmCast")
	else:
		await _press("CancelCast")
	await _press("Loadout")
	await _page("draft","01e-loadout")
	await _press("Choice_5")
	await preload("res://checks/workshop_check.gd").run(self)
	if failed: return
	await _press("ConfirmDeck")
	await _press("Draw")
	await _page("practice")
	await _press("CardFrame")
	if get_tree().root.get_meta("card_frame") != "full":
		_fail("workshop style did not carry over to practice")
		return
	await _press("Back")
	await _press("New")
	await _page("dialogue","01f-tushan")
	await _press("Skip")
	await _page("registration","02-registration")
	if failed: return
	var editor := app.current.find_child("NameField",true,false) as LineEdit
	editor.grab_focus()
	editor.edit()
	editor.select_all()
	for character in "千帆":
		var stroke := InputEventKey.new()
		stroke.pressed = true
		stroke.unicode = character.unicode_at(0)
		get_tree().root.push_input(stroke, true)
		await get_tree().process_frame
	if editor.text != "千帆":
		_fail("unexpected name " + editor.text)
		return
	await _press("Gender_female")
	await _press("Continue")
	await _page("dialogue","03-intro")
	await _press("Advance")
	await _press("Skip")
	await _page("draft","04-draft")
	await _press("Choice_1")
	await _press("ConfirmDeck")
	for i in 3:
		await _page("dialogue","05-letters" if i==1 else "")
		await _press("Advance")
	await _page("city","06-city")
	await _press("Practice")
	await _page("practice","07-hand")
	await _press("Redraw")
	await _press("MainTab")
	await _press("Card_2")
	await _page("practice","08-cards")
	await _press("ExtraTab")
	await _press("Card_1")
	await _page("practice","09-extra")
	await _press("Back")
	await _page("city")
	await _press("Visit_hayate")
	await _press("Back")
	await _press("Visit_hayate")
	for i in 3:
		await _page("dialogue")
		await _press("Advance")
	await _page("city","10-visit")
	if not failed and not app.current.find_child("Visit_hayate",true,false).disabled:
		_fail("missing activity receipt")
	await _press("Rest")
	await _page("rest","11-rest")
	await _press("Back")
	await _press("Rest")
	await _press("Confirm")
	await _press("Back")
	await _page("home","12-resume")
	await _press("Chapter")
	await _page("home","12a-journal")
	await _press("CloseJournal")
	await _press("Profiles")
	await _page("profiles","13-files")
	await _press("Slot_0")
	await _page("city","14-next")
	if failed: return
	if app.current.find_child("Visit_hayate",true,false).disabled: _fail("new day")
	for visit in ["Visit_shiori","Visit_shop"]:
		await _press(visit)
		for index in 3: await _press("Advance")
	await _page("city","15-clues")
	await _press("Letter")
	await _page("letter")
	await _press("Reply_sail")
	await _page("letter","16-decision")
	await _press("Send")
	await _page("dialogue","17-ending")
	await _press("Skip")
	await _press("Back")
	await _press("Chapter")
	await _page("home","17a-journal")
	await _press("OpenStory")
	await _page("city","18-complete")
	await _press("Back")
	await _press("Resume")
	await _page("city")
	await _press("Letter")
	await _page("dialogue")
	await _press("Skip")
	await _page("city")
	if not failed:
		print("GAME FLOW OK / ", get_tree().root.size, " / revision ", app.revision)
		get_tree().quit(0)

func _check_swipe() -> void:
	var stage := app.current.find_child("CastStage",true,false) as Control
	var selected: Array = app.current._model.cast.duplicate()
	var start: int = app.revision
	for side in [-1,1]:
		var origin := stage.size * Vector2(0.5-side*0.18,0.38)
		var distance := Vector2(stage.size.x*side*0.36,0)
		var transform := stage.get_global_transform_with_canvas()
		var touch := InputEventScreenTouch.new()
		touch.pressed = true
		touch.position = transform * origin
		get_tree().root.push_input(touch,true)
		await get_tree().process_frame
		var drag := InputEventScreenDrag.new()
		drag.position = transform * (origin + distance)
		drag.relative = transform.basis_xform(distance)
		get_tree().root.push_input(drag,true)
		await get_tree().process_frame
		touch = InputEventScreenTouch.new()
		touch.position = drag.position
		get_tree().root.push_input(touch,true)
		await _settle()
		if not is_instance_valid(stage) or app.screen != "home":
			_fail("swipe replaced the stage")
			return
		if side == -1 and (app.revision != start + 1 or app.current._model.cast == selected):
			_fail("swipe did not advance cast")
			return
	if app.revision != start + 2 or app.current._model.cast != selected:
		_fail("reverse swipe lost the mixed cast")

func _page(expected: String, image := "") -> void:
	if failed: return
	await _settle()
	if not is_instance_valid(app.current) or app.screen != expected or app.get_node("Notice").visible:
		_fail("expected " + expected + ", got " + str(app.screen) + " " + app.get_node("Notice").text)
		return
	if not get_tree().root.gui_get_focus_owner():
		_fail("missing focus: " + expected)
		return
	if image and snapshots and ("*" in shot_names or image in shot_names):
		DirAccess.make_dir_recursive_absolute(snapshots)
		await RenderingServer.frame_post_draw
		var err := get_tree().root.get_texture().get_image().save_png(snapshots.path_join(image + ".png"))
		if err != OK: _fail("capture")

func _press(id: String) -> void:
	if failed: return
	var target := app.current.find_child(id,true,false) as BaseButton
	if not target or target.disabled or not target.is_visible_in_tree():
		_fail("cannot press " + id + " on " + str(app.screen))
		return
	var point := target.get_global_transform_with_canvas() * (target.size * 0.5)
	if not Rect2(Vector2.ZERO,app.size).has_point(point):
		_fail("outside viewport: " + id + " " + str(point))
		return
	var moved := InputEventMouseMotion.new()
	moved.position = point
	get_tree().root.push_input(moved,true)
	for pressed in [true,false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = point
		click.pressed = pressed
		get_tree().root.push_input(click,true)
		await get_tree().process_frame
	await _settle()

func _settle() -> void:
	for frame in 7: await get_tree().process_frame

func _fail(reason: String) -> void:
	failed = true
	push_error(reason)
	get_tree().quit(1)
