@tool
extends RefCounted
## 卡位上的数字保持水平。窄屏或远端格子宽度不足时，攻击与守备分两行显示。

const BoardText := preload("res://frontend/duel/duel_board_text.gd")
const MUTED := Color("#aebdd4")
const ATTACK := Color("#fff9e0")
const DEFENSE := Color("#c2ecff")
const UP := Color("#86f7a4")
const DOWN := Color("#ff837e")


static func _color(value: int, base: int, normal: Color) -> Color:
	if value < 0 or base < 0 or value == base:
		return normal
	return UP if value > base else DOWN


static func _measure(font: Font, label: String, px: int) -> float:
	return font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1.0, px).x


static func _number(view: Control, font: Font, label: String, rect: Rect2, px: int, color: Color) -> void:
	var y := rect.get_center().y + (font.get_ascent(px) - font.get_descent(px)) * 0.5
	view.draw_string(font, Vector2(rect.position.x, y), label, HORIZONTAL_ALIGNMENT_CENTER, rect.size.x, px, color)


static func draw_stats(view: Control, rect: Rect2, font: Font, text: BoardText,
		card: Dictionary, defending: bool) -> void:
	var atk := int(card.get("attack", 0))
	var defense := int(card.get("defense", 0))
	var link := (int(card.get("type", 0)) & 0x4000000) != 0
	var atk_label := "?" if atk < 0 else str(atk)
	var def_label := "?" if defense < 0 else str(defense)
	var atk_color := _color(atk, int(card.get("base_attack", atk)), ATTACK) if link or not defending else MUTED
	var def_color := _color(defense, int(card.get("base_defense", defense)), DEFENSE) if defending else MUTED
	if link:
		atk_label = text.format_ui_text("duel.board.attack", {"attack": atk_label})
	var width := rect.size.x - 3.0
	var atk_w := _measure(font, atk_label, 15) + 2.0
	var def_w := _measure(font, def_label, 15) + 2.0
	var pair_w := atk_w + def_w + 10.0
	var stack := not link and pair_w / width > 1.65
	var required := atk_w if link else (maxf(atk_w, def_w) if stack else pair_w)
	var px := clampi(floori(15.0 * width / required), 7, 16)
	if stack:
		px = mini(px, maxi(8, floori(rect.size.y * 0.20)))
	var line_height := font.get_height(px) + 1.0
	var h := line_height * (2 if stack else 1)
	var bar := Rect2(rect.position.x + 1.5, rect.end.y - h - 1.0, width, h)
	view.draw_rect(bar, Color(0.02, 0.05, 0.10, 0.95))
	view.draw_line(Vector2(bar.position.x, bar.end.y), bar.end, def_color if defending else atk_color, 1.4)
	if link:
		_number(view, font, atk_label, bar, px, atk_color)
	elif stack:
		bar.size.y = line_height
		_number(view, font, atk_label, bar, px, atk_color)
		bar.position.y += line_height
		_number(view, font, def_label, bar, px, def_color)
	else:
		var left := (width - 10.0) * atk_w / (atk_w + def_w)
		_number(view, font, atk_label, Rect2(bar.position, Vector2(left, h)), px, atk_color)
		_number(view, font, "/", Rect2(bar.position + Vector2(left, 0.0), Vector2(10.0, h)), px, MUTED)
		_number(view, font, def_label, Rect2(bar.position + Vector2(left + 10.0, 0.0), Vector2(width - left - 10.0, h)), px, def_color)
