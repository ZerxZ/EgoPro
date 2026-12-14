extends "res://tools/story_start_smoke.gd"
## 走真实建档和触摸签约流程。用真实输入测试跨频道、确认、返回、读档与布局。


func _tap(control: Control) -> void:
	var local := control.size * 0.5
	var at := control.get_global_transform_with_canvas() * local
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = at
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = pressed
		root.push_input(click, true)
		await _frames(4)


func _after_registration() -> void:
	var api := root.get_node("BackendBridge")
	var host := current_scene.get_node("ExplorationEgoUiHost")
	var hub = current_scene.get_node("CircuitHub")
	host.call("set_simulated_safe_area_for_test", 33, 18, 30, 30)
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames(5)
	await _key(KEY_Y)
	if not hub.visible or not hub._keys.has("accept") or not hub.is_ancestor_of(root.gui_get_focus_owner()):
		_fail("星讯打开或首屏焦点异常")
		return
	await _key(KEY_A)
	if current_scene.get_node("ActionDrawer").visible:
		_fail("星讯打开时剧场接收了快捷键")
		return
	var before: String = hub._view.stamp
	await _tap(hub._keys.accept)
	if not hub._keys.has("read") or api.circuit_action("hayate", "accept", before).is_empty():
		_fail("邀约过期事件未正确拒绝")
		return
	await _tap(hub._keys.read)
	await _tap(hub._keys.visit)
	await _tap(hub._keys.night)
	await _tap(hub._keys.trace)
	if hub._view.value != 3 or hub._view.maximum != 6:
		_fail("车载仪表与进度不一致")
		return
	await _key(KEY_E)
	await _tap(hub._keys.join)
	await _tap(hub._keys.duel)
	if not hub._confirm or root.gui_get_focus_owner() != hub._keys.cancel:
		_fail("开赛前必须确认，默认焦点应为取消")
		return
	var current: Button = hub._keys["tab:cup"]
	if not current.disabled or current.get_theme_stylebox("disabled").bg_color != hub._c.navy:
		_fail("开赛确认时当前频道失去深色底，白字不可读")
		return
	await _key(KEY_ESCAPE)
	await _key(KEY_Q)
	if hub._view.id != "garage" or hub._view.value != 3:
		_fail("取消决斗或切换频道后进度丢失")
		return
	await _tap(hub._keys.history)
	if not is_instance_valid(hub._history) or api.circuit_history().size() < 7:
		_fail("通信记录缺少决斗者回复或赛季成绩")
		return
	current_scene.call("_handle_back_request")
	await _frames(4)
	if not hub.visible or is_instance_valid(hub._history):
		_fail("返回没有优先关闭记录")
		return
	await _key(KEY_Q)
	await _tap(hub._keys.inspect)
	await _tap(hub._keys.keeper)
	await _tap(hub._keys.record)
	if hub._view.art != "harbor" or not hub._keys.has("events"):
		_fail("调查没有走到保存证据的分支")
		return
	host.call("set_ui_font_scale", 2.0)
	api.call("set_ui_theme", "midnight")
	for viewport in [Vector2i(1080, 2340), Vector2i(2560, 1080), Vector2i(1280, 720)]:
		root.size = viewport
		await _frames(12)
		var nav: Button = hub._keys["tab:cup"]
		if not root.get_visible_rect().encloses(nav.get_global_rect()):
			_fail("星讯导航超出安全区 %s" % viewport)
			return
		hub._keys.events.grab_focus()
		await _frames(8)
		if not root.get_visible_rect().encloses(hub._keys.events.get_global_rect()):
			_fail("星讯按钮不能滚入视口 %s" % viewport)
			return
	await _key(KEY_ESCAPE)
	if hub.visible or host.call("get_debug_overlay_flags_for_test").input_suspended:
		_fail("退出星讯没有归还输入")
		return
	print("Circuit UI smoke OK / registration / contact / garage / cup / archive / sizes")
	quit(0)
