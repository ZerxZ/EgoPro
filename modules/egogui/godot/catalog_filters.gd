extends HBoxContainer
## 目录只传查询和勾选状态，商品归属、筛选字段和可购数量由调用页提供。

signal changed
signal submitted

const Skylight := preload("skin.gd")
const Palette := preload("palette.gd")

var search := LineEdit.new()
var stock: Button
var _count: Label
var _all: String
var _available: String
var _format: String

func setup(prefix: String, hint: String, all_text: String, available: String, count_format: String,
		state: Dictionary, locked := false) -> void:
	add_theme_constant_override("separation",12)
	_all = all_text
	_available = available
	_format = count_format
	search.name = prefix+"Search"
	search.text = state.get("query","")
	search.placeholder_text = hint
	search.accessibility_name = hint
	search.clear_button_enabled = true
	search.editable = not locked
	if locked: search.focus_mode = FOCUS_NONE
	search.add_theme_font_size_override("font_size",21)
	search.add_theme_color_override("font_color",Color.WHITE)
	search.add_theme_color_override("font_placeholder_color",Skylight.FOG)
	search.add_theme_color_override("caret_color",Palette.glow())
	var field := Skylight.panel(Palette.night(),7)
	field.content_margin_left = 16
	field.content_margin_right = 14
	field.set_border_width_all(1)
	field.border_color = Palette.glow()
	for style in ["normal","read_only"]: search.add_theme_stylebox_override(style,field)
	search.add_theme_stylebox_override("focus",Palette.ring())
	Skylight.fill(search)
	add_child(search)
	search.text_changed.connect(func(_value): changed.emit())
	search.text_submitted.connect(func(_value): submitted.emit())
	stock = Skylight.button(all_text)
	stock.name = prefix+"Stock"
	stock.disabled = locked
	stock.custom_minimum_size.x = 128
	stock.toggle_mode = true
	stock.set_pressed_no_signal(state.get("stock",false))
	stock.toggled.connect(func(_value): changed.emit())
	var active := stock.get_theme_stylebox("pressed").duplicate() as StyleBoxFlat
	active.bg_color = Palette.gold()
	for style in ["pressed","hover_pressed"]:
		stock.add_theme_stylebox_override(style,active)
		stock.add_theme_color_override("font_"+style+"_color",Palette.on_gold())
	add_child(stock)
	_count = Skylight.label("",20,Color.WHITE)
	_count.name = prefix+"Count"
	_count.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_count.custom_minimum_size.x = 108
	var bg := Skylight.panel(Palette.deep(),7)
	bg.content_margin_left = 10
	bg.content_margin_right = 10
	_count.add_theme_stylebox_override("normal",bg)
	add_child(_count)

func state() -> Dictionary:
	return {"query":search.text,"stock":stock.button_pressed}

func reset() -> void:
	search.clear()
	stock.set_pressed_no_signal(false)
	changed.emit()
	search.grab_focus()

func matching(items: Array, quantity: String, fields: Array) -> Array:
	stock.text = _available if stock.button_pressed else _all
	var terms := search.text.strip_edges().to_lower().split(" ",false)
	var result := []
	for item in items:
		if stock.button_pressed and not item[quantity]: continue
		if not terms.is_empty():
			var source := ""
			for field in fields: source += " "+str(item[field])
			source = source.to_lower()
			var matches := true
			for term in terms:
				if not source.contains(term):
					matches = false
					break
			if not matches: continue
		result.append(item)
	_count.text = _format.format({"count":result.size(),"total":items.size()})
	return result
