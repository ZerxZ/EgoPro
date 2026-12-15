extends VBoxContainer
## 阅读区里的图鉴抬头。只消费当前公开快照，攻守取印刷字段，不拆分本地化文案。

const Style := preload("../skin.gd")
const Sheet := preload("card_sheet.gd")
const Badges := preload("badge_atlas.gd")
const IVORY := Color("fbf8ef")
const AQUA := Color("66e4ff")
const GOLD := Color("ffce68")


static func accent(card: Dictionary) -> Color:
	var color: Color = Sheet.PALETTE.get(card.frame, AQUA)
	return color.lightened(0.58 if card.frame in ["rank","link"] else 0.25)


func display(card: Dictionary) -> void:
	add_theme_constant_override("separation", 12)
	var title := _label(self, card.name, 40, IVORY, "card_heading")
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	title.add_theme_constant_override("line_spacing", 2)

	var traits := Style.row(self, 12)
	var attribute: String = card.get("attribute_text", "")
	if attribute:
		var key := str(card.frame) if card.frame in ["spell", "trap"] else str(card.get("attribute", 0))
		_badge(traits, key, attribute)
	var kind := _label(traits, card.get("class_text", ""), 23, accent(card), "card_print")
	kind.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.fill(kind)
	if card.frame not in ["spell", "trap"]:
		_figures(card)


func _figures(card: Dictionary) -> void:
	var stats := Style.row(self, 24)
	if card.frame != "link" and card.get("level", 0) > 0:
		var stars := Style.row(stats, 12)
		Style.fill(stars)
		_badge(stars, "rank" if card.frame == "rank" else "level")
		_label(stars, card.level_text, 23, IVORY, "card_print")
		_separator(stats)
	_metric(stats, "ATK", card.atk, GOLD)
	_separator(stats)
	if card.frame == "link":
		_metric(stats, "LINK", card.level, GOLD)
	else:
		_metric(stats, "DEF", card.def, GOLD)


func _separator(row: HBoxContainer) -> void:
	var line := ColorRect.new()
	line.mouse_filter = MOUSE_FILTER_IGNORE
	line.custom_minimum_size = Vector2(1, 28)
	line.size_flags_vertical = SIZE_SHRINK_CENTER
	line.color = Color("608ba4")
	row.add_child(line)


func _metric(parent: Control, key: String, value: int, color: Color) -> void:
	var cell := Style.row(parent, 14)
	Style.fill(cell)
	_label(cell, key, 22, color, "card_emphasis")
	_label(cell, str(value) if value >= 0 else "?", 32, IVORY, "card_emphasis")


func _badge(parent: Control, key: String, caption := "") -> void:
	var badge := Control.new()
	badge.mouse_filter = MOUSE_FILTER_IGNORE
	badge.custom_minimum_size = Vector2(38, 38)
	badge.size_flags_vertical = SIZE_SHRINK_CENTER
	badge.draw.connect(func(): Badges.stamp(badge, badge.size * 0.5, 19.0, key))
	parent.add_child(badge)
	if not caption: return
	var mark := _label(badge, caption, 22, Color.WHITE, "card_heading")
	mark.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mark.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	mark.add_theme_constant_override("outline_size", 4)
	mark.add_theme_color_override("font_outline_color", Color("07182b"))


func _label(parent: Control, caption: String, pixels: int, ink: Color, font := "card_body") -> Label:
	var line := Style.label(caption, pixels, ink)
	var root := get_tree().root
	if root.has_meta(font): line.add_theme_font_override("font", root.get_meta(font))
	parent.add_child(line)
	return line
