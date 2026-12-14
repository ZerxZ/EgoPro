extends "res://tools/story_start_smoke.gd"
## 使用同一条触摸签约和序章选牌路径，在真实角色存档中校验领奖与剧场输入。


func _after_registration() -> void:
	var api := root.get_node("BackendBridge")
	var host := current_scene.get_node("ExplorationEgoUiHost")
	var board = current_scene.get_node("StoryMissions")
	host.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames(6)
	await _key(KEY_J)
	if not board.visible or current_scene.get_node("CommissionBoard").visible or not board.is_ancestor_of(root.gui_get_focus_owner()):
		_fail("剧场没有打开独立的角色任务面板，或焦点落在面板外")
		return
	if not board._keys.has("tab:daily") or not board._keys.has("tab:story"):
		_fail("任务分类没有随项目内容加载")
		return
	await _key(KEY_A)
	if current_scene.get_node("ActionDrawer").visible:
		_fail("任务面板没有独占输入")
		return
	board._keys["tab:daily"].grab_focus()
	await _key(KEY_ENTER)
	if board._category != "daily" or not board._keys.has("item:visit_mission"):
		_fail("没有切换到日常任务")
		return
	var visit = board._keys["item:visit_mission"]
	if not visit is Button or visit.disabled:
		_fail("签约后不能领取查看任务奖励")
		return
	var before: int = api.call("get_rpg_world_snapshot").coins
	visit.grab_focus()
	await _key(KEY_ENTER)
	var after: int = api.call("get_rpg_world_snapshot").coins
	if after <= before or board._view.coins != after or board._feedback.is_empty() or board._category != "daily":
		_fail("单领后反馈、钱包或所选分类异常")
		return
	if api.call("claim_story_missions", board._view.character, "visit_mission", false).success:
		_fail("可以重复领取同一任务")
		return
	if board._keys.all.disabled:
		_fail("开局建档任务未计入跨分类一键领取")
		return
	board._keys.all.grab_focus()
	await _key(KEY_ENTER)
	if not board._keys.all.disabled or board._view.ready != 0 or board._view.coins <= after:
		_fail("跨分类领取后未清空可领奖项或钱包没有刷新")
		return
	var total: int = board._view.coins
	host.call("set_ui_font_scale", 2.0)
	for viewport in [Vector2i(1080, 2340), Vector2i(2560, 1080), Vector2i(1280, 720)]:
		root.size = viewport
		await _frames(10)
		if board._category != "daily" or not root.get_visible_rect().encloses(board._keys.all.get_global_rect()):
			_fail("重排时任务分类丢失或主要按钮超出安全区 %s" % viewport)
			return
	await _key(KEY_ESCAPE)
	if board.visible or host.call("get_debug_overlay_flags_for_test").input_suspended:
		_fail("任务面板关闭后剧场没有恢复输入")
		return
	await _key(KEY_J)
	if not board.visible or board._view.ready != 0 or board._view.coins != total:
		_fail("重新进入任务面板时领取状态丢失")
		return
	current_scene.call("_handle_back_request")
	await _frames(6)
	if board.visible:
		_fail("系统返回键未收起任务面板")
		return
	print("Story missions UI smoke OK / registration / claim / claim all / focus / sizes")
	quit(0)
