extends PanelContainer

## 只做地点预览。人、时间和是否改期均来自同一份世界投影。
signal preview(place: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const PortraitCard := preload("outings_portrait.gd")
const EYE := preload("res://generated/starcity/art/icons/eye.svg")

var _words: Dictionary
var _place := ""
var _scroll := ScrollContainer.new()
var _poster := PanelContainer.new()
var _picture := TextureRect.new()
var _preview := Skylight.button("",true)
var _people := HFlowContainer.new()
var _summary := BoxContainer.new()
var _title := Skylight.label("",32,Color.WHITE)
var _when := Skylight.label("",23,Palette.glow())
var _badge := Skylight.label("",18,Palette.ink())
var _hint := Skylight.label("",22,Palette.ink())
var _status := Skylight.label("",18,Palette.muted())

func setup(words: Dictionary) -> void:
	_words = words
	add_theme_stylebox_override("panel",Skylight.panel(Palette.paper().lerp(Palette.ink(),0.05),10))
	var column := Skylight.column(Skylight.pad(self,15,14),14)
	_scroll.name = "OutingsDetailScroll"
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.scroll_deadzone = 14
	Skylight.fill(_scroll,true)
	column.add_child(_scroll)
	var content := Skylight.column(_scroll,18)
	Skylight.fill(content)
	Skylight.fill(content,true)
	_build_poster(content)
	_summary.add_theme_constant_override("separation",24)
	content.add_child(_summary)
	_people.name = "OutingPeople"
	_people.add_theme_constant_override("h_separation",12)
	_people.add_theme_constant_override("v_separation",12)
	_summary.add_child(_people)
	var notes := Skylight.column(_summary,10)
	Skylight.fill(notes)
	notes.alignment = BoxContainer.ALIGNMENT_CENTER
	for line in [_hint,_status]:
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		notes.add_child(line)
	var bar := Skylight.row(column,14)
	var hint := Skylight.label(_words["outings.preview_hint"],18,Palette.muted())
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(hint)
	bar.add_child(hint)
	_preview.name = "PreviewOuting"
	_preview.custom_minimum_size = Vector2(188,58)
	_preview.add_theme_font_size_override("font_size",22)
	Skylight.line_icon(_preview,EYE,22)
	_preview.pressed.connect(func(): preview.emit(_place))
	bar.add_child(_preview)

func _build_poster(content: VBoxContainer) -> void:
	_poster.name = "OutingBanner"
	_poster.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),6))
	Skylight.fill(_poster,true)
	content.add_child(_poster)
	_picture.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_picture.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_poster.add_child(_picture)
	var shade := TextureRect.new()
	var ramp := GradientTexture2D.new()
	ramp.fill_to = Vector2.DOWN
	ramp.gradient = Gradient.new()
	ramp.gradient.offsets = PackedFloat32Array([0.0,0.36,0.83,1.0])
	ramp.gradient.colors = PackedColorArray([Color(Palette.night(),0.12),Color(Palette.night(),0.04),
			Color(Palette.night(),0.81),Palette.night()])
	shade.texture = ramp
	shade.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_poster.add_child(shade)
	var stack := Skylight.column(Skylight.pad(_poster,20,16),4)
	_badge.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	stack.add_child(_badge)
	stack.add_spacer(false)
	_title.name = "OutingTitle"
	for label in [_title,_when]:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		stack.add_child(label)
	_poster.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED

func show_outing(item: Dictionary) -> void:
	_place = item.place
	_picture.texture = _texture(item.background)
	_title.text = item.title
	_when.text = _words["outings.when_line"].format(item)
	_badge.text = _words["outings.badge_now" if item.now else ("outings.badge_delayed" if item.delayed else "outings.badge_planned")]
	_badge.add_theme_color_override("font_color",Palette.on_gold() if item.now else Palette.on_primary())
	var style := Skylight.panel(Palette.gold() if item.now else Palette.primary(),4)
	style.set_content_margin_all(7)
	_badge.add_theme_stylebox_override("normal",style)
	_hint.text = _words.get("out_event."+item.id+".hint",item.title)
	_status.text = _words["outings.now_note" if item.now else ("outings.delayed_note" if item.delayed else "outings.planned_note")]
	for child in _people.get_children():
		_people.remove_child(child)
		child.queue_free()
	for person: Dictionary in item.people:
		var card := PortraitCard.new()
		_people.add_child(card)
		card.setup(person.name,_texture(person.portrait),item.now)
	_preview.text = _words["outings.preview_here" if item.here else "outings.preview"].format({"place":item.place_name})
	_scroll.scroll_vertical = 0

func set_compact(compact: bool) -> void:
	_poster.custom_minimum_size.y = 204 if compact else 262
	_summary.vertical = compact
	_people.custom_minimum_size.x = 280

func preview_button() -> Button:
	return _preview

static func _texture(path: String) -> Texture2D:
	return load(path) if path and ResourceLoader.exists(path) else null
