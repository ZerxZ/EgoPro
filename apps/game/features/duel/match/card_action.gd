extends Button
## 同一张卡的常用行动。不同卡、同种多效果与复杂询问保留完整选择列表。
const UI := preload("chrome.gd")
const TILE := Vector2(96, 95)
const GAP := 6
const ICONS := {
	"summon": preload("res://generated/starcity/art/icons/gem.svg"),
	"spsummon": preload("res://generated/starcity/art/icons/star.svg"),
	"activate": preload("res://generated/starcity/art/icons/zap.svg"),
	"set_monster": preload("res://generated/starcity/art/icons/shield.svg"),
	"set_spell": preload("res://generated/starcity/art/icons/layers.svg"),
	"repos": preload("res://generated/starcity/art/icons/refresh-cw.svg"),
	"attack": preload("res://generated/starcity/art/icons/swords.svg"),
}
var _medal := PanelContainer.new()
var _symbol := TextureRect.new()
var _label := UI.Style.label("", 18, UI.FOREGROUND)
var _ring := UI.Style.panel(UI.INK, 36)
var _pulse: Tween

static func supports(items: Array, decision: RefCounted) -> bool:
	if items.is_empty() or items.size() > 3 or decision.submitted: return false
	if decision.question.get("type","") not in ["select_idle_cmd","select_battle_cmd"]: return false
	var source: Dictionary = items.front()
	if source.zone not in ["Hand", "MonsterZone", "SpellZone"] or source.card.is_empty(): return false
	var seen := {}
	for item in items:
		if item.kind not in ICONS or seen.has(item.kind): return false
		if item.side != source.side or item.zone != source.zone or item.slot != source.slot: return false
		seen[item.kind] = true
	return true

static func extent(count: int) -> Vector2:
	return Vector2((TILE.x + GAP) * count - GAP, TILE.y)

func setup(item: Dictionary, words: Dictionary, action: Callable, pinned: bool) -> void:
	name = ("Act_" if pinned else "Quick_") + str(item.id)
	custom_minimum_size = TILE
	focus_mode = FOCUS_ALL if pinned else FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var label: String = words["play." + item.kind]
	accessibility_name = label + "  " + item.card.get("name", "")
	tooltip_text = item.effect if item.effect else accessibility_name
	for mode in ["normal", "hover", "pressed", "focus"]:
		add_theme_stylebox_override(mode, StyleBoxEmpty.new())
	var stack := UI.Style.column(self, 0)
	stack.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	stack.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	stack.alignment = BoxContainer.ALIGNMENT_CENTER
	_medal.custom_minimum_size = Vector2(64, 64)
	_medal.size_flags_horizontal = SIZE_SHRINK_CENTER
	_ring.set_border_width_all(2)
	_ring.set_content_margin_all(15)
	_ring.shadow_size = 8
	_ring.shadow_offset = Vector2(0, 3)
	_medal.add_theme_stylebox_override("panel", _ring)
	stack.add_child(_medal)
	_symbol.texture = ICONS[item.kind]
	_symbol.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_symbol.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_medal.add_child(_symbol)
	_label.text = label
	_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_label.add_theme_font_override("font", get_tree().root.get_meta("card_heading"))
	_label.add_theme_color_override("font_outline_color", Color("021128"))
	_label.add_theme_constant_override("outline_size", 6)
	_label.clip_text = true
	_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	stack.add_child(_label)
	pressed.connect(action)
	mouse_entered.connect(_entered)
	mouse_exited.connect(_highlight)
	focus_entered.connect(_highlight)
	focus_exited.connect(_highlight)
	_highlight()

func _entered() -> void:
	if focus_mode != FOCUS_NONE: grab_focus()
	else: _highlight()

func _highlight() -> void:
	if not is_inside_tree(): return
	var hot := has_focus() or is_hovered()
	_ring.bg_color = Color("ffce68") if hot else Color("072340fa")
	_ring.border_color = Color("fff3bc") if hot else UI.LIGHT
	_ring.shadow_color = Color("ffbf498c") if hot else Color("041120cf")
	_symbol.self_modulate = UI.INK if hot else UI.LIGHT
	_label.add_theme_color_override("font_color", UI.GOLD if hot else UI.FOREGROUND)
	if get_tree().root.get_meta("reduce_motion", false): return
	if _pulse: _pulse.kill()
	_medal.pivot_offset = _medal.custom_minimum_size * 0.5
	_pulse = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_pulse.tween_property(_medal, "scale", Vector2.ONE * (1.09 if hot else 1.0), 0.09)
