extends SceneTree
## 在隔离项目中装载真实决斗场景，使用合成询问，禁止向正式对局发出提交。
var _failed := false
var _stage
var _hud: Control


func _initialize() -> void:
	_run.call_deferred()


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
	_stage._set_view_mode_2d(true)
	for i in 4: await process_frame
	_check_labels()
	_check_chain_input()
	_check_selection()
	_check_prompts()
	_check_targeting()
	_check_recovery()
	await _check_board_gestures()
	await _check_flat_actions()
	await _check_context()
	await _check_viewports()
	_check_touch()
	_stage.queue_free()
	for i in 3: await process_frame
	if not _failed: print("Duel interaction UI smoke OK")
	quit(1 if _failed else 0)


func _check_labels() -> void:
	var labels = load("res://frontend/duel/duel_labels.gd")
	var tag: String = labels.session_title({"is_tag": true, "start_lp": 23501}, "P", true, "native")
	_check(tag.contains("23501"), "双打横幅没有读取实际 LP")
	var practice: String = labels.session_title({"solitaire_hand_test": true, "start_hand": 13}, "P", false, "native")
	_check(practice.contains("13"), "试手横幅没有读取实际张数")
	_check(_stage._parse_zone_key({"zone": "Other.MonsterZone[2]", "is_opponent": true}) == "oppo:M3", "区域阵营依赖译文")
	_check(_stage._parse_zone_key({"zone": "0:SpellZone[5]"}) == "self:F", "数字区域协议无法识别")
	var router = root.get_node("SceneRouter")
	router.save_world_duel_context()
	_check(router.consume_world_duel_return().is_empty(), "没有实际开局不能产生结算")
	router.save_world_duel_context("", "", "", "", false, "dp_high_stakes")
	_check(router.consume_world_duel_return().is_empty(), "带赌约的决斗未开局也不能判负")


func _key(k: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = k
	event.pressed = down
	if down: _stage._unhandled_input(event)
	else: _stage._input(event)


func _check_chain_input() -> void:
	for mode in ["on", "off", "auto"]:
		_stage._on_hud_action("chain:" + mode)
		_check(_stage.requested_chain_mode == mode, "连锁按钮未直接切换至 " + mode)
	_key(KEY_A, true)
	_check(_stage.requested_chain_mode == "on", "按住 A 未开启连锁")
	_key(KEY_S, true)
	_check(_stage.requested_chain_mode == "off", "最后按下的 S 应优先")
	_key(KEY_S, false)
	_check(_stage.requested_chain_mode == "on", "松开 S 后应继续响应仍按住的 A")
	_stage._on_hud_action("cycle_chain")
	_stage._on_hud_action("cycle_chain")
	_key(KEY_A, false)
	_check(_stage.requested_chain_mode == "off", "释放临时覆盖后未恢复手动选择的模式")
	_key(KEY_A, true)
	_stage._notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(_stage.requested_chain_mode == "off", "切出窗口导致连锁模式卡住")
	_stage._on_hud_action("cycle_chain")


func _zone(index: int, seq: int) -> Dictionary:
	return {"action_index": index, "kind": "zone", "zone": "0:MonsterZone[%d]" % seq}


func _prompt(id: int, kind: String, choices: Array, minimum := 1, maximum := 1) -> void:
	_stage.submissions.clear()
	_stage._present_prompt(kind, {
		"prompt_id": id, "prompt_type": kind, "choices": choices,
		"supports_multi_select": maximum > 1, "min_select": minimum, "max_select": maximum,
	})


func _check_selection() -> void:
	_stage._smart_auto_select = true
	_stage._auto_place_zone = true
	_stage._pending_drop_zone_key = "self:M3"
	_prompt(21, "select_place", [_zone(7, 0), _zone(9, 2), _zone(3, 3)], 2, 2)
	_check(_stage.submissions.is_empty(), "拖牌落点不能越过多格询问")
	_stage._on_board_zone_clicked("self:M3", {})
	_stage._on_hud_action("board_confirm")
	_check(_stage.submissions.is_empty(), "不满足数量时确认不应发出指令")
	_stage._on_board_zone_clicked("self:M1", {})
	_stage._on_board_zone_clicked("self:M4", {})
	_check(_stage._selection.selected == [9, 7], "选择上限或顺序错误")
	_stage._on_board_zone_clicked("self:M3", {})
	_stage._on_board_zone_clicked("self:M4", {})
	_stage._on_hud_action("switch_select_to_modal")
	_check(_stage._selection.mode == "place", "选格期间不应切换卡片列表")
	_key(KEY_ENTER, true)
	_check(_stage.submissions == [{"id": 21, "indices": [7, 3]}], "重新选择后 Enter 未按新顺序提交")
	_stage._on_hud_action("board_confirm")
	_check(_stage.submissions.size() == 1, "重复确认导致重复提交")
	_stage._pending_drop_zone_key = "self:M3"
	_prompt(22, "select_disfield", [_zone(1, 2), _zone(4, 3)])
	_check(_stage.submissions.is_empty(), "封锁区域不应沿用之前的拖放位置")
	_prompt(23, "select_place", [_zone(2, 2), {"kind":"cancel", "action_index":8}])
	_check(_stage.submissions.is_empty(), "有取消选项时不应擅自居中落子")
	_stage._handle_cancel_or_back()
	_check(_stage.submissions == [{"id":23, "index":8}], "返回键没有提交后端提供的取消编号")
	_stage._auto_place_zone = false


func _check_prompts() -> void:
	var option := {"action_index": 17, "kind": "chain_activate", "label": "Effect"}
	_prompt(30, "select_chain", [option, {"action_index":4, "kind":"pass_chain"}])
	_stage._handle_cancel_or_back()
	_check(_stage.submissions == [{"id":30, "index":4}], "跳过连锁时没有使用 pass_chain 编号")
	_prompt(31, "select_chain", [option])
	_stage._handle_cancel_or_back()
	_check(_stage.submissions.is_empty() and _hud.call("is_any_modal_open"), "强制连锁被误取消")
	_stage._submit_single_action(30, 4)
	_stage._submit_multi_action(30, [4])
	_check(_stage._current_prompt.get("prompt_id") == 31, "过期响应关闭了新询问")
	_stage._on_duel_prompt_requested(32, "select_chain", {"choices": [option]})
	_stage._on_duel_presentation_emitted(1, "board_updated", {})
	_stage._on_system_event_emitted("prompt_dismissed", {"prompt_id": 32})
	_check(_stage._event_queue.size() == 1 and _stage._event_queue[0].kind == "presentation", "自动跳过后队列残留失效询问或丢失演出")
	_stage._event_queue.clear()
	_stage._on_system_event_emitted("prompt_dismissed", {"prompt_id": 31})
	_check(not _hud.call("is_any_modal_open"), "已显示的询问未关闭")
	var tribute := {"kind":"tribute_card", "action_index":9, "zone":"MonsterZone[0]", "tribute_weight":2}
	_prompt(33, "select_tribute", [tribute], 2, 2)
	_check(_stage.submissions.is_empty() and _hud.call("is_any_modal_open"), "有权重的祭品必须经过确认")
	var details: Dictionary = _stage._build_modal_choice_item(tribute, "select_tribute")
	_check(details.tribute_weight == 2, "祭品权重未传给 HUD")
	_prompt(34, "select_unselect", [_zone(5, 2), {"action_index":7, "kind":"finish", "label":"OK", "finish":true}])
	_stage._on_hud_action("board_confirm")
	_check(_stage.submissions == [{"id":34, "index":7}], "完成选择依赖中文提示")
	_check(_stage._pick_primary_quick_action([{"kind":"activate"}, {"kind":"activate"}]).is_empty(), "同卡多个效果不能默认选择第一条")
	_stage._pending_attack_target_zone = "self:M3"
	_prompt(35, "select_tribute", [_zone(5, 2), _zone(8, 3)])
	_check(_stage.submissions.is_empty(), "攻击目标误触发了祭品选择")
	_stage._clear_prompt_ui()


func _check_targeting() -> void:
	_stage._smart_auto_select = false
	_prompt(36, "select_card", [_zone(2, 0), _zone(8, 1), _zone(6, 2), {"kind":"cancel", "action_index":9}], 1, 2)
	_stage._on_board_zone_clicked("self:M1", {})
	_stage._on_board_zone_clicked("self:M3", {})
	_stage._handle_cancel_or_back()
	_check(_stage.submissions.is_empty() and _stage._selection.selected == [2], "返回应该先撤回最后一张，不能放弃整个询问")
	_stage._on_hud_action("board_undo")
	_check(_stage._selection.selected.is_empty() and _stage._selection.picked_zones.is_empty(), "撤回没有同步清除标号和高亮")
	_stage._on_board_zone_clicked("self:M2", {})
	_stage._on_board_zone_clicked("self:M3", {})
	_stage._on_hud_action("switch_select_to_modal")
	_check(_hud.call("is_any_modal_open"), "多选途中不能切换到列表")
	_hud.call("trigger_modal_confirm")
	_check(_stage.submissions == [{"id":36, "indices":[8, 6]}], "从棋盘切到选卡列表丢失了选择顺序")
	_prompt(37, "select_disfield", [_zone(2, 0), _zone(4, 1)], 2, 2)
	_stage._on_board_zone_clicked("self:M1", {})
	_key(KEY_BACKSPACE, true)
	_check(_stage._selection.selected.is_empty(), "键盘无法撤回不可取消的多选")
	_stage._on_board_zone_clicked("self:M2", {})
	_stage._set_view_mode_2d(false)
	_check(_stage._selection.picked_zones == ["self:M2"], "切换视角后选区丢失")
	_stage._set_view_mode_2d(true)
	_stage._clear_prompt_ui()


func _check_recovery() -> void:
	_stage.submissions.clear()
	_stage._smart_auto_select = true
	_stage._auto_place_zone = true
	_stage._pending_drop_zone_key = "self:M3"
	_stage._present_prompt("select_place", {"prompt_id":38, "prompt_type":"select_place", "manual_retry":true, "choices":[_zone(7, 2)]})
	_check(_stage.submissions.is_empty() and _stage._selection.mode == "place", "驳回的落点不应进入自动提交死循环")
	_stage._on_board_zone_clicked("self:M3", {})
	_check(_stage.submissions == [{"id":38, "index":7}], "驳回后无法手动重试")
	_stage._auto_place_zone = false
	_stage._pending_drop_zone_key = "self:M2"
	_prompt(39, "select_position", [{"action_index":2, "kind":"position"}, {"action_index":3, "kind":"position"}])
	_stage._submit_single_action(39, 3)
	_prompt(40, "select_place", [_zone(7, 2), _zone(5, 1)])
	_check(_stage.submissions == [{"id":40, "index":5}], "选择表示形式后丢失明确的拖牌落点")
	_stage._clear_prompt_ui()


func _finger(index: int, point: Vector2, down: bool, canceled := false) -> InputEventScreenTouch:
	var ev := InputEventScreenTouch.new()
	ev.index = index
	ev.position = point
	ev.pressed = down
	ev.canceled = canceled
	return ev


func _mouse(point: Vector2, down: bool, button := MOUSE_BUTTON_LEFT) -> void:
	var mouse := InputEventMouseButton.new()
	mouse.position = point
	mouse.button_index = button
	mouse.pressed = down
	root.push_input(mouse, true)


func _slide(point: Vector2) -> void:
	var drag := InputEventScreenDrag.new()
	drag.index = 4
	drag.position = point
	root.push_input(drag, true)


func _move_mouse(point: Vector2) -> void:
	var mouse := InputEventMouseMotion.new()
	mouse.position = point
	root.push_input(mouse, true)


func _check_flat_actions() -> void:
	root.size = Vector2i(1280, 720)
	for i in 4: await process_frame
	var hand = _stage._hand_fan
	_stage._set_view_mode_2d(true)
	hand.rebuild_hand([{"code":90000001, "sequence":0, "name":"Test","type":1}])
	_prompt(73, "select_idle_cmd", [{"zone":"Hand[0]","kind":"summon","action_index":4}, {"zone":"Hand[0]","kind":"set_monster","action_index":5}])
	for i in 12: await process_frame
	var card: Vector2 = hand._slots[0].pos
	var table: Rect2 = _hud.call("get_flat_play_rect")
	_check(table.position.x > 0 and table.has_point(card) and _hud.call("is_inspector_visible"), "2D 桌面没有避开常驻资料栏，桌面 %s，手牌 %s，详情 %s" % [table, card, _hud.call("is_inspector_visible")])
	_move_mouse(card)
	for i in 4: await process_frame
	var menu: Rect2 = _hud.call("get_flat_action_rect")
	_check(menu.has_area() and table.encloses(menu), "2D 悬停手牌没有在盘面内直接呈现动作")
	_move_mouse(hand.get_card_action_anchor(0))
	var action := menu.position + menu.size * Vector2(0.5, 0.25)
	_move_mouse(action)
	for i in 4: await process_frame
	_check(_hud.call("is_context_open") and _stage.submissions.is_empty(), "进入菜单时收起或悬停自动出牌")
	_mouse(action, true)
	for i in 2: await process_frame
	_mouse(action, false)
	for i in 3: await process_frame
	_check(_stage.submissions == [{"id":73,"index":4}], "悬停菜单未准确提交一次召唤")
	_prompt(74, "select_idle_cmd", [{"zone":"Hand[0]","kind":"summon","action_index":6}])
	_move_mouse(card)
	for i in 3: await process_frame
	_move_mouse(Vector2(15, 200))
	for i in 3: await process_frame
	_check(not _hud.call("is_context_open") and _stage.submissions.is_empty(), "移出手牌后悬停菜单残留或误提交")
	var many := []
	var actions := []
	for i in 18:
		many.append({"code":90000001 + i, "sequence":i, "name":"Test","type":1})
		actions.append({"zone":"Hand[%d]" % i,"kind":"summon","action_index":i})
	hand.rebuild_hand(many)
	_prompt(75, "select_idle_cmd", actions)
	for i in 18: await process_frame
	var mid: Vector2 = hand._layout.center
	var seq: int = hand.get_hand_sequence_at(mid)
	if seq == -1:
		mid.x += hand._layout.step * 0.5
		seq = hand.get_hand_sequence_at(mid)
	_move_mouse(mid)
	for i in 4: await process_frame
	_check(seq >= 0 and _hud.call("is_context_open"), "长手牌中间未命中可操作牌")
	var wheel := MOUSE_BUTTON_WHEEL_DOWN if hand._layout.offset < hand._layout.limit else MOUSE_BUTTON_WHEEL_UP
	_mouse(mid, true, wheel)
	for i in 4: await process_frame
	_check(hand.get_hand_sequence_at(mid) != seq and not _hud.call("is_context_open") and _stage.submissions.is_empty(), "滚动后仍可使用旧手牌菜单")
	_stage._clear_prompt_ui()
	hand.rebuild_hand([])


func _check_context() -> void:
	var hand = _stage._hand_fan
	hand.rebuild_hand([{"code":90000001, "sequence":0, "name":"Test","type":1}])
	_prompt(53, "select_idle_cmd", [{"zone":"Hand[0]","kind":"summon","action_index":4}, {"zone":"Hand[0]","kind":"set_monster","action_index":5}])
	for i in 12: await process_frame
	var anchor: Vector2 = hand._slots[0].pos
	_move_mouse(anchor)
	for i in 3: await process_frame
	_mouse(anchor, true)
	_mouse(anchor, false)
	for i in 3: await process_frame
	_move_mouse(Vector2(15, 200))
	for i in 2: await process_frame
	_check(_hud.call("is_context_or_phase_open"), "悬停后单击打开的菜单未保持")
	# 校正帧速差异，只验证第二击能否穿过菜单之外的空白区域。
	_stage._last_click_time_ms = Time.get_ticks_msec()
	_mouse(anchor, true)
	_mouse(anchor, false)
	_check(_stage.submissions == [{"id":53,"index":4}], "操作菜单阻挡第二击，快速出牌失败")
	hand.rebuild_hand([])
	_stage._clear_prompt_ui()
	_stage._session_id = "new"
	_stage._on_duel_presentation_emitted(71, "duel_ended", {"session_id":"old"})
	_stage._on_duel_prompt_requested(72, "select_idle_cmd", {"session_id":"old"})
	_check(_stage._event_queue.is_empty(), "重开后仍接收旧局的结算和询问")
	_stage._execute_queued_item({"kind":"presentation", "event_type":"duel_ended","payload":{"session_id":"old"}})
	_check(not _stage._duel_result_recorded, "重开后仍执行旧局结算")
	_stage._session_id = ""


func _check_board_gestures() -> void:
	_stage._smart_auto_select = false
	for flat in [true, false]:
		_stage._set_view_mode_2d(flat)
		for i in 4: await process_frame
		var board = _stage._active_board()
		var a: Vector2 = board.get_zone_screen_pos("self:M3")
		var b: Vector2 = board.get_zone_screen_pos("self:M4")
		var enemy: Vector2 = board.get_zone_screen_pos("oppo:M2")
		_prompt(50, "select_card", [_zone(3, 2), _zone(8, 3), {"kind":"cancel", "action_index": 7}], 1, 2)
		root.push_input(_finger(4, a, true), true)
		_slide(b)
		_check(_stage._selection.selected.is_empty() and _stage._targets.visible, "手指滑过候选只能预览")
		root.push_input(_finger(4, b, false), true)
		_check(_stage._selection.selected == [8] and _stage._targets._order == ["self:M4"], "触摸滑选没有以最后松手的格子为准")
		_mouse(a, true)
		_mouse(enemy, false)
		_check(_stage._selection.selected == [8], "鼠标拖出候选区仍提交")
		_mouse(a, true)
		_mouse(a, false)
		_check(_stage._selection.selected == [8, 3], "鼠标正常抬起没有加入选区")
		var esc := InputEventKey.new()
		esc.keycode = KEY_ESCAPE
		esc.pressed = true
		root.push_input(esc, true)
		esc.pressed = false
		root.push_input(esc, true)
		for i in 3: await process_frame
		_check(_stage._selection.selected == [8] and _stage.submissions.is_empty(), "一次 Escape 撤销了不止一步")
		_mouse(a, true, MOUSE_BUTTON_RIGHT)
		_mouse(a, false, MOUSE_BUTTON_RIGHT)
		_check(_stage.submissions == [{"id":50, "indices":[8]}], "达到最低数量后右键未提交当前选择")
		_stage._latest_snapshot = {"opponent":{"monsters":[{"sequence":1}]}}
		_prompt(51, "select_battle_cmd", [{"kind":"attack","zone":"MonsterZone[2]","action_index":11}])
		if flat:
			_move_mouse(a)
			for i in 3: await process_frame
			_check(_hud.call("is_context_open"), "悬停可攻击区域没有动作菜单")
			_mouse(a, true)
			_check(not _hud.call("is_context_open"), "攻击瞄准时菜单仍遮挡目标")
			_mouse(Vector2(-40, -40), false)
		root.push_input(_finger(4, a, true), true)
		_slide(enemy)
		_check(_stage._targets._aim == "oppo:M2", "攻击箭头没有吸附到经过的对方怪兽")
		root.push_input(_finger(4, enemy, false, true), true)
		_check(_stage.submissions.is_empty() and not _stage._targets.visible, "攻击手势取消后仍提交或显示准星")
		_mouse(a, true)
		_mouse(Vector2(-40, -40), false)
		_check(_stage.submissions.is_empty(), "在窗口外松手误攻击")
		root.push_input(_finger(4, a, true), true)
		_slide(enemy)
		root.push_input(_finger(4, enemy, false), true)
		_check(_stage.submissions == [{"id":51, "index":11}], "攻击拖动没有唯一提交声明")
		_prompt(52, "select_card", [{"zone":"1:MonsterZone[2]","action_index":5}, {"zone":"1:MonsterZone[1]","action_index":6}])
		_check(_stage.submissions == [{"id":52, "index":6}], "目标询问未匹配精确攻击对象")
		_stage._latest_snapshot = {}
	_stage._set_view_mode_2d(true)
	_stage._clear_prompt_ui()


func _check_viewports() -> void:
	_stage._smart_auto_select = false
	for viewport_size in [Vector2i(1280, 720), Vector2i(2560, 1080), Vector2i(1080, 2340)]:
		root.size = viewport_size
		for i in 4: await process_frame
		_prompt(40, "select_card", [_zone(5, 2)])
		var pt: Vector2 = _stage._board_2d.get_zone_screen_pos("self:M3")
		root.push_input(_finger(1, pt, true), true)
		root.push_input(_finger(1, pt, false, true), true)
		_check(_stage.submissions.is_empty(), "%s 触屏取消误提交" % viewport_size)
		root.push_input(_finger(1, pt, true), true)
		root.push_input(_finger(1, pt, false), true)
		for pressed in [true, false]:
			var mouse := InputEventMouseButton.new()
			mouse.device = -1
			mouse.position = pt
			mouse.button_index = MOUSE_BUTTON_LEFT
			mouse.pressed = pressed
			root.push_input(mouse, true)
		_check(_stage.submissions == [{"id":40, "index":5}], "%s 触屏点选失败或模拟鼠标重复提交" % viewport_size)
	root.size = Vector2i(1280, 720)
	for i in 4: await process_frame


func _check_touch() -> void:
	_stage._smart_auto_select = false
	_prompt(41, "select_card", [_zone(5, 2)])
	var pt: Vector2 = _stage._board_2d.get_zone_screen_pos("self:M3")
	_stage._unhandled_input(_finger(1, pt, true))
	_stage._input(_finger(1, pt, false, true))
	_check(_stage.submissions.is_empty(), "系统取消触摸被当作确认")
	_stage._unhandled_input(_finger(1, pt, true))
	_stage._input(_finger(1, pt, false))
	_check(_stage.submissions == [{"id":41, "index":5}], "触屏点选棋盘失败")
	var hand = _stage._hand_fan
	hand.set_input_blocked(false)
	hand.rebuild_hand([{"code": 0, "sequence": 0, "type":1}])
	hand.set_actionable_hand_sequences({0:"summon"}, {0:{"can_set":true,"can_faceup":true}})
	hand._slots[0].pos = pt
	hand._slots[0].scl = Vector2.ONE
	hand._input(_finger(4, pt, true))
	var move := InputEventScreenDrag.new()
	move.index = 4
	move.position = pt - Vector2(0, 100)
	hand._input(move)
	_check(hand.is_dragging(), "手牌拖动未启动")
	hand._input(_finger(7, pt, true))
	_check(hand._drag_is_set_mode, "第二指无法切换盖放")
	hand._input(_finger(7, pt, false))
	_check(hand.is_dragging(), "非主手指抬起中断了拖放")
	hand.set_actionable_hand_sequences({0:"set_monster"}, {0:{"can_set":true,"can_faceup":false}})
	hand._input(_finger(7, pt, true))
	_check(hand._drag_is_set_mode and hand._drag_hint() == root.get_node("BackendBridge").call("ui_text","duel.hand.fixed_set"), "仅可盖放的卡片不应提示翻面")
	hand._input(_finger(4, pt, false, true))
	_check(not hand.is_dragging() and not hand._press_active, "系统取消后仍残留手牌拖动")
