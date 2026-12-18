extends VBoxContainer
## 柜台只缓存本次查看的张数，交由上层再次报价和确认。

signal inspect(card: Dictionary)
signal order(count: int)
signal adjusted(count: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Packet := preload("packet.gd")
const Style := preload("counter_style.gd")
const Stage := preload("single_stage.gdshader")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
const MINT := Color("78f3cf")

var count := 1
var _words: Dictionary
var _card: Dictionary
var _key := ""
var _limit := 0
var _reduced := false
var _sky := ShaderMaterial.new()
var _stage := ColorRect.new()
var _face := Face.new()
var _motion: Tween
var _grade: Label
var _title: Label
var _unit: Label
var _totals: Array[Label] = []
var _hint: Label
var _stepper: HBoxContainer
var _amount := LineEdit.new()
var _less: Button
var _more: Button
var _max: Button
var _order: Button
var _listing := false
var _available := 0


func setup(words: Dictionary) -> void:
	_words = words
	_reduced = get_tree().root.get_meta("reduce_motion",false)
	add_theme_constant_override("separation",10)
	Skylight.fill(self)
	Skylight.fill(self,true)
	_showcase()
	var heading := Skylight.row(self,16)
	_title = Skylight.label("",26,Color.WHITE)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title)
	heading.add_child(_title)
	_unit = Skylight.label("",23,Palette.gold())
	heading.add_child(_unit)
	var strip := PanelContainer.new()
	strip.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),7))
	add_child(strip)
	var stats := Skylight.row(Skylight.pad(strip,8,9),8)
	for key in ["stock","held","sellable"]:
		var cell := Skylight.row(stats,12)
		cell.alignment = BoxContainer.ALIGNMENT_CENTER
		Skylight.fill(cell)
		cell.add_child(Skylight.label(words["singles."+key],19,Color("bdd9ec")))
		var value := Skylight.label("",25,MINT if key=="sellable" else Color.WHITE)
		_totals.append(value)
		cell.add_child(value)
	_hint = Skylight.label("",19,Palette.glow())
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_hint)
	_controls()


func _showcase() -> void:
	_sky.shader = Stage
	_sky.set_shader_parameter("deep",Palette.deep())
	_sky.set_shader_parameter("reduced",_reduced)
	_stage.material = _sky
	_stage.custom_minimum_size.y = 270
	_stage.clip_contents = true
	Skylight.fill(_stage,true)
	add_child(_stage)
	_stage.add_child(_face)
	_face.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	_face.style_override = Face.showcase_style(get_tree().root)
	_face.feature(not _reduced)
	_grade = Skylight.label("",23,Color("07192b"))
	_grade.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_grade.position = Vector2(17,15)
	_grade.size = Vector2(62,34)
	_stage.add_child(_grade)
	var eye := TextureRect.new()
	eye.texture = Eye
	eye.modulate = Palette.glow()
	eye.mouse_filter = MOUSE_FILTER_IGNORE
	_stage.add_child(eye)
	eye.set_anchors_preset(PRESET_TOP_RIGHT)
	eye.position = Vector2(_stage.size.x-44,19)
	var view := Button.new()
	view.name = "SingleInspect"
	view.tooltip_text = _words["singles.enlarge"]
	view.accessibility_name = view.tooltip_text
	view.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","focus"]:
		var rim := Skylight.panel(Color.TRANSPARENT,3)
		rim.set_border_width_all(3 if state=="focus" else 1)
		rim.border_color = Palette.gold() if state=="focus" else Color(Palette.glow(),0.24 if state=="normal" else 1.0)
		view.add_theme_stylebox_override(state,rim)
	view.pressed.connect(func(): inspect.emit(_card))
	_stage.add_child(view)
	view.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_stage.resized.connect(_fit)
	_fit()


func _fit() -> void:
	var area := _stage.size.max(Vector2.ONE)
	_sky.set_shader_parameter("extent",area)
	var h := minf(area.y*0.85,area.x*0.92)
	_face.size = Vector2(h*5.0/7.0,h)
	_face.pivot_offset = Vector2(_face.size.x*0.5,h)
	_face.position = Vector2(area.x*0.5,area.y*0.89)-_face.pivot_offset


func _controls() -> void:
	var row := Skylight.row(self,16)
	_stepper = Skylight.row(row,9)
	_less = _button("SingleLess","less",_step.bind(-1))
	_amount.name = "SingleCount"
	_amount.alignment = HORIZONTAL_ALIGNMENT_CENTER
	_amount.custom_minimum_size.x = 94
	_amount.max_length = 10
	_amount.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	_amount.select_all_on_focus = true
	_amount.add_theme_font_size_override("font_size",25)
	_amount.add_theme_color_override("font_color",Color.WHITE)
	_amount.add_theme_color_override("font_uneditable_color",Skylight.FOG)
	_amount.add_theme_color_override("caret_color",MINT)
	var field := Skylight.panel(Palette.night(),5)
	field.border_width_bottom = 2
	field.border_color = MINT
	for style in ["normal","read_only"]: _amount.add_theme_stylebox_override(style,field)
	_amount.add_theme_stylebox_override("focus",Palette.ring())
	_amount.text_changed.connect(_input_count)
	_amount.focus_exited.connect(func(): _amount.text = str(count))
	_amount.text_submitted.connect(func(_value): _order.grab_focus.call_deferred())
	_stepper.add_child(_amount)
	_more = _button("SingleMore","more",_step.bind(1))
	_max = _button("SingleMax","max",func(): _edit(_limit))
	_max.custom_minimum_size.x = 116
	_max.clip_text = true
	_order = Skylight.button("",true)
	_order.name = "SingleOrder"
	_order.add_theme_font_size_override("font_size",24)
	Style.paint(_order,false,true)
	Skylight.fill(_order)
	_order.pressed.connect(func(): order.emit(count))
	row.add_child(_order)


func _button(id: String, key: String, callback: Callable) -> Button:
	var button := Skylight.button(_words["single_detail."+key],true)
	button.name = id
	button.custom_minimum_size.x = 56
	for state in ["normal","hover","pressed","disabled"]:
		var surface := button.get_theme_stylebox(state) as StyleBoxFlat
		surface.content_margin_left = 9
		surface.content_margin_right = 9
	button.pressed.connect(callback)
	_stepper.add_child(button)
	return button


func present(item: Dictionary, card: Dictionary, amount := 1) -> void:
	var listing: bool = item.mode == "list"
	if _listing != listing: Style.paint(_order,listing,not listing)
	_listing = listing
	_available = item.available
	_card = card
	_title.text = item.name
	_unit.text = _words["single_detail.ask" if listing else "single_detail.unit"].format(item)
	var rarity: Color = Packet.COLORS.get(item.rarity,Palette.glow())
	_grade.text = item.rarity
	_grade.visible = not _grade.text.is_empty()
	var tag := Skylight.panel(rarity,3)
	tag.skew = Vector2(-0.15,0)
	_grade.add_theme_stylebox_override("normal",tag)
	_sky.set_shader_parameter("tint",rarity)
	_face.setup(_card)
	if _key != item.key and not _reduced:
		if _motion: _motion.kill()
		_face.scale = Vector2.ONE*0.94
		_motion = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_motion.tween_property(_face,"scale",Vector2.ONE,0.22)
	_key = item.key
	for i in _totals.size():
		var total := str(item[["owned","reserved","available"][i]])
		_totals[i].text = total
		_totals[i].add_theme_font_size_override("font_size",18 if total.length()>5 else 25)
	_hint.text = _words["single_detail.help_list" if listing else "singles.help_"+item.mode].format(item)
	_limit = item.limit
	_amount.editable = _limit > 1
	_amount.tooltip_text = _words["singles.quantity"].format(item)
	_amount.accessibility_name = _amount.tooltip_text
	_max.text = _words["single_detail.max"].format(item)
	_order.disabled = _limit < 1
	_order.text = _words["single_detail.list" if listing else "singles."+item.mode]
	if _order.disabled:
		if item.mode in ["buy","buyback"]: _order.text = _words["singles.insufficient"]
		elif item.reserved and not item.available: _order.text = _words["singles.locked"]
		else: _order.text = _words["single_detail.unavailable"]
	_select(amount)

func mark_listed(picked: int, limit: int) -> void:
	if not _listing: return
	_limit = limit
	_amount.editable = _limit > 1
	_max.text = _words["single_detail.max"].format({"limit":limit})
	_order.disabled = limit == 0
	if limit > 0: _order.text = _words["counter.discard" if picked else "single_detail.list"]
	elif _available > 0: _order.text = _words["counter.full"]
	_select(maxi(picked,1))


func _input_count(value: String) -> void:
	if value.is_empty(): return
	_edit(value.to_int() if value.is_valid_int() else count)


func _step(delta: int) -> void:
	_edit(count+delta)

func _edit(value: int) -> void:
	_select(value)
	if _listing: adjusted.emit(count)


func _select(value: int) -> void:
	count = clampi(value,1,_limit) if _limit else 0
	if _amount.text != str(count):
		_amount.text = str(count)
		_amount.caret_column = _amount.text.length()
	var focus_less := count >= _limit and (_more.has_focus() or _max.has_focus())
	var focus_more := count == 1 and _less.has_focus()
	_less.disabled = count <= 1
	_more.disabled = count >= _limit
	_max.disabled = _more.disabled
	if focus_less and not _less.disabled: _less.grab_focus()
	if focus_more and not _more.disabled: _more.grab_focus()
