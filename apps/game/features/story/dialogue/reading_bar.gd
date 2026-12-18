extends Control

const Palette := preload("res://generated/egogui/palette.gd")
## 台词排印与留白。全屏点击只转交原有确认键，最终去向须点明示按钮。
const Style := preload("res://generated/egogui/skin.gd")
const Actions := preload("reading_actions.gd")
const IDLE := -2
const MOUSE := -1

var body: Label
var advance: Button
var alternative := HBoxContainer.new()
var _footer := BoxContainer.new()
var _pointer := IDLE
var _start := Vector2.ZERO
var _wash := TextureRect.new()
var _column: VBoxContainer
var _final := false

func setup(speaker: String, caption: String, final: bool, status := "", warning := false) -> void:
	_final = final
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_wash)
	_wash.mouse_filter = MOUSE_FILTER_IGNORE
	_wash.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_wash.texture = _ramp(true, PackedFloat32Array([0,.15,.34,.55,.88,1]),
		PackedColorArray([Color(Palette.deep(),0),Color(Palette.deep(),0.23),Color(Palette.night(),0.74),
			Color(Palette.night(),0.84),Color(Palette.night(),0.88),Color(Palette.night(),0.94)]))
	_column = Style.column(self,10)
	_column.mouse_filter = MOUSE_FILTER_IGNORE
	_byline(speaker,status,warning)
	var rule := TextureRect.new()
	rule.mouse_filter = MOUSE_FILTER_IGNORE
	rule.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	rule.custom_minimum_size.y = 2
	rule.texture = _ramp(false,PackedFloat32Array([0,.065,.066,.88,1]),
		PackedColorArray([Palette.glow(),Palette.glow(),Color("c4e3fa66"),Color("c4e3fa5c"),Color("c4e3fa00")]))
	_column.add_child(rule)
	body = Style.label("",32,Color.WHITE)
	body.name = "Speech"
	body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.vertical_alignment = VERTICAL_ALIGNMENT_TOP
	body.add_theme_constant_override("line_spacing",5)
	body.add_theme_color_override("font_shadow_color",Color("02091994"))
	_column.add_child(body)
	_footer.mouse_filter = MOUSE_FILTER_IGNORE
	_footer.add_theme_constant_override("separation",10)
	_column.add_child(_footer)
	alternative.name = "Alternative"
	alternative.mouse_filter = MOUSE_FILTER_IGNORE
	alternative.add_theme_constant_override("separation",12)
	Style.fill(alternative)
	_footer.add_child(alternative)
	advance = Style.button(caption,true)
	advance.name = "Advance"
	advance.size_flags_horizontal = SIZE_SHRINK_END
	_footer.add_child(advance)
	if final: Actions.decorate(advance,Actions.Arrow,true)
	else: Actions.arrow_only(advance)
	_column.minimum_size_changed.connect(arrange)
	resized.connect(arrange)
	visibility_changed.connect(_clear_pointer)
	get_window().focus_exited.connect(_clear_pointer)
	arrange()

func _byline(title: String, status: String, warning: bool) -> void:
	var head := Style.row(_column,17)
	head.mouse_filter = MOUSE_FILTER_IGNORE
	head.alignment = BoxContainer.ALIGNMENT_BEGIN
	var speaker := Style.label(title,39,Color.WHITE)
	speaker.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	speaker.add_theme_color_override("font_shadow_color",Color("02162d9c"))
	head.add_child(speaker)
	if status:
		head.add_child(Style.label(status,19,Palette.gold() if warning else Palette.glow()))

func add_postscript(note: Control) -> void:
	_column.add_child(note)
	_column.move_child(note,_footer.get_index())

func arrange() -> void:
	if not body or size.x<=0 or size.y<=0: return
	var wide := size.x*1.05>=size.y
	body.custom_minimum_size.y = 101 if wide else 182
	var width := minf(1410.0,size.x*.76) if wide else size.x-94
	_footer.vertical = alternative.get_combined_minimum_size().x + advance.get_combined_minimum_size().x + 12 > width
	_column.size = Vector2(width,_column.get_combined_minimum_size().y)
	var margin := 21 if wide else 46
	_column.position = Vector2((size.x-width)*.5,size.y-_column.size.y-margin)
	var feather := 139.0 if wide else 217.0
	_wash.position = Vector2(0,top()-feather)
	_wash.size = Vector2(size.x,size.y-_wash.position.y)

func top() -> float:
	return _column.position.y

static func _ramp(vertical: bool, stops: PackedFloat32Array, colors: PackedColorArray) -> GradientTexture2D:
	var texture := GradientTexture2D.new()
	texture.gradient = Gradient.new()
	texture.gradient.offsets = stops
	texture.gradient.colors = colors
	texture.width = 4 if vertical else 512
	texture.height = 512 if vertical else 4
	texture.fill_to = Vector2.DOWN if vertical else Vector2.RIGHT
	return texture

func _clear_pointer() -> void:
	_pointer = IDLE

func _gui_input(event: InputEvent) -> void:
	if _final: return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if event is InputEventScreenDrag and event.index!=_pointer: return
		if _pointer!=IDLE and _start.distance_to(event.position)>22: _clear_pointer()
		return
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else MOUSE
		if event.pressed and _pointer==IDLE:
			_pointer = pointer
			_start = event.position
		elif not event.pressed and pointer==_pointer:
			_clear_pointer()
			if not event.canceled and _start.distance_to(event.position)<=22:
				advance.pressed.emit()
		accept_event()
