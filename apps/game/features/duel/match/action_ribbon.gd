extends HBoxContainer
## 未点击时只提供悬停捷径，不接管键盘焦点。按钮与卡片之间留一条可经过的区域。
signal pick(action: Dictionary)
const UI := preload("chrome.gd")
const CardAction := preload("card_action.gd")
var _source := ""
var _path := Rect2()
var _delay := 0.0
var _bridge := Rect2()

func _ready() -> void:
	hide()
	add_theme_constant_override("separation",CardAction.GAP)
	set_process(false)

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
	if choices.is_empty() or choices.size() > 4: return
	UI.empty(self)
	_source = key
	var compact := CardAction.supports(choices, decision)
	for choice in choices:
		if compact:
			var action := CardAction.new()
			add_child(action)
			action.setup(choice, words, _choose.bind(choice), false)
			continue
		var b := UI.button(self,"Quick_"+str(choice.id),decision.caption(choice,words,false),
			_choose.bind(choice),true,45)
		b.custom_minimum_size.x = 110
		b.focus_mode = FOCUS_NONE
		b.tooltip_text = choice.effect
	var dim := CardAction.extent(choices.size()) if compact else Vector2(choices.size()*116.0-6,45)
	var left := clampf(region.get_center().x-dim.x/2,8.0,get_parent().size.x-dim.x-8)
	var top := region.position.y-dim.y-6 if region.position.y > dim.y+70 else region.end.y+6
	position = Vector2(left,top)
	size = dim
	_path = region.merge(Rect2(position,size)).grow(5)
	_bridge = Rect2(position,dim).grow(9)
	_delay = 0.075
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
