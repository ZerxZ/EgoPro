extends SceneTree
## 隔离项目下的实际决斗 HUD 和按键路由，探针只接管后端提交。
var _failed := false
var _stage
var _hud: Control
var _pid := 200


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 3) -> void:
	for i in count:
		await process_frame


func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = root.get_node("BackendBridge").call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return
	_stage = load("res://frontend/duel/duel_stage.tscn").instantiate()
	_stage.set_script(load("res://tools/duel_stage_probe.gd"))
	root.add_child(_stage)
	_hud = _stage.get_node("UILayer/DuelHudEgoUiHost")
	await _frames()
	await _check_engine_switch()
	await _check_selection()
	_check_special_prompts()
	await _check_search()
	await _check_touch()
	await _check_controller()
	_stage.queue_free()
	await _frames()
	if not _failed: print("Duel modal UI smoke OK")
	quit(1 if _failed else 0)


func _check_engine_switch() -> void:
	var api := root.get_node("BackendBridge")
	var initial: String = api.call("get_ocg_engine")
	var labels = load("res://frontend/duel/duel_labels.gd")
	for engine in ["edo", "kcg"]:
		_hud.emit_signal("HudActionRequested", "set_ocg_engine:" + engine)
		await _frames()
		_check(_hud.call("get_ocg_engine_setting") == engine and api.call("get_ocg_engine") == engine, "决斗设置未切换核心 " + engine)
		var label: String = api.call("get_ocg_engine_label", engine)
		_check(label.contains(engine.to_upper()), "核心标签未区分 " + engine)
		for session in [{}, {"is_tag":true}, {"is_match":true}, {"solitaire_hand_test":true}]:
			var title: String = labels.session_title(session, "决斗者", true, engine)
			_check(title.contains(label), "对局或试手标题缺少核心名称 " + title)
	_hud.call("set_active_ocg_engine", "edo")
	_check(_hud.call("get_ocg_engine_setting") == "kcg", "本局核心覆盖了下局选择")
	_hud.call("set_active_ocg_engine", "")
	api.call("set_ocg_engine", initial)
	await _frames()
	_check(_hud.call("get_ocg_engine_setting") == initial, "核心变更事件未刷新 HUD")


func _open(kind: String, data: Array, minimum := 1, maximum := 1, multi := false, cancel := -999, finish := -999, mode := "card_strip") -> void:
	_pid += 1
	_stage.submissions.clear()
	_stage._current_prompt = {"prompt_id":_pid, "prompt_type":kind}
	_hud.call("open_decision_modal_v2", _pid, mode, kind, "测试询问", "", "", mode == "card_strip", multi, minimum, maximum, cancel, "取消", finish, "完成", data)


func _item(idx: int, value := 0, second := 0) -> Dictionary:
	return {"label":"候选 %d" % idx, "action_index":idx, "sum_val1":value, "sum_val2":second, "badge":"M%d" % idx}


func _pick(pos: int) -> bool:
	return _hud.call("trigger_modal_quick_pick", pos)


func _confirm() -> bool:
	return _hud.call("trigger_modal_confirm")


func _sent(indices: Array) -> bool:
	return _stage.submissions == [{"id":_pid, "indices":indices}]


func _press(keycode: Key) -> void:
	for down in [true, false]:
		var key := InputEventKey.new()
		key.pressed = down
		key.keycode = keycode
		root.push_input(key, true)


func _check_selection() -> void:
	var items := [_item(7), _item(21), _item(5)]
	_open("select_card", items, 2, 2, true, 92)
	await _frames()
	_press(KEY_2)
	_press(KEY_1)
	_press(KEY_3)
	_check(_hud.call("can_confirm_current_modal"), "数字键多选没有生效")
	_press(KEY_ESCAPE)
	await _frames()
	_check(_stage.submissions.is_empty() and not _confirm(), "Esc 应仅撤回一步，不能连带取消询问")
	_check(_pick(2) and _confirm() and _sent([21, 5]), "多选超限替换了原有目标，或撤回后顺序错误")
	_check(not _confirm() and _sent([21, 5]), "已提交的询问重复确认")
	_open("announce_attrib", items, 2, 2, true, -999, -999, "option_list")
	_pick(0)
	_pick(2)
	_pick(1)
	_check(_confirm() and _sent([7, 5]), "属性列表允许超出声明数量")
	_open("sort_card", items, 3, 3, true)
	_hud.call("configure_modal_extras", {"sort_meta":{"is_chain_sort":false}, "sort_keep_default_idx":0})
	_pick(1)
	_pick(0)
	_check(not _confirm(), "排列未完成时接受了提交")
	_pick(1)
	_pick(2)
	_pick(1)
	_check(_confirm() and _sent([7, 5, 21]), "重排时没有按当前先后顺序提交")
	_open("sort_chain", items, 3, 3, true)
	_hud.call("configure_modal_extras", {"sort_meta":{"is_chain_sort":true}, "sort_keep_default_idx":0})
	_check(_pick(2) and _pick(0) and not _confirm() and _pick(1) and _confirm() and _sent([5, 7, 21]), "连锁顺序未保留")
	_open("select_card", items, 2, 2, true)
	_hud.call("seed_modal_selection", [7, 7, 33, 5])
	_check(_confirm() and _sent([7, 5]), "盘面选择切换到列表时重复或未知编号污染了提交")


func _check_special_prompts() -> void:
	_open("select_sum", [_item(7, 2, 4), _item(8, 3), _item(9, 8)], 1, 2, true)
	_hud.call("configure_modal_extras", {"sum_meta":{"exact":true, "target_sum":8, "must_cards":[{"name":"固定项", "val1":1}]}})
	_pick(2)
	_pick(0)
	_check(not _confirm(), "凑和提前确认")
	_pick(1)
	_check(_confirm() and _sent([7, 8]), "快捷键没有遵守双值、固定项或不可凑和候选")
	_open("select_tribute", [{"action_index":19, "label":"双份", "tribute_weight":2}], 2, 1, true)
	_check(_pick(0) and _confirm() and _sent([19]), "单张双份贡献没有通过")
	_open("select_unselect", [], 1, 1, false, -999, 13)
	_check(_confirm() and _stage.submissions == [{"id":_pid, "index":13}], "仅有结束选项时弹窗卡死")
	_open("select_chain", [_item(27)], 1, 1, false, 44)
	_hud.call("request_surrender_confirm")
	_check(not _pick(0) and not _confirm() and not _hud.call("trigger_modal_cancel"), "快捷键穿透二次确认")
	_hud.call("handle_back_action")
	_check(_confirm() and _stage.submissions == [{"id":_pid, "index":27}], "返回后没有恢复原询问")
	var many: Array = []
	for n in 9: many.append(_item(n))
	_open("select_option", many, 1, 1, false, -999, -999, "option_list")
	_check(not _confirm(), "长选项列表没有选中内容时默认提交了第一项")
	_open("select_counter", [{"action_index":4, "max_counters":2}, {"action_index":8, "max_counters":1}])
	_hud.call("configure_modal_extras", {"counter_meta":{"required_quantity":3}})
	_check(_pick(1) and _stage.submissions.is_empty(), "指示物预览直接提交了选择")
	_check(_confirm() and _stage.submissions == [{"id":_pid, "index":8}], "指示物取除未从选定动作开始")
	var counters := [{"action_index":4, "max_counters":2}, {"action_index":8, "max_counters":3}, {"action_index":9, "max_counters":3}]
	_open("select_counter", counters, 4, 4, true)
	_hud.call("configure_modal_extras", {"counter_meta":{"required_quantity":4}})
	_check(_pick(0) and _pick(0) and not _pick(0) and not _confirm(), "取除量不得超出持有数或提前提交")
	_check(_pick(1) and _pick(2) and not _pick(2), "取除总量不正确")
	_hud.call("handle_back_action")
	_check(not _confirm() and _pick(1) and _confirm() and _sent([2, 2, 0]), "逐个撤回后没有按候选顺序保留零分配")


func _check_search() -> void:
	_open("announce_card", [])
	_hud.call("configure_modal_extras", {"supports_card_search":true})
	_hud.call("update_modal_choices", [_item(90000001)])
	await _frames(5)
	var editor := _hud.get_node_or_null("EgoLineEdit_announce_card_search") as LineEdit
	if editor != null and editor.is_visible_in_tree():
		editor.grab_focus()
		_hud.call("update_modal_choices", [_item(90000002), _item(90000003)])
		await _frames()
		_check(editor.has_focus() and not _confirm(), "结果刷新丢失焦点或沿用之前的唯一结果")
		_hud.call("update_modal_choices", [_item(90000001)])
		await _frames()
		editor.text_submitted.emit(editor.text)
		_check(_stage.submissions == [{"id":_pid, "index":90000001}], "宣言搜索框 Enter 没有采用唯一结果")
	else:
		_check(false, "没有可见的宣言搜索框")
	await _frames()


func _tap(point: Vector2, canceled := false) -> void:
	for down in [true, false]:
		var event := InputEventScreenTouch.new()
		event.pressed = down
		event.canceled = not down and canceled
		event.index = 3
		event.position = point
		root.push_input(event, true)
		await _frames()


func _check_touch() -> void:
	_hud.call("set_simulated_safe_area_for_test", 54, 28, 16, 36)
	for size in [Vector2i(1280,720), Vector2i(2560,1080), Vector2i(1080,2340), Vector2i(854,480)]:
		root.size = size
		_hud.call("set_ui_font_scale", 2.0 if size.x < 900 else 1.26)
		await _frames()
		_open("select_card", [_item(7), _item(9), _item(13)], 1, 2, true)
		await _frames()
		# 选卡行居中，点中间卡片上部。使用逻辑视口坐标，避免把窗口像素误传到画布。
		var point := _hud.size * 0.5 + Vector2(19, -108)
		await _tap(point, true)
		_check(not _hud.call("can_confirm_current_modal"), "%s 系统取消触摸误选了候选卡" % size)
		await _tap(point)
		_check(_confirm() and _sent([9]), "%s 触摸中间候选卡没有得到正确动作编号" % size)
	_hud.call("set_simulated_safe_area_for_test", 0, 0, 0, 0)
	_hud.call("set_ui_font_scale", 1.26)
	root.size = Vector2i(1280,720)
	await _frames()


func _check_controller() -> void:
	_open("select_card", [_item(9), _item(15)], 1, 2, true)
	await _frames()
	for button in [JOY_BUTTON_A, JOY_BUTTON_A]:
		for down in [true, false]:
			var event := InputEventJoypadButton.new()
			event.button_index = button
			event.pressed = down
			root.push_input(event, true)
		await _frames()
	_check(_confirm() and _sent([9]), "手柄首次确认未定位到候选卡")
