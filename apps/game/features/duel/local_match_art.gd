extends "res://generated/egogui/cards/local_art_stream.gd"
## 仅为已投影到该席位或回放画面的外部卡请求图片。队列随离场销毁。

func frame(data: Dictionary) -> Dictionary:
	_bind(data)
	return data

func _bind(data: Variant) -> void:
	if data is Array:
		for item in data: _bind(item)
	elif data is Dictionary:
		if data.get("external",false) and data.get("id") is int:
			if not data.get("unavailable",false): data.read_art = read.bind(data.id)
			return
		for value in data.values():
			if value is Dictionary or value is Array: _bind(value)
