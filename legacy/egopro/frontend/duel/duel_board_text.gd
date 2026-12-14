@tool
extends RefCounted
## 决斗盘与手牌每帧重绘。只缓存短标签和重复的数值组合，换语言或重载时清除。
signal changed

var _bridge: Node
var _labels: Dictionary = {}
var _formatted: Dictionary = {}


func bind_view(view: Node) -> void:
	if Engine.is_editor_hint():
		return
	_bridge = view.get_node_or_null("/root/BackendBridge")
	if _bridge != null and not _bridge.is_connected("SystemEventEmitted", _on_system_event):
		_bridge.connect("SystemEventEmitted", _on_system_event)


func _on_system_event(kind: String, payload: Dictionary) -> void:
	if kind == "locale_changed" or (kind == "project_hot_reloaded" and payload.get("success", true)):
		_labels.clear()
		_formatted.clear()
		changed.emit()


func ui_text(key: String) -> String:
	if _bridge == null:
		return key.get_slice(".", 2).to_upper()
	if not _labels.has(key):
		_labels[key] = _bridge.call("ui_text", key)
	return _labels[key]


func format_ui_text(key: String, args: Dictionary) -> String:
	if _bridge == null:
		return " / ".join(args.values())
	if not _formatted.has(key):
		_formatted[key] = {}
	var entries: Dictionary = _formatted[key]
	if not entries.has(args):
		if entries.size() >= 64:
			entries.clear()
		entries[args] = _bridge.call("format_ui_text", key, args)
	return entries[args]
