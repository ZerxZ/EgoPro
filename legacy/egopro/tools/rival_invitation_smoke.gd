extends "res://tools/story_start_smoke.gd"
## 从真实序章点名白栞，编辑卡组后仍应保留该邀请和所选赌约，不改变原来的互动焦点。


func _trial_choices() -> Array:
	return [KEY_2, KEY_2]


func _trial_opponent() -> String:
	return "rival_shiori"


func _trial_ready(panel) -> void:
	var api := root.get_node("BackendBridge")
	var prior: Dictionary = api.call("get_rpg_world_snapshot")
	var prior_id := String(prior.selected_target.id)
	if prior_id == _trial_opponent():
		_fail("测试需要剧场焦点和受邀人不同")
		return
	for term in panel._view.terms:
		if term.id != "friendly":
			panel._choose(term.id)
			break
	var opponent_deck: String = panel._view.opponent_deck
	if opponent_deck.is_empty() or opponent_deck == panel._view.deck:
		_fail("没有展示宿敌分到的另一套卡组")
		return
	var wager := String(panel._choice)
	panel._send("edit")
	await scene_changed
	await _frames(8)
	if not current_scene.has_method("_on_return_to_duel") or not current_scene.get("_return_to_world"):
		_fail("宿敌邀请未进入故事卡组编辑器")
		return
	current_scene.call("_on_return_to_duel")
	await scene_changed
	await _frames(12)
	var resumed = current_scene.get_node("DuelInvitation")
	if not resumed.visible or resumed._view.npc != _trial_opponent() or resumed._choice != wager or resumed._view.opponent_deck != opponent_deck or resumed._confirm.disabled:
		_fail("返回后未恢复白栞的邀请和原赌约")
		return
	var after: Dictionary = api.call("get_rpg_world_snapshot")
	if after.selected_target.id != prior_id or after.duels_played != prior.duels_played:
		_fail("编辑卡组不应切换互动焦点或产生战绩")
		return
	await _key(KEY_ESCAPE)
	if resumed.visible:
		_fail("恢复后的邀约不能取消")
		return
	print("Rival invitation UI smoke OK / trial / editor / opponent / wager / focus")
	quit(0)
