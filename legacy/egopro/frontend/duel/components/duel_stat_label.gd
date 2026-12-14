extends RefCounted
## 决斗盘上每格只占自己的列宽，避免数值、箭头、素材数压到相邻怪兽。

const BoardText := preload("res://frontend/duel/duel_board_text.gd")
const PIXEL_SIZE := 0.0044
const NORMAL := Color(0.98, 0.99, 1.0)
const DEFENDING := Color(0.62, 0.90, 1.0)
const BUFF := Color(0.42, 0.98, 0.56)
const DEBUFF := Color(1.0, 0.38, 0.36)


static func _value(current: int, original: int) -> String:
	if current < 0: return "?"
	if original < 0 or current == original: return str(current)
	return str(current) + ("↑" if current > original else "↓")


static func _tint(current: int, original: int, defending: bool) -> Color:
	if current >= 0 and original >= 0 and current != original:
		return BUFF if current > original else DEBUFF
	return DEFENDING if defending else NORMAL


static func apply(label: Label3D, text: BoardText, card: Dictionary, pitch: float,
		is_link: bool, is_defense: bool, opponent: bool) -> void:
	var atk := int(card.get("attack", 0))
	var defense := int(card.get("defense", 0))
	var base_atk := int(card.get("base_attack", atk))
	var base_def := int(card.get("base_defense", defense))
	var defending := is_defense and not is_link
	var key := "duel.board.defense_stats" if defending else "duel.board.attack_stats"
	if is_link: key = "duel.board.attack"
	var values := {"attack": _value(atk, base_atk)}
	if not is_link: values["defense"] = _value(defense, base_def)
	var stats := text.format_ui_text(key, values)
	var count := int(card.get("overlay_count", 0))
	if count > 0: stats += text.format_ui_text("duel.board.attached", {"count": count})
	label.text = stats
	label.position = Vector3(0.0, 0.055, 0.36 if opponent else 0.30)
	label.font_size = 27
	label.outline_size = 10
	var width := label.font.get_string_size(stats, HORIZONTAL_ALIGNMENT_LEFT, -1, label.font_size).x
	label.pixel_size = minf(PIXEL_SIZE, pitch * 0.92 / (width + label.outline_size))
	label.modulate = _tint(defense, base_def, true) if defending else _tint(atk, base_atk, false)
