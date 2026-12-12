extends RefCounted
## 单次按下只能服务于一个目标。按住滑过候选预览，抬起才确认。
const MOUSE := -2
const IDLE := -1
var source := IDLE
var zone := ""


func begin(pointer: int, initial: String) -> void:
	if source == IDLE and not initial.is_empty():
		source = pointer
		zone = initial


func reset() -> void:
	source = IDLE
	zone = ""


func active() -> bool:
	return source != IDLE


static func opponent_at(zone_key: String, snapshot: Dictionary) -> bool:
	if not zone_key.begins_with("oppo:M") and not zone_key.begins_with("shared:EMZ"):
		return false
	for card in snapshot.get("opponent", {}).get("monsters", []):
		var seq := int(card.get("sequence", -1))
		if seq < 0 or seq > 6:
			continue
		var zone_id := "oppo:M%d" % (seq + 1)
		if seq > 4:
			zone_id = "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"
		if zone_id == zone_key:
			return true
	return false


static func attacks_forward(release: Vector2, start: Vector2, viewport: Rect2, zone_key: String) -> bool:
	# 不以拖过的距离推测目标，己方半场、牌堆和窗外松手都应收回箭头。
	if not viewport.has_point(release) or release.y >= start.y:
		return false
	if zone_key.begins_with("oppo:M"):
		return true
	if not zone_key.is_empty() and not zone_key.begins_with("oppo:S"):
		return false
	return release.y < viewport.get_center().y
