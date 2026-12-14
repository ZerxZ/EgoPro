extends HBoxContainer
## 未点击时只提供悬停捷径，不接管键盘焦点。按钮与卡片之间留一条可经过的区域。
signal pick(action: Dictionary)
const UI := preload("chrome.gd")
var _source := ""
var _path := Rect2()
var _delay := 0.0
var _bridge := Rect2()

func _ready() -> void:
	hide()
	add_theme_constant_override("separation",6)

func clear() -> void:
	_source = ""
	hide()
	set_process(false)

func offer(key: String, region: Rect2, decision: RefCounted, words: Dictionary) -> void:
	if key == _source: return
	if visible and _bridge.has_point(get_parent().get_local_mouse_position()): return
	clear()
	if decision.submitted or not decision.places.has(key): return
	if decision.question.type not in ["select_idle_cmd","select_battle_cmd"]: return
	var choices: Array = decision.places[key]
	if choices.size() > 4: return
	UI.empty(self)
	_source = key
	for choice in choices:
		var b := UI.button(self,"Quick_"+str(choice.id),decision.caption(choice,words,false),
			_choose.bind(choice),true,45)
		b.custom_minimum_size.x = 110
		b.focus_mode = FOCUS_NONE
		b.tooltip_text = choice.effect
	var width := choices.size()*116.0-6
	var left := clampf(region.get_center().x-width/2,8.0,get_parent().size.x-width-8)
	var top := region.position.y-54 if region.position.y > 146 else region.end.y+8
	position = Vector2(left,top)
	size = Vector2(width,45)
	_path = region.merge(Rect2(position,size)).grow(5)
	var y := region.position.y if top < region.position.y else region.end.y
	_bridge = Rect2(region.get_center().x-42,minf(y,top),84,absf(top-y)+45)
	_delay = 0.14
	set_process(true)

func _choose(action: Dictionary) -> void:
	clear()
	pick.emit(action)

static func primary(items: Array) -> Dictionary:
	for kind in ["attack","summon","spsummon","activate","repos","set_spell","set_monster"]:
		var matched := items.filter(func(item): return item.kind == kind)
		if matched.size() > 1: return {}
		if matched: return matched.front()
	return {}

func _process(delta: float) -> void:
	if _source.is_empty() or not _path.has_point(get_parent().get_local_mouse_position()):
		clear()
		return
	_delay -= delta
	if _delay <= 0.0: show()
