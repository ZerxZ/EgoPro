extends PanelContainer
## 禁限表内独立检视，不经过工坊选卡和历史记录。

signal inspect(code: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Thumbnail := preload("thumbnail.gd")
const Effect := preload("res://generated/egogui/cards/effect_text.gd")

var _thumbnail := Thumbnail.new()
var _effect := Effect.new()
var _reading := ScrollContainer.new()
var _title: Label
var _traits: Label
var _stats: Label
var _code := 0

func setup(words: Dictionary) -> void:
	add_theme_stylebox_override("panel",Ui.pane(18,1.0))
	var body := Skylight.column(self,18)
	var hero := Skylight.row(body,18)
	var art := Ui.button(hero,"BanPreview","")
	art.theme_type_variation = &"WorkshopTile"
	art.accessibility_name = words["workshop.inspect"]
	art.custom_minimum_size = Vector2(122,171)
	art.pressed.connect(func(): inspect.emit(_code))
	art.add_child(_thumbnail)
	_thumbnail.face.thumbnail_caption = false
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var info := Skylight.column(hero,10)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	_title = Skylight.label("",25,Ui.PAPER)
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_traits = Skylight.label("",19,Ui.Palette.glow())
	_stats = Skylight.label("",18,Ui.Palette.gold())
	for line: Label in [_title,_traits,_stats]:
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		line.max_lines_visible = 2
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		info.add_child(line)
	_reading.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(_reading,true)
	body.add_child(_reading)
	_reading.add_child(_effect)
	Ui.button(body,"BanInspect",words["workshop.inspect"],true).pressed.connect(func(): inspect.emit(_code))

func display(words: Dictionary, card: Dictionary) -> void:
	if _code==card.id: return
	_code = card.id
	_thumbnail.setup(card)
	_title.text = card.name
	_traits.text = (card.attribute_text+"  "+card.class_text).strip_edges()
	_traits.add_theme_color_override("font_color",Ui.KIND_COLORS[card.kind])
	_stats.visible = card.kind=="monster"
	_stats.text = card.stats
	_effect.display(card,words,20,true)
	_reading.scroll_vertical = 0
