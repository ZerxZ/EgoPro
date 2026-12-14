extends SceneTree
## 在隔离的源码工程中验证赛季单打。Windows 试玩包复用同一个用例。


func _initialize() -> void:
	root.add_child.call_deferred(preload("res://tools/circuit_playthrough.gd").new())
