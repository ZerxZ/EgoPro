extends "res://tools/story_start_smoke.gd"
## 从真实序章创建角色后，检查大厅资料卡、该角色的存档列表和故事单人关卡往返。


func _tap(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventScreenTouch.new()
		event.position = point
		event.pressed = down
		root.push_input(event, true)
		await _frames(3)


func _wait_for(path: NodePath) -> bool:
	for i in 180:
		if current_scene != null and current_scene.has_node(path):
			await _frames(10)
			return true
		await process_frame
	_fail("场景切换后找不到 %s，当前场景 %s" % [path, current_scene])
	return false


func _lobby() -> Dictionary:
	return current_scene.get_node("UILayer/MainLobbyOverlay").call("get_lobby_profile_for_test")


func _after_registration() -> void:
	var api := root.get_node("BackendBridge")
	var host := current_scene.get_node("ExplorationEgoUiHost")
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames(6)
	var world: Dictionary = api.call("get_rpg_world_snapshot")
	var catalog: Dictionary = api.call("get_catalog_snapshot")
	var character: String = api.call("story_missions_view", "all", false).character
	var deck: String = api.call("get_active_world_duel_deck_id")
	await _key(KEY_ESCAPE)
	if not await _wait_for("UILayer/MainLobbyOverlay"): return
	var profile := _lobby()
	if profile.screen != "Home" or profile.character != character or character.is_empty() \
			or profile.player_name != world.player_name or profile.gender != catalog.player_gender \
			or profile.day != world.day or profile.coins != world.coins \
			or profile.portrait.is_empty() or profile.portrait != catalog.player_portrait_id:
		_fail("大厅左上角的资料与签约角色不一致 %s" % profile)
		return
	await _tap(Vector2(148, 58))
	var picker := _lobby()
	if picker.screen != "WorldLoadGame" or picker.selected_character != character or picker.selected_auto != profile.auto:
		_fail("点击角色资料没有选中当前档位与角色 %s" % picker)
		return
	# 最新角色排在角色列首位，触控左栏继续按钮读取刚保存的档位。
	await _tap(Vector2(302, 239))
	if not await _wait_for("ExplorationEgoUiHost"): return
	var restored: Dictionary = api.call("get_rpg_world_snapshot")
	if restored.player_name != profile.player_name or restored.coins != profile.coins or restored.day != profile.day \
			or api.call("story_missions_view", "all", false).character != character or api.call("get_active_world_duel_deck_id") != deck:
		_fail("读档后未恢复对应故事角色、卡组或钱包")
		return
	current_scene.get_node("ExplorationEgoUiHost").call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames(5)
	await _key(KEY_U)
	if not await _wait_for("UILayer/MainLobbyOverlay"): return
	var solo := _lobby()
	if solo.screen != "SoloHub" or not solo.story_challenges or solo.character != character:
		_fail("U 键没有打开当前角色的单人关卡 %s" % solo)
		return
	await _key(KEY_ESCAPE)
	if not await _wait_for("ExplorationEgoUiHost"): return
	if api.call("story_missions_view", "all", false).character != character or api.call("get_active_world_duel_deck_id") != deck:
		_fail("退出关卡时丢失了当前故事角色或故事卡组")
		return
	print("Lobby profile UI smoke OK / registration / save / profile / resume / solo / stage")
	quit(0)
