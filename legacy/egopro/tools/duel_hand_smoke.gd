extends SceneTree
## 真实 2D / 3D 棋盘与手牌，使用隔离卡面，不发决斗指令。
var _failed := false
var _fan
var _clicks: Array[int] = []
var _last_anchor := Vector2.ZERO
var _drops: Array[int] = []
var _cancelled: Array[int] = []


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
	_fan = load("res://frontend/duel/scenes/hand_card_fan.tscn").instantiate()
	root.add_child(_fan)
	_fan.hand_card_clicked.connect(func(seq, _card, anchor):
		_clicks.append(seq)
		_last_anchor = anchor)
	_fan.hand_drag_dropped.connect(func(seq, _card, _point, _set): _drops.append(seq))
	_fan.hand_drag_cancelled.connect(func(seq): _cancelled.append(seq))
	var viewports := [Vector2i(1280, 720), Vector2i(2560, 1080), Vector2i(1080, 2340)]
	for viewport_size in viewports:
		root.size = viewport_size
		for i in 4: await process_frame
		_check_flat_hand()
		_check_browse()
	await _check_mouse()
	_check_cancel_and_redeal()
	_fan.queue_free()
	if not _failed: print("Flat and fan hand gestures OK")

	var board = load("res://frontend/duel/scenes/duel_board_3d.tscn").instantiate()
	var flat = load("res://frontend/duel/scenes/duel_board_2d.tscn").instantiate()
	root.add_child(board)
	root.add_child(flat)
	for viewport_size in viewports:
		root.size = viewport_size
		flat.visible = true
		flat.set_hovered_zone("self:M3")
		for i in 4: await process_frame
		_check_board(flat, board)
		flat.visible = false
		board.set_hovered_zone("self:M3")
		await process_frame
	_check_hover(flat, board)
	board.queue_free()
	flat.queue_free()
	for i in 3: await process_frame
	if not _failed: print("Duel hand UI smoke OK")
	quit(1 if _failed else 0)


func _cards(count: int, first_seq := 0) -> void:
	var cards: Array[Dictionary] = []
	var actions := {}
	for i in count:
		cards.append({"code": 90000001 + i, "sequence": first_seq + i, "type": 1})
		actions[first_seq + i] = "summon"
	_fan.rebuild_hand(cards)
	_fan.set_actionable_hand_sequences(actions)
	_fan._process(0.25)


func _touch(point: Vector2, down: bool) -> void:
	var tap := InputEventScreenTouch.new()
	tap.index = 3
	tap.position = point
	tap.pressed = down
	root.push_input(tap, true)


func _move(point: Vector2) -> void:
	var drag := InputEventScreenDrag.new()
	drag.index = 3
	drag.position = point
	root.push_input(drag, true)


func _check_flat_hand() -> void:
	var vp: Vector2 = _fan.size
	var area := Rect2(vp.x * 0.18, 0, vp.x * 0.71, vp.y)
	_fan.set_flat_layout(true, area)
	_cards(5, 6)
	var center: Vector2 = _fan._slots[2].pos
	var point: Vector2 = _fan._slots[1].pos
	var base: float = _fan._slots[1].scl.x
	_check(is_equal_approx(center.x, area.get_center().x), "平铺手牌没有居中于棋盘中栏")
	for slot in _fan._slots:
		_check(is_zero_approx(slot.rot) and is_equal_approx(slot.pos.y, center.y), "平铺手牌有弧度")
		_check(_fan.get_hand_sequence_at(slot.pos) == slot.hand_seq, "平铺手牌命中返回了绘制序号")
	var motion := InputEventMouseMotion.new()
	motion.position = point
	root.push_input(motion, true)
	var anchor: Vector2 = _fan.get_card_action_anchor(7)
	_fan._process(0.25)
	var zoom: float = _fan._slots[1].scl.x
	_check(zoom > base * 1.8 and center.is_equal_approx(_fan._slots[2].pos), "平铺悬停未放大或挤开了邻牌 %s %s -> %s" % [vp, base, zoom])
	_check(anchor.is_equal_approx(point - Vector2(0, _fan.CARD_H * zoom * 0.5)), "菜单锚点没有对齐放大后的卡顶")
	_check(_fan.get_hand_sequence_at(anchor + Vector2.DOWN) == 7 and _fan.get_hand_sequence_at(center) == 8, "放大区或邻牌命中错误")
	_fan.set_action_hover(7)
	_fan.set_input_blocked(true)
	_fan._process(0.25)
	_check(is_equal_approx(_fan._slots[1].scl.x, zoom) and _fan.get_hand_sequence_at(point) == -1, "菜单夺取焦点后手牌缩回或仍接受点击")
	_fan.set_action_hover(-1)
	_fan.set_input_blocked(false)
	_fan._process(0.25)
	_check(is_equal_approx(_fan._slots[1].scl.x, base), "关闭操作菜单未恢复原尺寸")
	_fan.set_targeting(true)
	_fan._process(0.25)
	_check(point.is_equal_approx(_fan._slots[1].pos) and _fan.get_hand_sequence_at(point) == -1, "平铺选格时手牌移动或抢占输入 %s %s -> %s" % [vp, point, _fan._slots[1].pos])
	_fan.set_targeting(false)
	_clicks.clear()
	_touch(point, true)
	_touch(point, false)
	_check(_clicks == [7] and anchor.is_equal_approx(_last_anchor), "触摸点选未使用协议序号或放大后的卡顶锚点")
	_cards(0)
	_cards(26)
	_clicks.clear()
	_drops.clear()
	var start: Vector2 = _fan._slots[4].pos
	_mouse(start, MOUSE_BUTTON_WHEEL_DOWN, true)
	_check(_fan.get_hand_sequence_at(start) == 5, "平铺手牌滚轮没有按中栏坐标移动一张")
	_touch(start, true)
	_move(start - Vector2(area.size.x * 3, 0))
	_touch(start - Vector2(area.size.x * 3, 0), false)
	var last: Vector2 = _fan._slots.back().pos
	_check(_clicks.is_empty() and _drops.is_empty() and _fan.get_hand_sequence_at(last) == 25, "平铺手牌横滑误出牌或未到末尾")
	_check(_fan.get_card_action_anchor(0) == Vector2.ZERO and _fan.get_card_action_anchor(-1) == Vector2.ZERO, "不可见手牌仍返回菜单锚点")
	_fan.set_action_hover(25)
	_fan._process(0.25)
	_check(last.x + _fan.CARD_W * _fan._slots.back().scl.x * 0.5 <= area.end.x, "末张放大超出棋盘中栏")
	_touch(last, true)
	_move(last - Vector2(10, 160))
	_touch(last - Vector2(10, 160), false)
	_check(_drops == [25] and _clicks.is_empty(), "平铺模式横移到末张后纵拖误触选牌")
	_fan.set_flat_layout(false, Rect2())
	_cards(5)
	_check(not is_zero_approx(_fan._slots[0].rot), "切回 3D 后未恢复扇形")


func _check_browse() -> void:
	_cards(0)
	_cards(26)
	var pt := Vector2(_fan.size.x * 0.5, _fan.size.y - 54)
	_clicks.clear()
	_drops.clear()
	_touch(pt, true)
	_move(pt + Vector2(130, 5))
	_check(not _fan.is_dragging(), "横滑浏览触发了出牌")
	_move(pt + Vector2(2500, 5))
	_touch(pt + Vector2(2500, 5), false)
	_fan._process(0.25)
	var first: Vector2 = _fan._slots.front().pos
	_check(_fan.get_rect().has_point(first) and _fan._pick_card_index(first) == 0, "手牌首张滑不到或无法点中")
	_fan.set_actionable_hand_sequences({})
	_touch(pt, true)
	_move(pt - Vector2(2500, 0))
	_touch(pt - Vector2(2500, 0), false)
	_fan._process(0.25)
	var last: Vector2 = _fan._slots.back().pos
	_check(_fan.get_rect().has_point(last) and _fan._pick_card_index(last) == 25, "无可出牌时仍应能横滑到末张")
	_check(_clicks.is_empty() and _drops.is_empty(), "滑动浏览不应点选或出牌")
	_touch(last, true)
	_touch(last, false)
	_check(_clicks == [25], "横滑后点选的不是末张")
	_fan.set_actionable_hand_sequences({25: "summon"})
	_touch(last, true)
	_move(last - Vector2(25, 165))
	_touch(last - Vector2(25, 165), false)
	_check(_drops == [25], "长手牌纵拖出牌失败")


func _check_board(flat, board) -> void:
	var allowed: Array[String] = ["self:M3"]
	for view in [flat, board]:
		for zone in flat.ZONE_KEYS_ORDER:
			var pos: Vector2 = view.get_zone_screen_pos(zone)
			_check(view.pick_zone_at_screen_pos(pos) == zone, "区域中心命中错误 " + zone)
			_check(root.get_visible_rect().has_point(pos), "%s %s 区域中心超出屏幕 %s" % [view.name, root.size, zone])
		var adjacent: Vector2 = view.get_zone_screen_pos("self:M3").lerp(view.get_zone_screen_pos("self:M4"), 0.55)
		_check(view.pick_zone_at_screen_pos(adjacent, allowed).is_empty(), "落到相邻禁用区却被吸附到候选格")
	board.set_zone_highlights({"self:M3":"attack"})
	board.set_hovered_zone("self:M3")
	_check(board._zone_grid._cursor.visible, "3D 悬停准星未显示")
	board.set_hovered_zone("")
	_check(not board._zone_grid._cursor.visible, "3D 悬停准星未清除")
	_check(board._zone_grid._zone_highlights == {"self:M3":"attack"}, "悬停覆盖了攻击提示")


func _check_hover(flat, board) -> void:
	var demo := {"code": 90000001, "sequence": 2, "type": 1, "name": "A"}
	for view in [flat, board]:
		var shown: Array[int] = []
		view.apply_board_snapshot({"self":{"monsters":[demo]}})
		view.set_hovered_zone("")
		view.zone_hovered.connect(func(card): shown.append(card.code))
		view.set_hovered_zone("self:M3")
		view.set_hovered_zone("self:M3")
		view.set_hovered_zone("")
		_check(shown == [90000001], "%s 同一格重复刷新卡片详情" % view.name)
		view.set_drag_hover_zone("self:M4", false, true, demo)
		view.set_drag_hover_zone("self:M5", false, true, demo)
		view.set_drag_hover_zone("", false, false, {})
	_check(not board._drag_ghost.visible and flat._drag_zone_key.is_empty(), "拖放结束后预览残留")


func _mouse(point: Vector2, button: MouseButton, down: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.position = point
	ev.button_index = button
	ev.pressed = down
	root.push_input(ev, true)


func _check_mouse() -> void:
	_cards(0)
	_cards(15)
	_clicks.clear()
	_drops.clear()
	var start := Vector2(_fan.size.x * 0.5, _fan.size.y - 54.0)
	var before: int = _fan._pick_card_index(start)
	_mouse(start, MOUSE_BUTTON_WHEEL_DOWN, true)
	_check(_fan._pick_card_index(start) == before + 1, "鼠标滚轮未精确移动一张手牌")
	_mouse(start, MOUSE_BUTTON_LEFT, true)
	var motion := InputEventMouseMotion.new()
	motion.position = start - Vector2(220, 0)
	root.push_input(motion, true)
	_mouse(motion.position, MOUSE_BUTTON_LEFT, false)
	_check(_fan._pick_card_index(start) > before + 1 and _clicks.is_empty() and _drops.is_empty(), "鼠标按住横拖误发出牌")
	_cards(5)
	_fan.position.y = 125.0
	_check(not _fan.is_pointer_over_hand(start), "演出中手牌命中区没有随卡面下移")
	_fan.position.y = 0.0
	_mouse(start, MOUSE_BUTTON_LEFT, true)
	motion.position = start - Vector2(0, 80)
	root.push_input(motion, true)
	_check(_fan.is_dragging(), "鼠标拖出手牌失败")
	await process_frame
	_fan.set_input_blocked(true)
	_mouse(motion.position, MOUSE_BUTTON_LEFT, false)
	_check(not _fan.is_dragging() and _drops.is_empty(), "弹窗打断拖动后仍然出牌")
	_fan.set_input_blocked(false)


func _check_cancel_and_redeal() -> void:
	_cards(5)
	var origin: Vector2 = _fan._slots[2].pos
	_cancelled.clear()
	_drops.clear()
	_touch(origin, true)
	_move(origin - Vector2(0, 120))
	_fan.rebuild_hand([{"code":90000001, "sequence":0, "type":1}])
	_touch(origin - Vector2(0, 120), false)
	_check(_cancelled == [2] and _drops.is_empty(), "换牌未取消旧拖动或遗留落点")
	_fan._process(0.25)
	origin = _fan._slots[0].pos
	_fan.rebuild_hand([{"code":90000001}, {"code":90000002}])
	_check(_fan._slots[0].pos == origin, "抽一张卡使整副手牌重新飞入")
	_fan.set_targeting(true)
	_fan._process(0.25)
	_check(not _fan.is_pointer_over_hand(origin) and _fan._slots[0].pos.y > _fan.size.y, "选格时手牌仍拦截后场")
	_fan.set_targeting(false)
	_fan._process(0.25)
	_check(_fan.is_pointer_over_hand(_fan._slots[0].pos), "结束选格后手牌未恢复")
