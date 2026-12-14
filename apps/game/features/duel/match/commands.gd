extends PanelContainer
## 行动列始终给出完整候选，卡面快捷操作复用同一个回调。
signal pick(choice: Dictionary)
signal inspect(card: Dictionary)
signal submit
signal undo
signal cancel
signal change_chain
signal fill_counters

const UI := preload("res://features/duel/match/chrome.gd")
const Style := UI.Style
const Decision := preload("res://features/duel/match/decision.gd")
var _words: Dictionary
var _title: Label
var _hint: Label
var _list: VBoxContainer
var _footer: VBoxContainer
var _buttons := {}
var _ok: Button
var _back: Button
var _chain: Button
var _fill: Button
var _retry := false

func setup(words: Dictionary) -> void:
	_words = words
	UI.panel(self,UI.GOLD)
	var body := Style.column(self,9)
	_title = Style.label("",21,UI.GOLD)
	_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_title)
	_hint = Style.label("",17,UI.LIGHT)
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_hint)
	_chain = UI.button(body,"ChainMode","",change_chain.emit,false,40)
	_list = UI.scroll(body)
	_footer = Style.column(body,8)
	resized.connect(_fit_title)
	wait("duel.wait")

func show_chain(mode: String) -> void:
	_chain.text = _words["duel.chain_"+mode]
	_chain.tooltip_text = _words["duel.chain_keys"]

func wait(key: String) -> void:
	UI.empty(_list)
	UI.empty(_footer)
	_buttons.clear()
	_fill = null
	_title.show()
	_title.text = _words[key]
	_fit_title()
	_hint.hide()

func _fit_title() -> void:
	var px := 21
	var font := _title.get_theme_font("font")
	while px>16 and font.get_string_size(_title.text,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x>size.x-32: px -= 1
	_title.add_theme_font_size_override("font_size",px)

func offer(decision: Decision, retry: bool) -> void:
	wait("duel.choose")
	_retry = retry
	var ask := decision.question
	_title.visible = ask.type not in ["select_idle_cmd","select_battle_cmd"]
	if _title.visible:
		_title.text = _words.get("ask."+ask.type,_words["duel.choose"])
		_fit_title()
	else: _title.text = ""
	var tip := ""
	if ask.type in ["rock_paper_scissors","duel_rps"]: tip = "duel.rps"
	if ask.type == "select_place": tip = "duel.place"
	if retry: tip = "duel.retry"
	_hint.visible = not tip.is_empty()
	_hint.text = _words.get(tip,"")
	for item in ask.choices:
		var step: bool = item.kind in ["to_battle_phase","to_m2","to_end_phase","pass_chain","finish","cancel","keep_order"]
		var choice := UI.button(_footer if step else _list,"Pick_"+str(item.id),"",pick.emit.bind(item),step)
		_buttons[item.id] = choice
		if not item.card.is_empty():
			choice.mouse_entered.connect(inspect.emit.bind(item.card))
			choice.focus_entered.connect(inspect.emit.bind(item.card))
		if not item.effect.is_empty(): choice.tooltip_text = item.effect
	if decision.multiple():
		if decision.counters():
			_fill = UI.button(_footer,"Fill",_words["duel.counter_fill"],fill_counters.emit)
		var pair := Style.row(_footer,8)
		_back = UI.button(pair,"Undo",_words["duel.undo"],undo.emit)
		_ok = UI.button(pair,"Submit","",submit.emit,true)
		Style.fill(_back)
		Style.fill(_ok)
	if ask.cancel and not ask.choices.any(func(c): return c.kind in ["cancel","pass_chain","finish","no"]):
		UI.button(_footer,"Cancel",_words["play.cancel"],cancel.emit)
	refresh(decision)
	_list.get_parent().scroll_vertical = 0
	var focus := get_viewport().gui_get_focus_owner()
	if is_visible_in_tree() and (not focus or focus == _chain): focus_action()

func focus_action() -> void:
	if not is_visible_in_tree(): return
	for choice in _list.get_children():
		if not choice.disabled:
			choice.grab_focus()
			return
	_chain.grab_focus()

func refresh(decision: Decision) -> void:
	var ask := decision.question
	for item in ask.choices:
		var btn: Button = _buttons[item.id]
		if decision.counters():
			btn.disabled = decision.picked.size() >= ask.max or decision.picked.count(item.id) >= item.value
		btn.text = decision.caption(item,_words,true)
		var px := 18
		var text_width := maxf(173,size.x-78)
		var font := btn.get_theme_font("font")
		for line in btn.text.split("\n"):
			while px>14 and font.get_string_size(line,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x>text_width: px -= 1
		btn.add_theme_font_size_override("font_size",px)
		btn.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		btn.custom_minimum_size.y = 68 if btn.text.contains("\n") else 52
		btn.add_theme_color_override("font_color",UI.GOLD if item.id in decision.picked else Color.WHITE)
	if decision.multiple():
		_back.disabled = decision.picked.is_empty()
		_ok.disabled = not decision.valid_count()
		_ok.text = _words["duel.submit"]+" "+str(decision.picked.size())
		_hint.show()
		if _fill: _fill.disabled = decision.valid_count()
		_hint.text = _summary(decision)
		if _retry and decision.picked.is_empty(): _hint.text = _words["duel.retry"] + "\n" + _hint.text

func _summary(decision: Decision) -> String:
	var ask := decision.question
	var values := {"n":decision.picked.size(),"min":ask.min,"max":ask.max}
	match ask.type:
		"sort_card","sort_chain": return _words["duel.sort_count"].format(values)
		"select_counter": return _words["duel.counter_count"].format(values)
		"select_tribute":
			values.weight = decision.tribute_weight()
			return _words["duel.tribute_count"].format(values)
		"select_sum":
			if ask.get("sum",{}):
				var bounds := decision.material_range()
				values.total = str(bounds.x) if bounds.x == bounds.y else "%d–%d" % [bounds.x,bounds.y]
				values.target = ask.sum.target
				var key := "duel.sum_exact" if ask.sum.exact else "duel.sum_min"
				return _words["duel.picked"].format(values) + "\n" + _words[key].format(values)
	return _words["duel.picked"].format(values)

func focus_phase() -> void:
	for child in _footer.get_children():
		if child is Button and not child.disabled:
			child.grab_focus()
			return
