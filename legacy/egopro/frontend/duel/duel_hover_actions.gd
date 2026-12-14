extends RefCounted
## 2D 桌面悬停。只显示现有询问中的动作，不点击、不代答，也不计入双击。
## 保留牌与按钮间的短距离通道，让鼠标离开牌面后能可靠地移到按钮上。

var _source := ""
var _bridge := Rect2()
var _sequence := -1


func reset(hud: Control, hand: Control, close := true) -> void:
	if _source.is_empty():
		return
	_source = ""
	_sequence = -1
	_bridge = Rect2()
	hand.set_action_hover(-1)
	if close:
		hud.call("close_context_menu")


func tick(hud: Control, hand: Control, blocked: bool) -> void:
	if _source.is_empty():
		return
	if blocked or hand.is_dragging() or not hud.call("is_context_open"):
		reset(hud, hand)
	elif _sequence >= 0:
		hand.set_action_hover(_sequence)


func motion(point: Vector2, hud: Control, hand: Control, board: Control,
		hand_actions: Dictionary, zone_actions: Dictionary, prompt_id: int) -> void:
	if hud.call("is_any_modal_open") or hand.is_dragging():
		reset(hud, hand)
		return
	if not _source.is_empty():
		var menu: Rect2 = hud.call("get_flat_action_rect")
		if menu.has_area() and menu.grow(3.0).has_point(point):
			return
		if _bridge.has_point(point):
			return
	elif hud.call("is_context_open"):
		# 点按打开的菜单保持到明确的点选或取消。
		return
	if hud.call("is_point_over_hud", point):
		reset(hud, hand)
		return
	var seq: int = hand.get_hand_sequence_at(point)
	var source := ""
	var actions: Array = []
	var anchor := Vector2.ZERO
	if seq >= 0:
		if hand_actions.has(seq):
			source = "hand:%d" % seq
			anchor = hand.get_card_action_anchor(seq)
			actions = hand_actions[seq]
	elif not zone_actions.is_empty():
		var zone: String = board.pick_zone_at_screen_pos(point)
		if zone_actions.has(zone) and zone.get_slice(":", 1) not in ["GY", "BAN", "EX", "DECK"]:
			source = zone
			anchor = board.get_zone_screen_pos(zone) - Vector2(0, 40)
			actions = zone_actions[zone]
	if source == _source:
		return
	reset(hud, hand)
	if source.is_empty() or actions.is_empty() or anchor == Vector2.ZERO:
		return
	_source = source
	_sequence = seq
	_bridge = Rect2(anchor - Vector2(38, 6), Vector2(76, maxf(24, point.y - anchor.y + 6)))
	if seq >= 0:
		hand.set_action_hover(seq)
	hud.call("open_context_menu", prompt_id, source, actions, anchor)
