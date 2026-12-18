extends HBoxContainer

## 免租住户恢复收费的两步确认界面：按实际在场人物显示立绘与台词，未确认前继续免租。
signal confirmed(price: int)
signal dismissed

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const PriceEditor := preload("lease_price_editor.gd")

var _words: Dictionary
var _terms: Dictionary
var _portrait_box: PanelContainer
var _step_label: Label
var _quote: Label
var _body := VBoxContainer.new()
var _proposed := 15
var _valid := true
var _step := 1

func setup(words: Dictionary, terms: Dictionary) -> void:
	_words = words
	_terms = terms
	var default_rate := int(terms.get("default_rent", 0))
	_proposed = default_rate if default_rate > 0 else maxi(1, int(terms.get("unit_rent", 15)))
	add_theme_constant_override("separation", 24)

	var portrait_path: String = str(terms.get("portrait", ""))
	if portrait_path and ResourceLoader.exists(portrait_path):
		_portrait_box = PanelContainer.new()
		_portrait_box.custom_minimum_size = Vector2(248, 360)
		var frame := Skylight.panel(Palette.deep(), 12)
		frame.border_width_bottom = 3
		frame.border_color = Palette.primary()
		_portrait_box.add_theme_stylebox_override("panel", frame)
		var pic := TextureRect.new()
		pic.texture = load(portrait_path)
		pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		pic.mouse_filter = Control.MOUSE_FILTER_IGNORE
		Skylight.fill(pic)
		Skylight.fill(pic, true)
		Skylight.pad(_portrait_box, 10, 10).add_child(pic)
		add_child(_portrait_box)

	var right := Skylight.column(self, 14)
	Skylight.fill(right)
	Skylight.fill(right, true)

	var top := Skylight.row(right, 10)
	var title := Skylight.label(words["lease.resume_title"].format(terms), 27, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(title)
	top.add_child(title)

	var badge := PanelContainer.new()
	badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	badge.add_theme_stylebox_override("panel", Skylight.panel(Palette.deep(), 6))
	Skylight.pad(badge, 10, 4).add_child(Skylight.label(words["lease.resume_tag"], 17, Palette.glow()))
	top.add_child(badge)

	_step_label = Skylight.label("", 19, Palette.accent())
	right.add_child(_step_label)

	var speech := PanelContainer.new()
	var bubble := Skylight.panel(Palette.paper().lerp(Palette.primary(), 0.09), 10)
	bubble.border_width_left = 4
	bubble.border_color = Palette.primary()
	speech.add_theme_stylebox_override("panel", bubble)
	_quote = Skylight.label("", 22, Palette.ink())
	_quote.name = "LeaseReply"
	_quote.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(speech, 16, 12).add_child(_quote)
	right.add_child(speech)

	_body.add_theme_constant_override("separation", 14)
	Skylight.fill(_body)
	Skylight.fill(_body, true)
	right.add_child(_body)

	_render_step(1)

func adapt_width(total_width: float) -> void:
	if _portrait_box:
		_portrait_box.visible = total_width >= 820.0

func _talk(suffix: String, params: Dictionary = {}) -> String:
	var key := "lease_talk." + str(_terms.get("id", "")) + "_" + suffix
	if not _words.has(key):
		key = "lease_talk.default_" + suffix
	var raw: String = str(_words.get(key, ""))
	return raw if params.is_empty() else raw.format(params)

func _render_step(step: int) -> void:
	_step = step
	for child in _body.get_children():
		_body.remove_child(child)
		child.queue_free()

	var end_day: int = _terms.resume_end
	var info := _terms.merged({"price": _proposed, "rent": _proposed, "end": end_day}, true)

	if step == 1:
		_step_label.text = _words["lease.resume_step_1"]
		_quote.text = _talk("ask")

		var editor := PriceEditor.new()
		_body.add_child(editor)
		var default_rent := int(_terms.get("default_rent", 0))
		editor.setup(_words, {
			"min": 1,
			"max": int(_terms.get("max_rent", 999999)),
			"value": _proposed,
			"allow_zero": false,
			"default_rent": default_rent,
			"show_default": default_rent > 0
		})

		var preview := Skylight.label(_words["lease.resume_preview"].format(info), 20, Palette.muted())
		preview.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_body.add_child(preview)

		var buttons := Skylight.row(_body, 14)
		var cancel := Skylight.button(_words["lease.resume_keep_free"], false)
		cancel.name = "CancelLease"
		cancel.pressed.connect(dismissed.emit)
		var propose := Skylight.button(_words["lease.resume_propose"].format(_terms), true)
		propose.name = "ProposeResume"
		propose.pressed.connect(func():
			if _valid: _render_step(2))
		for button in [cancel, propose]:
			buttons.add_child(button)
			Skylight.fill(button)

		editor.changed.connect(func(value: int, ok: bool):
			_proposed = value
			_valid = ok
			propose.disabled = not ok
			if ok:
				var updated := _terms.merged({"price": value, "rent": value, "end": end_day}, true)
				preview.text = _words["lease.resume_preview"].format(updated))
		editor.submitted.connect(func():
			if _valid: _render_step(2))
		cancel.grab_focus.call_deferred()
	else:
		_step_label.text = _words["lease.resume_step_2"]
		_quote.text = _talk("confirm", info)

		var summary_card := PanelContainer.new()
		var card_style := Skylight.panel(Palette.deep(), 10)
		card_style.border_width_top = 3
		card_style.border_color = Palette.gold()
		summary_card.add_theme_stylebox_override("panel", card_style)
		var summary_col := Skylight.column(Skylight.pad(summary_card, 16, 12), 6)
		var line_main := Skylight.label(_words["lease.resume_summary"].format(info), 21, Color.WHITE)
		line_main.name = "LeaseSummary"
		line_main.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		summary_col.add_child(line_main)
		var line_sub := Skylight.label(_words["lease.resume_no_backbill"], 19, Palette.glow())
		line_sub.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		summary_col.add_child(line_sub)
		_body.add_child(summary_card)

		var buttons := Skylight.row(_body, 12)
		var cancel := Skylight.button(_words["lease.resume_decline"], false)
		cancel.name = "CancelLease"
		cancel.pressed.connect(dismissed.emit)
		var revise := Skylight.button(_words["lease.resume_revise"], false)
		revise.name = "ReviseResume"
		revise.pressed.connect(func(): _render_step(1))
		var accept := Skylight.button(_words["lease.resume_confirm"], true)
		accept.name = "ConfirmLease"
		accept.pressed.connect(func(): confirmed.emit(_proposed))
		for button in [cancel, revise, accept]:
			buttons.add_child(button)
			Skylight.fill(button)
		cancel.grab_focus.call_deferred()
