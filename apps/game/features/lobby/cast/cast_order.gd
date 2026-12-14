extends RefCounted

var ids: Array[String] = []
var count := 0


func load_members(available: Array, selected: Array) -> void:
	var chosen: Array[String] = []
	for id in selected:
		if available.has(id) and not chosen.has(id):
			chosen.append(id)
		if chosen.size() == 3:
			break
	if chosen.is_empty():
		for id in available.slice(0, 3):
			chosen.append(id)
	count = chosen.size()
	# 保留混搭顺序，父页确认新的名单时仍能反向滑回刚才的组合。
	if ids.size() == available.size() and ids.all(func(id): return available.has(id)):
		var first := ids.find(chosen[0]) if not chosen.is_empty() else -1
		if first >= 0 and window(first) == chosen:
			rotate(first)
			return
	ids = chosen
	if ids.is_empty():
		return
	var start := available.find(ids[0])
	for i in available.size():
		var id: String = available[(start + i) % available.size()]
		if not ids.has(id):
			ids.append(id)


func at(index: int) -> String:
	return ids[posmod(index, ids.size())]


func window(start: int) -> Array:
	var result := []
	for i in count:
		result.append(at(start + i))
	return result


func rotate(steps: int) -> void:
	var offset := posmod(steps, ids.size())
	ids = ids.slice(offset) + ids.slice(0, offset)
