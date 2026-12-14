extends Control
class_name DuelEffectActivateOverlay
## DuelEffectActivateOverlay — Master Duel-style GPU-shader card effect activation showcase.
## Uses duel_effect_activate_bg.gdshader (radial arcane sunburst) + duel_effect_activate_card.gdshader
## (diagonal holographic sheen, pulsing neon rim, and negated crimson fracture).

const BG_SHADER := preload("res://frontend/duel/shaders/duel_effect_activate_bg.gdshader")
const CARD_SHADER := preload("res://frontend/duel/shaders/duel_effect_activate_card.gdshader")

var _active_group: Control = null
var _active_tween: Tween = null


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	z_index = 20


func clear_effect_activation() -> void:
	if _active_tween != null and _active_tween.is_valid():
		_active_tween.kill()
	_active_tween = null
	if is_instance_valid(_active_group):
		_active_group.queue_free()
	_active_group = null


func show_effect_activation(
	card_data: Dictionary,
	side: String,
	chain_index: int,
	effect_hint: String = "",
	mode: String = "activate",
	duration: float = 1.05
) -> void:
	clear_effect_activation()

	var is_self := side == "self"
	var mode_int := 2 if mode == "negated" else (1 if mode == "resolve" else 0)
	var col_primary := Color(1.0, 0.22, 0.28) if mode_int == 2 else (Color(0.24, 0.90, 1.0) if is_self else Color(1.0, 0.36, 0.28))
	var col_accent := Color(1.0, 0.65, 0.42) if mode_int == 2 else (Color(1.0, 0.88, 0.32) if mode_int == 1 else (Color(0.98, 0.84, 0.32) if is_self else Color(1.0, 0.72, 0.26)))

	var vp := get_viewport_rect().size
	if vp.x <= 1.0 or vp.y <= 1.0:
		vp = Vector2(1280.0, 720.0)
	var center := Vector2(vp.x * 0.5, vp.y * (0.455 if is_self else 0.415))

	var group := Control.new()
	group.mouse_filter = Control.MOUSE_FILTER_IGNORE
	group.position = center
	group.pivot_offset = Vector2.ZERO
	group.scale = Vector2(0.74, 0.74)
	group.modulate = Color(1.0, 1.0, 1.0, 0.0)
	add_child(group)
	_active_group = group

	# 1. GPU Shader Radial Starburst & Rotating Arcane Chain Halo Backdrop
	var bg_rect := ColorRect.new()
	bg_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bg_rect.size = Vector2(390.0, 390.0)
	bg_rect.position = Vector2(-195.0, -210.0)
	bg_rect.color = Color.WHITE
	var bg_mat := ShaderMaterial.new()
	bg_mat.shader = BG_SHADER
	bg_mat.set_shader_parameter("color_primary", col_primary)
	bg_mat.set_shader_parameter("color_accent", col_accent)
	bg_mat.set_shader_parameter("progress", 0.0)
	bg_mat.set_shader_parameter("effect_mode", mode_int)
	bg_rect.material = bg_mat
	group.add_child(bg_rect)

	# 2. Activating Card Texture with Holographic Sheen & Glowing Perimeter Shader
	var code := int(card_data.get("code", 0))
	var ctype := int(card_data.get("type", 0))
	var attr := int(card_data.get("attribute", 0))
	var art_path := String(card_data.get("art_path", ""))
	var tex: Texture2D = CardTextureCache.get_card_art(code, art_path, ctype, attr)
	var aspect := float(tex.get_width()) / maxf(1.0, float(tex.get_height())) if tex != null else 0.69

	var card_mat := ShaderMaterial.new()
	card_mat.shader = CARD_SHADER
	card_mat.set_shader_parameter("color_primary", col_primary)
	card_mat.set_shader_parameter("color_accent", col_accent)
	card_mat.set_shader_parameter("progress", 0.0)
	card_mat.set_shader_parameter("effect_mode", mode_int)

	var card_w := 148.0 if aspect < 0.85 else 156.0
	var card_h := 214.0 if aspect < 0.85 else 156.0
	var card_top := -122.0 if aspect < 0.85 else -96.0

	if aspect >= 0.85:
		var frame_panel := Panel.new()
		frame_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
		frame_panel.size = Vector2(card_w + 14.0, card_h + 14.0)
		frame_panel.position = Vector2(-(card_w + 14.0) * 0.5, card_top - 7.0)
		var fstyle := StyleBoxFlat.new()
		fstyle.bg_color = CardTextureCache.get_frame_color(ctype).darkened(0.28)
		fstyle.border_color = col_primary
		fstyle.set_border_width_all(2)
		fstyle.set_corner_radius_all(8)
		frame_panel.add_theme_stylebox_override("panel", fstyle)
		group.add_child(frame_panel)

	var card_rect := TextureRect.new()
	card_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	card_rect.texture = tex
	card_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	card_rect.stretch_mode = TextureRect.STRETCH_SCALE
	card_rect.size = Vector2(card_w, card_h)
	card_rect.position = Vector2(-card_w * 0.5, card_top)
	card_rect.material = card_mat
	group.add_child(card_rect)

	# 3. Master Duel Luminous Circular Chain Badge (top-right corner of the card)
	var badge_sz := 44.0
	var badge := PanelContainer.new()
	badge.mouse_filter = Control.MOUSE_FILTER_IGNORE
	badge.size = Vector2(badge_sz, badge_sz)
	badge.position = Vector2(card_w * 0.5 - 16.0, card_top - 14.0)
	var bstyle := StyleBoxFlat.new()
	bstyle.bg_color = Color(0.05, 0.11, 0.20, 0.94) if mode_int != 2 else Color(0.24, 0.05, 0.08, 0.96)
	bstyle.border_color = col_accent if mode_int == 1 else col_primary
	bstyle.set_border_width_all(3)
	bstyle.set_corner_radius_all(22)
	bstyle.shadow_color = Color(col_primary.r, col_primary.g, col_primary.b, 0.65)
	bstyle.shadow_size = 10
	badge.add_theme_stylebox_override("panel", bstyle)

	var badge_lbl := Label.new()
	badge_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	badge_lbl.text = "✖" if mode_int == 2 else str(maxi(1, chain_index))
	badge_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	badge_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	badge_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	badge_lbl.add_theme_font_size_override("font_size", 22)
	badge_lbl.add_theme_color_override("font_color", Color(1.0, 0.94, 0.68) if mode_int == 1 else Color.WHITE)
	badge.add_child(badge_lbl)
	group.add_child(badge)

	# 4. Crisp Effect Caption Bar beneath the activating card
	var caption := PanelContainer.new()
	caption.mouse_filter = Control.MOUSE_FILTER_IGNORE
	caption.custom_minimum_size = Vector2(268.0, 0.0)
	caption.size = Vector2(268.0, 56.0)
	caption.position = Vector2(-134.0, card_top + card_h + 10.0)
	var cstyle := StyleBoxFlat.new()
	cstyle.bg_color = Color(0.04, 0.07, 0.14, 0.90)
	cstyle.border_color = col_accent if mode_int == 1 else col_primary
	cstyle.set_border_width_all(2)
	cstyle.set_corner_radius_all(8)
	cstyle.content_margin_left = 12.0
	cstyle.content_margin_right = 12.0
	cstyle.content_margin_top = 6.0
	cstyle.content_margin_bottom = 6.0
	caption.add_theme_stylebox_override("panel", cstyle)

	var vbox := VBoxContainer.new()
	vbox.mouse_filter = Control.MOUSE_FILTER_IGNORE
	vbox.add_theme_constant_override("separation", 2)
	caption.add_child(vbox)

	var tag_lbl := Label.new()
	tag_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	tag_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tag_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	tag_lbl.add_theme_font_size_override("font_size", 12)
	var mode_tag: String = BackendBridge.ui_text("duel.effect.negated") if mode_int == 2 else (BackendBridge.ui_text("duel.effect.resolved") if mode_int == 1 else BackendBridge.ui_text("duel.effect.activated"))
	tag_lbl.text = BackendBridge.format_ui_text("duel.effect.chain", {"mode": mode_tag, "index": maxi(1, chain_index)})
	tag_lbl.add_theme_color_override("font_color", col_accent if mode_int == 1 else col_primary)
	vbox.add_child(tag_lbl)

	var name_lbl := Label.new()
	name_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	name_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_lbl.clip_text = true
	name_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	name_lbl.add_theme_font_size_override("font_size", 15)
	name_lbl.text = String(card_data.get("name", BackendBridge.ui_text("duel.effect.title")))
	name_lbl.add_theme_color_override("font_color", Color.WHITE)
	vbox.add_child(name_lbl)

	if effect_hint != "":
		var hint_lbl := Label.new()
		hint_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
		hint_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		hint_lbl.clip_text = true
		hint_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(false))
		hint_lbl.add_theme_font_size_override("font_size", 11)
		hint_lbl.text = effect_hint
		hint_lbl.add_theme_color_override("font_color", Color(0.84, 0.92, 1.0, 0.92))
		vbox.add_child(hint_lbl)

	group.add_child(caption)

	# 5. Drive both GPU shaders & pop-in / slide-out motion smoothly
	var dur := clampf(duration, 0.55, 1.80)
	var tw := create_tween()
	_active_tween = tw
	tw.set_parallel(true)
	tw.tween_method(func(v: float) -> void:
		bg_mat.set_shader_parameter("progress", v)
		card_mat.set_shader_parameter("progress", v)
	, 0.0, 1.0, dur)
	tw.tween_property(group, "scale", Vector2(1.04, 1.04), 0.16).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(group, "modulate:a", 1.0, 0.12)
	tw.tween_property(group, "position:y", center.y - 12.0, dur).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
	tw.tween_property(group, "modulate:a", 0.0, 0.24).set_delay(dur - 0.24)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(group):
			group.queue_free()
		if _active_group == group:
			_active_group = null
	)
