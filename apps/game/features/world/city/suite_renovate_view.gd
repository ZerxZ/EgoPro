extends BoxContainer

## 空房付费装修弹窗视图：确认前完整呈现布景变化、费用和默认租金增幅。
signal confirmed(style: String)
signal dismissed

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const SuitePreview := preload("suite_preview.gd")

var _words: Dictionary
var _terms: Dictionary
var _styles: Array = []
var _selected := ""
var _pic: TextureRect
var _preview_caption: Label
var _desc: Label
var _effect: Label
var _cost: Label
var _warning: Label
var _accept: Button
var _group := ButtonGroup.new()

func setup(words: Dictionary, terms: Dictionary) -> void:
	_words = words
	_terms = terms
	_styles = terms.get("styles", [])
	var current_style: String = str(terms.get("style", ""))
	add_theme_constant_override("separation", 22)

	var left := Skylight.column(self, 10)
	left.custom_minimum_size.x = 300
	left.add_child(Skylight.label(words["renovate.preview_label"], 19, Palette.accent()))
	var card := SuitePreview.build_card(current_style, Vector2(300, 188))
	_pic = card.find_child("SuiteScenery", true, false) as TextureRect
	left.add_child(card)
	_preview_caption = Skylight.label("", 22, Palette.ink())
	_preview_caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	left.add_child(_preview_caption)
	_desc = Skylight.label("", 18, Palette.muted())
	_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	left.add_child(_desc)

	var right := Skylight.column(self, 14)
	Skylight.fill(right)
	Skylight.fill(right, true)
	var title := Skylight.label(words["renovate.ask"].format(terms), 28, Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	right.add_child(title)

	var choices := Skylight.column(right, 8)
	var first_available := ""
	for entry: Dictionary in _styles:
		var id: String = str(entry.id)
		var installed := id == current_style
		if not installed and first_available.is_empty():
			first_available = id
		var label_params := entry.merged({"name": SuitePreview.style_name(words, id)})
		var caption: String = words["renovate.style_installed" if installed else "renovate.style_item"].format(label_params)
		var btn := Skylight.button(caption, false)
		btn.name = "Style_" + id
		btn.toggle_mode = true
		btn.button_group = _group
		btn.custom_minimum_size.y = 52
		btn.add_theme_font_size_override("font_size", 19)
		for state in ["pressed", "hover_pressed"]:
			var active := Skylight.panel(Palette.deep(), 8)
			active.border_width_left = 5
			active.border_color = Palette.gold()
			btn.add_theme_stylebox_override(state, active)
			btn.add_theme_color_override("font_" + state + "_color", Color.WHITE)
		btn.pressed.connect(_pick.bind(id))
		choices.add_child(btn)

	var summary := PanelContainer.new()
	var box := Skylight.panel(Palette.deep(), 10)
	box.border_width_top = 3
	box.border_color = Palette.gold()
	summary.add_theme_stylebox_override("panel", box)
	var summary_col := Skylight.column(Skylight.pad(summary, 16, 12), 6)
	_effect = Skylight.label("", 20, Palette.gold())
	_effect.name = "RenovateEffect"
	_effect.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary_col.add_child(_effect)
	_cost = Skylight.label("", 19, Color.WHITE)
	_cost.name = "RenovateCost"
	_cost.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary_col.add_child(_cost)
	_warning = Skylight.label("", 18, Palette.glow())
	_warning.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_warning.visible = false
	summary_col.add_child(_warning)
	var note := Skylight.label(words["renovate.note"], 18, Palette.glow())
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	summary_col.add_child(note)
	right.add_child(summary)

	var buttons := Skylight.row(right, 14)
	var cancel := Skylight.button(words["common.cancel"], false)
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismissed.emit)
	_accept = Skylight.button(words["renovate.button"], true)
	_accept.name = "ConfirmLease"
	_accept.pressed.connect(func():
		if not _accept.disabled and not _selected.is_empty():
			confirmed.emit(_selected))
	for btn in [cancel, _accept]:
		buttons.add_child(btn)
		Skylight.fill(btn)

	var initial := first_available if not first_available.is_empty() else (str(_styles[0].id) if not _styles.is_empty() else "")
	if not initial.is_empty():
		var target_btn := choices.get_node_or_null("Style_" + initial) as Button
		if target_btn:
			target_btn.set_pressed_no_signal(true)
		_pick(initial)
	cancel.grab_focus.call_deferred()

func adapt_width(total_width: float) -> void:
	vertical = total_width < 760.0

func _pick(style_id: String) -> void:
	_selected = style_id
	var chosen := {}
	for entry: Dictionary in _styles:
		if str(entry.id) == style_id:
			chosen = entry
			break
	if chosen.is_empty():
		return
	SuitePreview.apply_style(_pic, style_id)
	var style_title := SuitePreview.style_name(_words, style_id)
	_preview_caption.text = style_title
	_desc.text = SuitePreview.style_desc(_words, style_id)

	var current_style: String = str(_terms.get("style", ""))
	var dp: int = int(_terms.get("dp", 0))
	var cost: int = int(chosen.cost)
	var bonus: int = int(chosen.bonus)
	var base_rent: int = int(_terms.get("base_rent", _terms.get("unit_rent", 15)))
	var current_bonus: int = int(_terms.get("bonus", 0))
	var default_is_free: bool = bool(_terms.get("default_is_free", false))
	var default_custom: bool = bool(_terms.get("default_custom", false))
	var building_default: int = int(_terms.get("building_default", base_rent))
	var max_rent: int = int(_terms.get("max_rent", 999999))

	if default_is_free:
		_effect.text = _words["renovate.effect_free_default"].format({
			"base_before": mini(max_rent, base_rent + current_bonus),
			"base_after": mini(max_rent, base_rent + bonus),
			"bonus": bonus
		})
	else:
		var anchor := building_default if default_custom else base_rent
		_effect.text = _words["renovate.effect"].format({
			"before": mini(max_rent, anchor + current_bonus),
			"after": mini(max_rent, anchor + bonus),
			"bonus": bonus
		})

	_cost.text = _words["renovate.cost"].format({"cost": cost, "dp": dp})
	_accept.text = _words["renovate.confirm"].format({"cost": cost})

	if style_id == current_style:
		_warning.text = _words["renovate.already"]
		_warning.visible = true
		_accept.disabled = true
	elif dp < cost:
		_warning.text = _words["renovate.shortfall"].format({"shortfall": cost - dp})
		_warning.visible = true
		_accept.disabled = true
	else:
		_warning.visible = false
		_accept.disabled = false
