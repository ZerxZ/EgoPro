extends SceneTree
## 只在隔离工程执行。以真实剧场入口和对话测试接单、选人、领奖和模态焦点。

var _failed := false
var _host: Control
var _drawer
var _board
var _api: Node


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 5) -> void:
	for i in count:
		await process_frame


func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_failed = true


func _key(code: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = pressed
		root.push_input(event, true)
		await _frames(3)


func _flags() -> Dictionary:
	return _host.call("get_debug_overlay_flags_for_test")


func _command(code: int) -> void:
	await _key(KEY_A)
	if not _drawer.visible:
		_check(false, "无法打开行动总览，操作 %d，当前状态 %s" % [code, _flags()])
		return
	for tab in _drawer._view.tabs.size():
		if _drawer._view.tabs[_drawer._tab].rows.any(func(row): return row.code == code):
			for page in _drawer._pages:
				for i in _drawer._shown.size():
					var item: Dictionary = _drawer._shown[i]
					if item.code != code: continue
					_check(item.enabled, "当前行动不可用 %d" % code)
					if item.enabled: await _key(KEY_1 + i)
					await _frames()
					_check(not _drawer.visible, "选择行动后总览未收起 %d" % code)
					return
				await _key(KEY_PAGEDOWN)
			break
		await _key(KEY_E)
	_check(false, "行动总览缺少行动 %d" % code)


func _open() -> void:
	await _command(430)
	_check(_board.visible and not _drawer.visible, "行动总览无法进入委托板")
	var focus := root.gui_get_focus_owner()
	_check(focus != null and _board.is_ancestor_of(focus), "打开委托板后焦点丢失")


func _row(id: String) -> Dictionary:
	var view: Dictionary = _api.call("commission_view")
	for entry in view.entries:
		if entry.id == id: return entry
	return {}


func _run() -> void:
	_api = root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = _api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请使用 tools/test_ui.ps1 创建独立测试存档。")
		quit(1)
		return
	var stage := (load("res://frontend/rpg/era_rpg_stage.tscn") as PackedScene).instantiate()
	root.add_child(stage)
	current_scene = stage
	_host = stage.get_node("ExplorationEgoUiHost")
	_drawer = stage.get_node("ActionDrawer")
	_board = stage.get_node_or_null("CommissionBoard")
	await _frames(15)
	if not _board:
		push_error("未找到委托板节点")
		quit(1)
		return
	_host.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
	_host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames()
	await _open()
	const ID := "dispatch_intro"
	if _failed or not _board._keys.has("offer:" + ID):
		push_error("未能选择采访委托")
		quit(1)
		return
	_board._keys["offer:" + ID].pressed.emit()
	await _frames()
	var row := _row(ID)
	_check(row.get("status") == "open" and not row.get("npc", "").is_empty(), "没有可接受的委托或对象")
	if _failed:
		quit(1)
		return
	var npc: String = row.npc
	await _key(KEY_ENTER)
	_check(_row(ID).status == "active", "确认键未接单")
	_board._keys.primary.pressed.emit()
	await _frames()
	_check(not _board.visible and not _flags().input_suspended and _flags().focus_id == npc, "前往委托角色后未回到剧场或焦点错误")
	await _command(100)
	_check(_flags().dialogue, "日常对话未打开")
	# 对话期间剧场禁用快捷键。先正常读完台词，确认行动总览不会抢走对话焦点。
	await _key(KEY_A)
	_check(_flags().dialogue and not _drawer.visible, "行动总览抢占了对话")
	for step in 16:
		if not _flags().dialogue: break
		await _key(KEY_SPACE)
	_check(not _flags().dialogue and _row(ID).status == "ready", "实际对话未结束或未完成委托")
	await _open()
	if not _board.visible or not _board._keys.has("primary"):
		push_error("缺少领奖按钮")
		quit(1)
		return
	var before: int = _api.call("commission_view").coins
	_board._keys.primary.pressed.emit()
	await _frames()
	_check(_row(ID).status == "claimed", "领取后状态未更新")
	_check(not _api.call("commission_action", "claim", ID).success, "同日重复领取成功")
	_check(_api.call("commission_view").coins == before + row.reward, "发放的 DP 与承诺报酬不一致")
	await _key(KEY_ESCAPE)
	_check(not _board.visible and not _flags().input_suspended, "领奖后未恢复剧场输入")
	await _open()
	_check(_board._selected == ID and not _board._keys.has("primary"), "重新打开时，已结算委托仍可领取或选项丢失")
	_board._keys["offer:dispatch_scrim"].pressed.emit()
	await _frames()
	_host.call("set_ui_font_scale", 2.0)
	for viewport in [Vector2i(1080, 2340), Vector2i(2560, 1080), Vector2i(1280, 720)]:
		root.size = viewport
		await _frames(10)
		_check(_board._selected == "dispatch_scrim", "重排时丢失当前委托")
		_check(root.get_visible_rect().encloses(_board._keys.primary.get_global_rect()), "主要按钮超出视口 " + str(viewport))
	await _key(KEY_ESCAPE)
	_check(not _board.visible, "返回键未收起委托板")
	stage.queue_free()
	await _frames()
	if not _failed: print("Commission UI smoke OK")
	quit(1 if _failed else 0)
