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
	if OS.get_environment("EGOPRO_TEST_ARENA")=="player" and "26-finale" in shot_names:
		await preload("tag_check.gd").finale(self)
		return
	if "40-history" in shot_names:
		await preload("outing_check.gd").run(self)
		return
	if Array(shot_names).any(func(key): return key.left(3) in ["41-","42-","43-","44-"]):
		await preload("family_life_check.gd").run(self)
		return
	if Array(shot_names).any(func(key): return key.begins_with("40-")):
		await preload("family_check.gd").run(self)
		return
	if shot_names.size()==1 and "17-ending" in shot_names:
		await preload("district_check.gd").reach_mailbox(self)
		if not failed: await _check_letter()
		return
	if "30-staff" in shot_names:
		await preload("staff_check.gd").run(self)
		return
	if "30-unfunded" in shot_names:
		await preload("staff_check.gd").unfunded(self)
		return
	var estate_shots := ["30-sign","30-estate","30-basement","30-warehouse","30-direct","30-purchase"]
	if estate_shots.any(func(key): return key in shot_names):
		await preload("estate_check.gd").run(self)
		return
	if "30-arrival" in shot_names or "30-reserved" in shot_names or "30-counter" in shot_names:
		await preload("arrival_check.gd").run(self)
		return
	if "30-full-house" in shot_names:
		await preload("full_house_check.gd").run(self)
		return
	if "30-rent-desk" in shot_names or "30-rent-partial" in shot_names:
		await preload("building_check.gd").rent_desk(self)
		return
	if "30-expiry" in shot_names:
		await preload("building_check.gd").expiry(self)
		return
	if "30-neighbors" in shot_names or "30-neighbor-return" in shot_names:
		await preload("building_check.gd").neighbors(self)
		return
	if Array(shot_names).any(func(key): return key in ["30-buildings","30-venues","30-relocate","30-annex","30-venue-income"]):
		await preload("building_check.gd").run(self)
		return
	if "30-expansion" in shot_names:
		await preload("expansion_check.gd").run(self)
		return
	if "30-housing" in shot_names or "30-free-rent" in shot_names or "30-accounts" in shot_names:
		await preload("housing_check.gd").run(self)
		return
	if "30-auto" in shot_names:
		await preload("automation_check.gd").run(self)
		return
	if "30-goods" in shot_names:
		await preload("goods_check.gd").run(self)
		return
	if "30-business" in shot_names:
		await preload("shop_hours_check.gd").run(self)
		return
	if "30-district" in shot_names:
		await preload("district_check.gd").run(self)
		return
	if Array(shot_names).any(func(key): return key.begins_with("30-housemate")):
		await preload("housemate_check.gd").run(self)
		return
	if "30-outings" in shot_names:
		await preload("outing_check.gd").run(self)
		return
	if "30-friday" in shot_names:
		await preload("district_check.gd").friday(self)
		return
	if "30-friends" in shot_names:
		await preload("district_check.gd").friends(self)
		return
	if "30-makeup" in shot_names:
		await preload("district_check.gd").makeup(self)
		return
	var cast_check := preload("expression_check.gd").SHOTS.values().any(
		func(key): return key in shot_names and key not in ["03-expression","03-smile"]) or "03-pair" in shot_names
	if OS.get_environment("EGOPRO_TEST_ARENA").is_empty() and (cast_check or "03-expression" in shot_names or "03-smile" in shot_names):
		await preload("expression_check.gd").run(self,cast_check)
		return
	var shop_check := ["28-singles","28-display","28-buy","28-haggle","28-sale","28-thanks","28-rack","28-list","28-full"].any(func(key): return key in shot_names)
	if OS.get_environment("EGOPRO_TEST_ARENA").is_empty() and shop_check:
		await preload("singles_check.gd").run(self)
		return
	if OS.get_environment("EGOPRO_TEST_ARENA").is_empty() and "28-boxes" in shot_names:
		await preload("collection_check.gd").run(self)
		return
	if OS.get_environment("EGOPRO_TEST_ARENA").is_empty() and ("28-batch" in shot_names or "28-retail" in shot_names):
		await preload("retail_check.gd").run(self)
		return
	if "32-safe" in shot_names:
		# 20:9 横屏，模拟左侧挖孔占用 81 / 2000。只改变测试场景，不覆盖设备接口。
		var pages: Control = app.get_node("Pages")
		pages.position.x = app.size.x * 81.0 / 2000.0
		pages.size.x = app.size.x - pages.position.x
		await _settle()
	if OS.get_environment("EGOPRO_TEST_ARENA")=="player" and (
			"37-aim" in shot_names or "37-strike" in shot_names or "37-direct" in shot_names or
			"37-damage" in shot_names or "37-declare" in shot_names or "37-motion" in shot_names or
			"37-break" in shot_names or "37-charge" in shot_names or "37-alert" in shot_names or "37-finish" in shot_names):
		await preload("chain_check.gd").run(self,"battle")
		return
	if ("35-free" in shot_names and OS.get_environment("EGOPRO_TEST_ARENA")=="player") or (
			"36-mixed" in shot_names and OS.get_environment("EGOPRO_TEST_ARENA")=="1"):
		await preload("free_duel_check.gd").installed(self)
		return
	if "34-theme" in shot_names and OS.get_environment("EGOPRO_TEST_ARENA").is_empty():
		await preload("theme_check.gd").run(self)
		return
	if OS.get_environment("EGOPRO_TEST_ARENA")=="1" and ("32-watch" in shot_names or "32-safe" in shot_names):
		await preload("watch_cue_check.gd").run(self)
		return
	if OS.get_environment("EGOPRO_TEST_ARENA")=="1" and ("31-ygopro2" in shot_names or "31-ygopro2-tag" in shot_names or "31-ygopro2-pick" in shot_names):
		await preload("ygopro2_watch_check.gd").run(self)
		return
	if ("01e-library" in shot_names or "01e-library-live" in shot_names) and OS.get_environment("EGOPRO_TEST_ARENA").is_empty():
		await preload("deck_library_check.gd").run(self)
		return
	if get_tree().root.get_meta("card_frame") != "full":
		_fail("fresh profile should use full art")
		return
	await _press("Settings")
	var fast := "25-fast" in shot_names
	if fast:
		await _press("DuelSpeedSetting")
		await _press("ReduceMotion")
		if not app.current.find_child("DuelSpeedSetting",true,false).disabled:
			_fail("reduced motion should override the animation speed")
			return
		await _press("ReduceMotion")
		await _page("home","01-speed")
	for expected in ["full_rules","framed","full"]:
		await _press("ChangeFrame")
		if get_tree().root.get_meta("card_frame") != expected:
			_fail("cannot switch print style to " + expected)
			return
	await _press("CardSeries")
	await capture_frame("rd-settings")
	var sleeve: String = get_tree().root.get_meta("sleeve_id")
	await _press("ChangeSleeve")
	if get_tree().root.get_meta("sleeve_id") == sleeve:
		_fail("sleeve did not change")
		return
	await _press("ChangeSleeve")
	await _press("Dismiss")
	await _press("Reload")
	await _page("home")
	if get_tree().root.get_meta("fast_duel_motion",false)!=fast:
		_fail("duel speed preference lost on reload")
		return
	if get_tree().root.get_meta("sleeve_id") != sleeve or get_tree().root.get_meta("card_frame") != "rd_full":
		_fail("sleeve or print selection lost")
		return
	if OS.get_environment("EGOPRO_TEST_ARENA").is_empty() or "rd-duel" not in shot_names:
		await _press("Settings")
		await _press("CardSeries")
		await _press("Dismiss")
		if get_tree().root.get_meta("card_frame")!="full":
			_fail("series switch lost the full-art layout")
			return
	var match_type := OS.get_environment("EGOPRO_TEST_ARENA")
	if match_type=="player" and ("27-challenge" in shot_names or "29-personal" in shot_names or "30-local" in shot_names or "30-story" in shot_names):
		await preload("challenge_check.gd").new().run(self)
		return
	if (match_type=="1" and "21-interrupt" in shot_names) or (match_type=="player" and "26-interrupt" in shot_names):
		await preload("disconnect_check.gd").new().run(self,match_type=="1")
		return
	if match_type == "1":
		await preload("arena_check.gd").new(self).run()
		return
	if OS.get_environment("EGOPRO_TEST_ARENA") == "player":
		if "25-chain" in shot_names or "25-control" in shot_names or "26-cost" in shot_names:
			var mode := "guard" if "26-cost" in shot_names else "control" if "25-control" in shot_names else "chain"
			await preload("chain_check.gd").run(self,mode)
			return
		await preload("player_check.gd").run(self)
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
				await _press("CardSeries")
				for layout in ["framed","full","full_rules"]:
					await capture_frame("rd-album-"+layout)
					await _press("ChangePrintStyle")
				await _press("CardSeries")
				if get_tree().root.get_meta("card_frame")!="full":
					_fail("browsing album changed saved series")
					return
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
		await _press("Menu")
		await _press("Skip")
		await _press("Swap")
		await _press("ClearCast")
		await _press("Resident_3")
		await _press("ConfirmCast")
		await _press("Greet")
		await _page("dialogue","01d-single")
		await preload("district_check.gd")._read(self)
		await _page("home")
		if failed: return
		await _press("Swap")
		await _press("ClearCast")
		await _press("Resident_0")
		await _press("Resident_3")
		await _press("ConfirmCast")
		await _page("home","01d-mixed")
		if failed: return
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
	await preload("workshop_check.gd").run(self)
	if failed: return
	if not shot_names.is_empty() and Array(shot_names).all(func(key: String): return key.begins_with("01e-")):
		print("GAME FLOW OK / workshop / return to library")
		get_tree().quit(0)
		return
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
	await _press("Menu")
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
	await preload("dialogue_check.gd").run(self)
	if failed: return
	await _press("Menu")
	await _press("Skip")
	await _page("draft","04-draft")
	await _press("Choice_1")
	await _press("ConfirmDeck")
	await _page("dialogue")
	await _press("Advance")
	await _page("dialogue","05-letters")
	await preload("district_check.gd")._read(self)
	await _page("city","06-city")
	if failed: return
	await _press("Move_cards")
	await _press("Action_Table")
	await _page("challenge","06-table")
	if "28-shop" in shot_names:
		await preload("booster_check.gd").run(self)
		if failed: return
	await _press("Back")
	await _page("city")
	await _press("Action_Deck")
	await _page("practice","07-hand")
	await _press("Redraw")
	await _press("MainTab")
	await _press("Card_2")
	await _page("practice","08-cards")
	if failed: return
	await _check_rd()
	if failed: return
	await _press("ExtraTab")
	await _press("Card_1")
	await _page("practice","09-extra")
	await _press("Back")
	await _page("city")
	for key in ["ExploreDistrict","Location_street","DistrictGo","Meet_hayate","Menu","Back","Meet_hayate"]:
		await _press(key)
	await _page("dialogue")
	await preload("district_check.gd")._read(self)
	await _page("city","10-visit")
	if not preload("district_check.gd")._at(self,"street","14:00"): return
	if preload("district_check.gd")._can_meet(self,"hayate"):
		_fail("completed meeting can still be started")
		return
	await _press("Rest")
	await _page("rest","11-rest")
	await _press("Back")
	await _press("Rest")
	await _press("Confirm")
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn"]: await _press(key)
	await _page("home","12-resume")
	await _press("Chapter")
	await _page("home","12a-journal")
	await _press("CloseJournal")
	await _press("Profiles")
	await _page("profiles","13-files")
	await _press("Slot_0")
	await _page("city","14-next")
	if failed: return
	for key in ["ExploreDistrict","Location_street","DistrictGo"]: await _press(key)
	if failed: return
	if not preload("district_check.gd")._can_meet(self,"hayate"):
		_fail("the morning meeting did not reopen")
		return
	for key in ["Location_shop","DistrictGo","Visit_shop"]: await _press(key)
	await preload("district_check.gd")._read(self)
	if not preload("district_check.gd")._at(self,"shop","14:00"): return
	await _press("Meet_shiori")
	await preload("district_check.gd")._read(self)
	await _page("city","15-clues")
	await _check_letter()

func _check_letter() -> void:
	await _press("Letter")
	await _page("letter")
	await _press("Reply_sail")
	await _page("letter","16-decision")
	await _press("Send")
	await _page("letter")
	await _press("Back")
	await _page("city")
	await _press("Rest" if app.current.find_child("Rest",true,false) else "DistrictWait")
	await _page("rest")
	await _press("Confirm")
	await _page("city")
	await _press("Mail")
	await _page("dialogue","17-ending")
	await preload("district_check.gd")._read(self)
	await _page("city")
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn"]: await _press(key)
	await _page("home")
	await _press("Chapter")
	await _page("home","17a-journal")
	await _press("OpenStory")
	await _page("city","18-complete")
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn"]: await _press(key)
	await _press("Resume")
	await _page("city")
	await _press("Mail")
	await _page("dialogue")
	await preload("district_check.gd")._read(self)
	await _page("city")
	if not failed:
		print("GAME FLOW OK / ", get_tree().root.size, " / revision ", app.revision, " / frames ", Engine.get_process_frames())
		await finish_with_sfx()

func finish_with_sfx() -> void:
	# 固定帧率的演练可能比混音线程更快。等最后的翻页或交易音效播完再退出。
	var deadline := Time.get_ticks_msec()+1000
	var sounds := get_node("/root/GameSfx").get_children()
	while Time.get_ticks_msec()<deadline and sounds.any(func(node): return node is AudioStreamPlayer and node.playing):
		await get_tree().process_frame
	get_tree().quit(0)

func _check_rd() -> void:
	var inspector: Control = app.current.get_node("%Inspector")
	var card_id: int = inspector._card.id
	await _press("CardSeries")
	for layout in ["rd_full","rd_full_rules","rd_framed"]:
		if get_tree().root.get_meta("card_frame")!=layout or inspector._card.id!=card_id:
			_fail("practice lost selected card or layout " + layout)
			return
		await capture_frame(layout+"-tray")
		if layout in shot_names:
			await _press("ZoomCard")
			await capture_frame(layout)
			await _press("CloseCardZoom")
		await _press("CardFrame")
	await _press("CardSeries")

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
	await capture_frame(image)

# 短演出从已确认的进度直接取这一帧。等待布局稳定的七帧在 4× 时可能已经播到下一段。
func capture_frame(image: String) -> void:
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
		_fail("outside viewport: %s %s / %s / %s" % [id,point,target.get_path(),app.size])
		return
	await _click(point)

func _click(point: Vector2) -> void:
	var moved := InputEventMouseMotion.new()
	moved.position = point
	get_tree().root.push_input(moved,true)
	# 普通点击在同一帧内派发，避免桌面鼠标移动插入按下与松开之间。拖动另走跨帧检查。
	for pressed in [true,false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = point
		click.pressed = pressed
		get_tree().root.push_input(click,true)
	await _settle()

func _settle() -> void:
	for frame in 7: await get_tree().process_frame

func _fail(reason: String) -> void:
	failed = true
	push_error(reason)
	get_tree().quit(1)
