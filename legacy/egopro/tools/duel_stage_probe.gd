extends "res://frontend/duel/duel_stage.gd"
## 仅在临时场景替换外部输入输出。沿用正式棋盘、HUD、演出队列、点击和询问路由。
var submissions: Array[Dictionary] = []
var requested_chain_mode := "auto"


func _start_initial_duel_from_router() -> void:
	pass


func _schedule_android_startup_storage_permission() -> void:
	pass


func _apply_chain_mode() -> void:
	requested_chain_mode = _chain_hold.mode(_chain_mode)
	_hud.call("set_chain_hold_override", _chain_hold.hint())


func _submit_single_action(prompt_id: int, action_index: int) -> void:
	if prompt_id != _current_prompt.get("prompt_id"):
		super._submit_single_action(prompt_id, action_index)
		return
	submissions.append({"id": prompt_id, "index": action_index})
	_clear_prompt_ui()


func _submit_multi_action(prompt_id: int, indices: Array) -> void:
	if prompt_id != _current_prompt.get("prompt_id"):
		super._submit_multi_action(prompt_id, indices)
		return
	submissions.append({"id": prompt_id, "indices": indices.duplicate()})
	_clear_prompt_ui()
