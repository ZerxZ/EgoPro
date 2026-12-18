extends ColorRect

signal confirm(action: String, payload: Dictionary)
signal dismiss

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const PriceEditor := preload("lease_price_editor.gd")
const ResumeView := preload("lease_resume_view.gd")
const RenovateView := preload("suite_renovate_view.gd")

var source: Button
var _sheet: PanelContainer
var _scroll: ScrollContainer
var _resume: ResumeView
var _renovate: RenovateView
var _wide := false

func setup(words: Dictionary, operation: String, terms: Dictionary, origin: Button) -> void:
	source = origin
	name = "LeaseDialog"
	color = Color(Palette.night(), 0.73)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	_sheet = PanelContainer.new()
	_sheet.add_theme_stylebox_override("panel", Skylight.sheet())
	center.add_child(_sheet)

	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.follow_focus = true
	Skylight.fill(_scroll)
	Skylight.fill(_scroll, true)
	_sheet.add_child(_scroll)

	var pad := Skylight.pad(_scroll, 34, 28)
	Skylight.fill(pad)

	if operation == "resume":
		_wide = true
		_resume = ResumeView.new()
		Skylight.fill(_resume)
		pad.add_child(_resume)
		_resume.setup(words, terms)
		_resume.dismissed.connect(dismiss.emit)
		_resume.confirmed.connect(func(price: int):
			confirm.emit("housing_resume", {"id": terms.id, "suite": terms.suite, "target": price}))
	elif operation == "renovate":
		_wide = true
		_renovate = RenovateView.new()
		Skylight.fill(_renovate)
		pad.add_child(_renovate)
		_renovate.setup(words, terms)
		_renovate.dismissed.connect(dismiss.emit)
		_renovate.confirmed.connect(func(style: String):
			confirm.emit("housing_renovate", {"suite": terms.suite, "style": style}))
	else:
		var column := Skylight.column(pad, 18)
		Skylight.fill(column)
		match operation:
			"default": _setup_default(words, terms, column)
			"expand": _setup_expand(words, terms, column)
			"invite": _setup_invite(words, terms, column)
			"rate": _setup_rate(words, terms, column)
			_: _setup_simple(words, operation, terms, column)

	resized.connect(_arrange)
	pad.minimum_size_changed.connect(_arrange)
	_arrange()
	_arrange.call_deferred()

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0: return
	var max_w := minf(size.x - 48.0, 940.0 if _wide else 680.0)
	_sheet.custom_minimum_size.x = max_w
	if _resume:
		_resume.adapt_width(max_w)
	if _renovate:
		_renovate.adapt_width(max_w)
	var content_h: float = _scroll.get_child(0).get_combined_minimum_size().y
	var max_h := maxf(240.0, size.y - 48.0)
	_scroll.custom_minimum_size.y = minf(content_h, max_h)

func _setup_simple(words: Dictionary, operation: String, terms: Dictionary, column: Control) -> void:
	var title := Skylight.label(words["housing.ask_" + operation].format(terms), 29, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)

	var detail_key := "housing.detail_" + operation
	var free := bool(terms.get("free", false))
	var next_rent := int(terms.get("next_rent", 0))
	if operation == "renew" and next_rent > 0:
		detail_key = "lease.detail_renew_hike"
	elif operation == "move":
		if free: detail_key = "lease.detail_move_free"
		elif next_rent > 0: detail_key = "lease.detail_move_hike"
	elif operation == "end" and free:
		detail_key = "lease.detail_end_free"

	var detail := Skylight.label(words[detail_key].format(terms), 22, Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)

	var buttons := Skylight.row(column, 18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["housing.confirm_" + operation], true)
	accept.name = "ConfirmLease"
	var payload := {"id": terms.id, "suite": terms.suite}
	if operation == "move": payload.target = terms.target
	accept.pressed.connect(confirm.emit.bind("housing_" + operation, payload))
	for button in [cancel, accept]:
		buttons.add_child(button)
		Skylight.fill(button)
	cancel.grab_focus.call_deferred()

func _setup_default(words: Dictionary, terms: Dictionary, column: Control) -> void:
	var title := Skylight.label(words["lease.ask_default"], 29, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)

	var current := int(terms.get("default_rent", 15))
	var editor := PriceEditor.new()
	column.add_child(editor)
	editor.setup(words, {
		"min": 0,
		"max": int(terms.get("max_rent", 999999)),
		"value": current,
		"allow_zero": true
	})

	var detail := Skylight.label("", 21, Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)

	var buttons := Skylight.row(column, 18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["lease.confirm_default"], true)
	accept.name = "ConfirmLease"
	for button in [cancel, accept]:
		buttons.add_child(button)
		Skylight.fill(button)

	var refresh := func(price: int, ok: bool):
		accept.disabled = not ok or price == current
		if not ok: return
		var key := "lease.detail_default_free" if price == 0 else "lease.detail_default_paid"
		detail.text = words[key].format({"price": price})

	editor.changed.connect(refresh)
	refresh.call(current, true)
	accept.pressed.connect(func():
		if not accept.disabled:
			confirm.emit("housing_default", {"suite": terms.suite, "target": editor.amount}))
	editor.submitted.connect(func():
		if not accept.disabled: accept.grab_focus.call_deferred())
	cancel.grab_focus.call_deferred()

func _setup_expand(words: Dictionary, terms: Dictionary, column: Control) -> void:
	var title := Skylight.label(words["expand.ask"].format(terms), 29, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)

	var cost := int(terms.get("cost", 0))
	var dp := int(terms.get("dp", 0))
	var card := PanelContainer.new()
	var card_style := Skylight.panel(Palette.deep(), 10)
	card_style.border_width_top = 3
	card_style.border_color = Palette.gold()
	card.add_theme_stylebox_override("panel", card_style)
	var summary := Skylight.column(Skylight.pad(card, 18, 14), 8)
	var scope := Skylight.label(words["expand.scope"].format(terms), 22, Palette.gold())
	scope.name = "ExpandScope"
	scope.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary.add_child(scope)
	var rent_line := Skylight.label(words["expand.terms"].format(terms), 20, Color.WHITE)
	rent_line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary.add_child(rent_line)
	var cost_line := Skylight.label(words["expand.cost"].format(terms), 20, Color.WHITE)
	cost_line.name = "ExpandCost"
	cost_line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary.add_child(cost_line)
	if dp < cost:
		var shortfall := Skylight.label(words["expand.shortfall"].format({"shortfall": cost - dp}), 19, Palette.gold())
		shortfall.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		summary.add_child(shortfall)
	column.add_child(card)

	var note := Skylight.label(words["expand.note"].format(terms), 20, Palette.muted())
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(note)

	var buttons := Skylight.row(column, 18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["expand.confirm"].format(terms), true)
	accept.name = "ConfirmLease"
	accept.disabled = dp < cost
	accept.pressed.connect(func():
		if not accept.disabled:
			confirm.emit("housing_expand", {"target": int(terms.floor)}))
	for button in [cancel, accept]:
		buttons.add_child(button)
		Skylight.fill(button)
	cancel.grab_focus.call_deferred()

func _setup_invite(words: Dictionary, terms: Dictionary, column: Control) -> void:
	var title := Skylight.label(words["housing.ask_invite"].format(terms), 29, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)

	var initial := int(terms.get("rent", 15))
	var default_rent := int(terms.get("default_rent", initial))
	var editor := PriceEditor.new()
	column.add_child(editor)
	editor.setup(words, {
		"min": 0,
		"max": int(terms.get("max_rent", 999999)),
		"value": initial,
		"allow_zero": true,
		"default_rent": default_rent,
		"show_default": default_rent > 0
	})

	var detail := Skylight.label("", 21, Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)

	var buttons := Skylight.row(column, 18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["housing.confirm_invite"], true)
	accept.name = "ConfirmLease"
	for button in [cancel, accept]:
		buttons.add_child(button)
		Skylight.fill(button)

	var refresh := func(price: int, ok: bool):
		accept.disabled = not ok
		if not ok: return
		if price == 0:
			detail.text = words["lease.detail_invite_free"].format(terms)
			accept.text = words["lease.confirm_invite_free"]
		else:
			detail.text = words["housing.detail_invite"].format(terms.merged({"rent": price}, true))
			accept.text = words["housing.confirm_invite"]

	editor.changed.connect(refresh)
	refresh.call(initial, true)
	accept.pressed.connect(func():
		if accept.disabled: return
		if editor.amount == 0:
			confirm.emit("housing_invite_free", {"id": terms.id, "suite": terms.suite})
		else:
			var payload := {"id": terms.id, "suite": terms.suite}
			if editor.amount != initial: payload.target = editor.amount
			confirm.emit("housing_invite", payload))
	editor.submitted.connect(func():
		if not accept.disabled: accept.grab_focus.call_deferred())
	cancel.grab_focus.call_deferred()

func _setup_rate(words: Dictionary, terms: Dictionary, column: Control) -> void:
	var title := Skylight.label(words["lease.ask_rate"].format(terms), 29, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)

	var current_rent := int(terms.get("rent", 15))
	var current_next := int(terms.get("next_rent", 0))
	var default_rent := int(terms.get("default_rent", current_rent))
	var initial := current_next if current_next > 0 else current_rent

	var editor := PriceEditor.new()
	column.add_child(editor)
	editor.setup(words, {
		"min": 0,
		"max": int(terms.get("max_rent", 999999)),
		"value": initial,
		"allow_zero": true,
		"default_rent": default_rent,
		"show_default": default_rent > 0 and default_rent != current_rent,
		"keep_rent": current_rent,
		"show_keep": current_next > 0
	})

	var detail := Skylight.label("", 21, Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)

	var buttons := Skylight.row(column, 18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["lease.confirm_rate_lower"], true)
	accept.name = "ConfirmLease"
	for button in [cancel, accept]:
		buttons.add_child(button)
		Skylight.fill(button)

	var refresh := func(price: int, ok: bool):
		if not ok:
			accept.disabled = true
			return
		var info := terms.merged({"price": price})
		if price == 0:
			detail.text = words["lease.detail_rate_free"].format(info)
			accept.text = words["lease.confirm_rate_free"]
			accept.disabled = false
		elif price < current_rent:
			detail.text = words["lease.detail_rate_lower"].format(info)
			accept.text = words["lease.confirm_rate_lower"]
			accept.disabled = false
		elif price == current_rent:
			if current_next > 0:
				detail.text = words["lease.detail_rate_cancel_hike"].format(info)
				accept.text = words["lease.confirm_rate_cancel_hike"]
				accept.disabled = false
			else:
				detail.text = words["lease.detail_rate_same"].format(info)
				accept.text = words["lease.confirm_rate_lower"]
				accept.disabled = true
		else:
			if price == current_next:
				detail.text = words["lease.detail_rate_same_hike"].format(info)
				accept.text = words["lease.confirm_rate_hike"]
				accept.disabled = true
			else:
				detail.text = words["lease.detail_rate_hike"].format(info)
				accept.text = words["lease.confirm_rate_hike"]
				accept.disabled = false

	editor.changed.connect(refresh)
	refresh.call(initial, true)
	accept.pressed.connect(func():
		if not accept.disabled:
			confirm.emit("housing_rate", {"id": terms.id, "suite": terms.suite, "target": editor.amount}))
	editor.submitted.connect(func():
		if not accept.disabled: accept.grab_focus.call_deferred())
	cancel.grab_focus.call_deferred()
