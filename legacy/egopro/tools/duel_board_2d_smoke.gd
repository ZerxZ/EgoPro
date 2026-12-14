extends SceneTree
## 用真实盘面脚本和合成快照校验卡位投影、点击、阶段事件与手牌边界。
const HandLayout := preload("res://frontend/duel/components/duel_hand_layout.gd")
const Surface := preload("res://frontend/duel/components/duel_tactical_surface.gd")
var _failed := false
var _board: DuelBoard2D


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
	_board = load("res://frontend/duel/scenes/duel_board_2d.tscn").instantiate()
	root.add_child(_board)
	_board.visible = true
	_board.apply_board_snapshot({
		"turn_owner": "oppo", "phase": "DamageCal",
		"self": {"extra_count": 14, "deck_count": 31,
			"monsters": [{"code": 90000001, "sequence": 3, "position": "FaceUpDefense",
				"attack": 2600, "defense": 2400, "type": 1, "overlay_count": 2}],
			"grave_count": 1, "graveyard": [{"code": 90000002}]},
		"opponent": {"hand_count": 12, "deck_count": 40, "extra_count": 15,
			"monsters": [{"code": 0, "sequence": 5, "position": "FaceDownDefence", "is_hidden": true}],
			"banished_count": 1, "banished": [{"code": 0, "is_hidden": true}]}
	})
	_board.set_zone_highlights({"self:M2": "select", "self:M4": "action"})
	_board.set_hovered_zone("self:M3")
	await process_frame
	_check(_board._belongs_to_opponent("shared:EMZ_R"), "对手的共享区卡片朝向错误")
	for key in ["shared:EMZ_R", "self:M4"]:
		_check(is_equal_approx(_board._zone_anim[key].target_angle, PI * 0.5), "守备表示必须横置 " + key)
	_check(_board.get_zone_card_data("self:GY").get("code") == 90000002, "墓地顶牌数据丢失")
	_check(_board.get_zone_card_data("oppo:BAN").get("is_hidden", false), "除外区丢失隐藏标记")
	_check(Surface.phase_index(_board._phase) == 3 and not _board._is_self_turn, "伤害计算应显示对手战斗阶段")
	var image := Image.create_empty(128, 72, false, Image.FORMAT_RGBA8)
	image.fill(Color("#40587a"))
	_board.apply_skin_mat_texture(ImageTexture.create_from_image(image))
	for rect: Rect2 in [Rect2(315, 0, 1020, 900), Rect2(186, 36, 630, 515), Rect2(36, 40, 420, 800)]:
		_board.set_play_rect(rect)
		await process_frame
		_check_geometry(rect)
	_board.apply_skin_mat_texture(null)
	_board.play_draw_flight("self")
	_check(_board._flying_cards[-1].to == HandLayout.flat_center(_board._table.play_rect), "抽卡落点未对齐手牌")
	_board.add_camera_trauma(0.9)
	_board.set_drag_hover_zone("self:S5", true, false, {})
	await process_frame
	_check(_board.pick_zone_at_screen_pos(_board.get_zone_screen_pos("self:S5")) == "self:S5", "震屏后卡位无法命中")
	_board.clear_transient_effects()
	_board.apply_board_snapshot({})
	await process_frame
	_check(Surface.phase_index(_board._phase) == -1 and _board._opponent_hand_rects().is_empty(), "清空快照后阶段或手牌残留")
	_board.queue_free()
	await process_frame
	if not _failed: print("Duel 2D board UI smoke OK")
	quit(1 if _failed else 0)


func _check_geometry(area: Rect2) -> void:
	var table := _board._table
	var allowed: Array[String] = ["self:M3"]
	_check(table.play_rect == area and table.polygons.size() == _board.ZONE_KEYS_ORDER.size(), "中央画布或卡位数量不符")
	var near := table.rects["self:M3"]
	var far := table.rects["oppo:M3"]
	_check(near.size.x > far.size.x and near.size.y > far.size.y, "远近卡位没有透视差异")
	_check(near.get_center().is_equal_approx(_board.get_zone_screen_pos("self:M3")), "阅览锚点没有对齐卡位")
	_check(_board.get_zone_screen_pos("oppo:M1").x > _board.get_zone_screen_pos("oppo:M5").x, "对手怪兽区未镜像")
	_check(_board.pick_zone_at_screen_pos(_board.get_zone_screen_pos("self:M4"), allowed).is_empty(), "禁用格吸附到了相邻格")
	for key in _board.ZONE_KEYS_ORDER:
		var center := _board.get_zone_screen_pos(key)
		var quad := table.polygons[key]
		_check(_board.pick_zone_at_screen_pos(center) == key, "卡位中心命中错误 " + key)
		for point in quad:
			_check(area.has_point(point), "卡位进入左右栏 " + key)
			_check(point.y >= area.position.y + area.size.y * 0.14 and point.y <= area.end.y - area.size.y * 0.21, "卡位压住手牌 " + key)
			_check(_board.pick_zone_at_screen_pos(point.lerp(center, 0.035)) == key, "卡位边缘命中错误 " + key)
	# 包围盒的外角位于梯形之外。使用单格过滤，防止矩形误命中被另一个近邻掩盖。
	var outer := table.polygons["self:DECK"]
	var outside := Vector2(outer[2].x - 0.5, outer[1].y + 0.5)
	var only_deck: Array[String] = ["self:DECK"]
	_check(_board.pick_zone_at_screen_pos(outside, only_deck).is_empty(), "点在卡堆梯形外部却命中了包围盒")
	for badge in table.phases:
		_check(_board.pick_zone_at_screen_pos(badge.get_center()).is_empty(), "阶段条挤占卡位")
	var hand := _board._opponent_hand_rects()
	_check(hand.size() == 12, "对手手牌数量错误")
	_check(is_equal_approx(hand[0].merge(hand[-1]).get_center().x, area.get_center().x), "对手手牌没有居中")
	for card in hand:
		_check(area.encloses(card) and card.end.y < table.field.position.y, "对手手牌侵入卡组或界面边栏")
