extends HBoxContainer
## 顺序条复用候选动作，永远保持原列表和数字键的顺序。
const UI := preload("chrome.gd")
const Decision := preload("decision.gd")
const WIDTH := 145
var _chips := {}
var _count := 0

func _ready() -> void:
	$Trail.gui_input.connect(_scroll)

func clear() -> void:
	UI.empty($Trail/Items)
	_chips.clear()
	_count = 0
	$Trail.scroll_horizontal = 0
	hide()

func refresh(decision: Decision, words: Dictionary, tiles: Array) -> void:
	var picks := decision.picked
	var sorting: bool = decision.question.type in ["sort_card","sort_chain"]
	var full: bool = picks.size() >= decision.question.max and picks.size() < tiles.size()
	$Hint.visible = picks.is_empty() or full
	$Hint.text = words["duel.choice_limit" if full else "duel.sort_edit" if sorting else "duel.choice_edit"]
	if decision.question.get("sum",{}):
		$Hint.visible = true
		var ask := decision.question
		var count := str(ask.min) if ask.min==ask.max else "%d–%d" % [ask.min,ask.max]
		var key := "duel.sum_locked" if decision.locked_totals else "duel.sum_count"
		$Hint.text = words[key].format({"value":decision.locked_totals,"n":picks.size(),"count":count})
	$Hint.add_theme_color_override("font_color",UI.GOLD if full else UI.LIGHT)
	$Hint.tooltip_text = $Hint.text
	$Hint.custom_minimum_size.x = 244 if full else 0
	$Hint.size_flags_horizontal = SIZE_FILL if full else SIZE_EXPAND_FILL
	$Trail.visible = not picks.is_empty()
	for tile in tiles:
		var id: int = tile.item.id
		if id not in picks:
			if _chips.has(id): _chips[id].hide()
			continue
		if not _chips.has(id): _chips[id] = _chip(tile,words,sorting)
		var chip: Button = _chips[id]
		chip.show()
		chip.tooltip_text = decision.caption(tile.item,words,true)
		chip.accessibility_name = words["play.unselect_card"]+" "+chip.tooltip_text
	for i in picks.size():
		var chip: Button = _chips[picks[i]]
		if chip.get_index() != i: $Trail/Items.move_child(chip,i)
		chip.get_node("Content/Rank").text = str(i+1)
	if picks.size() > _count: _reveal.call_deferred(picks.back())
	_count = picks.size()

func _chip(tile: Button, words: Dictionary, sorting: bool) -> Button:
	var item: Dictionary = tile.item
	var label: String = item.card.get("name","")
	if label.is_empty():
		label = words["duel.sort_slot"].format({"slot":item.id+1}) if sorting else words["play.card"]+" "+str(item.id+1)
	var chip := UI.button($Trail/Items,"Remove_"+str(item.id),"",_remove.bind(tile),false,44)
	chip.custom_minimum_size.x = WIDTH
	chip.size_flags_vertical = SIZE_SHRINK_CENTER
	chip.mouse_filter = MOUSE_FILTER_PASS
	var row := UI.Style.row(chip,7)
	row.name = "Content"
	row.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	row.offset_left = 9
	row.offset_right = -9
	var rank := UI.Style.label("",19,UI.GOLD)
	rank.name = "Rank"
	rank.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	row.add_child(rank)
	var title := UI.Style.label(label,16,UI.FOREGROUND)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	UI.Style.fill(title)
	row.add_child(title)
	row.add_child(UI.Style.label("×",22,UI.LIGHT))
	return chip

func _remove(tile: Button) -> void:
	if tile.disabled: return
	tile.grab_focus()
	tile.pressed.emit()

func _reveal(id: int) -> void:
	var chip: Button = _chips.get(id)
	if chip and chip.is_visible_in_tree():
		$Trail.ensure_control_visible(chip)

func _scroll(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
		$Trail.scroll_horizontal += -WIDTH if event.button_index==MOUSE_BUTTON_WHEEL_UP else WIDTH
		accept_event()
