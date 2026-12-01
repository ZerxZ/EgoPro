extends RefCounted
class_name DuelUiFactory
## DuelUiFactory — 现代竞技卡牌 HUD 视觉组件与自定义矢量绘制工厂（100% 原创程序化样式，零第三方素材）

const COL_BG_DARK := Color(0.035, 0.048, 0.078, 0.90)
const COL_BG_MODAL := Color(0.032, 0.052, 0.082, 0.95)
const COL_CYAN := Color(0.18, 0.68, 0.98, 1.0)
const COL_CRIMSON := Color(0.92, 0.24, 0.30, 1.0)
const COL_LIME := Color(0.76, 0.98, 0.16, 1.0)
const COL_GOLD := Color(0.94, 0.78, 0.36, 1.0)
const COL_SILVER := Color(0.78, 0.84, 0.92, 0.85)


# ==================== 1. 通用高质感面板与按钮 StyleBox ====================

static func make_glass_panel(
	bg_col: Color = COL_BG_DARK,
	border_col: Color = Color(0.42, 0.62, 0.86, 0.65),
	radius: int = 6,
	border_w: int = 1,
	pad_h: int = 12,
	pad_v: int = 8
) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = bg_col
	sb.border_color = border_col
	sb.set_border_width_all(border_w)
	sb.set_corner_radius_all(radius)
	sb.content_margin_left = float(pad_h)
	sb.content_margin_right = float(pad_h)
	sb.content_margin_top = float(pad_v)
	sb.content_margin_bottom = float(pad_v)
	sb.shadow_color = Color(0.0, 0.0, 0.0, 0.52)
	sb.shadow_size = 10
	sb.shadow_offset = Vector2(0, 3)
	return sb


static func make_lp_banner_style(is_self: bool) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.03, 0.04, 0.07, 0.88)
	sb.border_color = Color(0.62, 0.70, 0.82, 0.65)
	sb.border_width_top = 2
	sb.border_width_bottom = 2
	sb.border_width_left = 2 if not is_self else 0
	sb.border_width_right = 2 if is_self else 0
	sb.corner_radius_top_right = 8 if is_self else 2
	sb.corner_radius_bottom_right = 8 if is_self else 2
	sb.corner_radius_top_left = 2 if is_self else 8
	sb.corner_radius_bottom_left = 2 if is_self else 8
	sb.skew = Vector2(-0.18 if is_self else 0.18, 0.0)
	sb.content_margin_left = 18.0
	sb.content_margin_right = 18.0
	sb.content_margin_top = 6.0
	sb.content_margin_bottom = 6.0
	sb.shadow_color = Color(0.0, 0.0, 0.0, 0.55)
	sb.shadow_size = 8
	return sb


static func style_button(
	btn: Button,
	accent: Color = COL_CYAN,
	dark_bg: Color = Color(0.05, 0.08, 0.14, 0.94),
	radius: int = 6
) -> void:
	var normal := StyleBoxFlat.new()
	normal.bg_color = dark_bg
	normal.border_color = accent.darkened(0.15)
	normal.set_border_width_all(1)
	normal.set_corner_radius_all(radius)
	normal.content_margin_left = 14.0
	normal.content_margin_right = 14.0
	normal.content_margin_top = 6.0
	normal.content_margin_bottom = 6.0

	var hover := normal.duplicate() as StyleBoxFlat
	hover.bg_color = dark_bg.lightened(0.14)
	hover.border_color = accent.lightened(0.30)
	hover.set_border_width_all(2)
	hover.shadow_color = Color(accent.r, accent.g, accent.b, 0.35)
	hover.shadow_size = 7

	var pressed := normal.duplicate() as StyleBoxFlat
	pressed.bg_color = accent.darkened(0.48)
	pressed.border_color = accent.lightened(0.45)

	var disabled := normal.duplicate() as StyleBoxFlat
	disabled.bg_color = Color(0.06, 0.07, 0.10, 0.52)
	disabled.border_color = Color(0.26, 0.28, 0.34, 0.42)

	btn.add_theme_stylebox_override("normal", normal)
	btn.add_theme_stylebox_override("hover", hover)
	btn.add_theme_stylebox_override("pressed", pressed)
	btn.add_theme_stylebox_override("disabled", disabled)
	btn.add_theme_stylebox_override("focus", hover)
	btn.add_theme_color_override("font_color", Color(0.95, 0.97, 1.0))
	btn.add_theme_color_override("font_hover_color", Color(1.0, 0.98, 0.86))
	btn.add_theme_color_override("font_disabled_color", Color(0.46, 0.50, 0.58))
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND


static func style_cancel_bevel_button(btn: Button) -> void:
	var normal := StyleBoxFlat.new()
	normal.bg_color = Color(0.02, 0.03, 0.05, 0.96)
	normal.border_color = Color(0.78, 0.86, 0.94, 0.85)
	normal.set_border_width_all(1)
	normal.border_width_left = 4
	normal.set_corner_radius_all(4)
	normal.skew = Vector2(-0.14, 0.0)
	normal.content_margin_left = 28.0
	normal.content_margin_right = 28.0
	normal.content_margin_top = 8.0
	normal.content_margin_bottom = 8.0

	var hover := normal.duplicate() as StyleBoxFlat
	hover.bg_color = Color(0.08, 0.12, 0.18, 0.98)
	hover.border_color = COL_LIME
	hover.shadow_color = Color(COL_LIME.r, COL_LIME.g, COL_LIME.b, 0.32)
	hover.shadow_size = 8

	var pressed := hover.duplicate() as StyleBoxFlat
	pressed.bg_color = Color(0.14, 0.20, 0.12, 0.98)

	btn.add_theme_stylebox_override("normal", normal)
	btn.add_theme_stylebox_override("hover", hover)
	btn.add_theme_stylebox_override("pressed", pressed)
	btn.add_theme_stylebox_override("focus", hover)
	btn.add_theme_color_override("font_color", Color(0.96, 0.98, 1.0))
	btn.add_theme_color_override("font_hover_color", COL_LIME)
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND


static func style_round_icon_button(
	btn: Button,
	diameter: float = 52.0,
	ring_col: Color = COL_CYAN,
	bg_col: Color = Color(0.03, 0.08, 0.16, 0.92)
) -> void:
	btn.custom_minimum_size = Vector2(diameter, diameter)
	var r := int(diameter * 0.5)

	var normal := StyleBoxFlat.new()
	normal.bg_color = bg_col
	normal.border_color = ring_col
	normal.set_border_width_all(2)
	normal.set_corner_radius_all(r)
	normal.shadow_color = Color(0.0, 0.0, 0.0, 0.55)
	normal.shadow_size = 6
	normal.shadow_offset = Vector2(0, 2)

	var hover := normal.duplicate() as StyleBoxFlat
	hover.bg_color = bg_col.lightened(0.16)
	hover.border_color = ring_col.lightened(0.35)
	hover.set_border_width_all(3)
	hover.shadow_color = Color(ring_col.r, ring_col.g, ring_col.b, 0.45)
	hover.shadow_size = 9

	var pressed := normal.duplicate() as StyleBoxFlat
	pressed.bg_color = ring_col.darkened(0.45)
	pressed.border_color = Color.WHITE

	btn.add_theme_stylebox_override("normal", normal)
	btn.add_theme_stylebox_override("hover", hover)
	btn.add_theme_stylebox_override("pressed", pressed)
	btn.add_theme_stylebox_override("focus", hover)
	btn.add_theme_color_override("font_color", Color(0.86, 0.96, 1.0))
	btn.add_theme_color_override("font_hover_color", Color.WHITE)
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND


# ==================== 2. 六边形决斗者头像徽章 ====================

class HexAvatarBadge extends Control:
	var is_self: bool = true
	var accent_color: Color = COL_CYAN

	func _init(p_is_self: bool = true) -> void:
		is_self = p_is_self
		accent_color = COL_CYAN if p_is_self else COL_CRIMSON
		custom_minimum_size = Vector2(74, 74)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _draw() -> void:
		var c := size * 0.5
		var r := minf(size.x, size.y) * 0.46
		var outer := PackedVector2Array()
		var inner := PackedVector2Array()
		for i in range(6):
			var ang := deg_to_rad(float(i) * 60.0 - 30.0)
			var dir := Vector2(cos(ang), sin(ang))
			outer.append(c + dir * r)
			inner.append(c + dir * (r - 4.0))

		draw_colored_polygon(outer, Color(0.68, 0.74, 0.84, 0.92))
		draw_colored_polygon(inner, Color(0.06, 0.09, 0.15, 0.98))

		# 内部抽象几何决斗者剪影（100% 原创矢量剪影）
		var sil_col := accent_color.lightened(0.18)
		var shoulder := PackedVector2Array([
			c + Vector2(-r * 0.52, r * 0.52),
			c + Vector2(-r * 0.30, r * 0.08),
			c + Vector2(r * 0.30, r * 0.08),
			c + Vector2(r * 0.52, r * 0.52),
		])
		draw_colored_polygon(shoulder, sil_col.darkened(0.35))
		draw_circle(c + Vector2(0, -r * 0.18), r * 0.25, sil_col)
		# 帽檐折线高光
		draw_line(c + Vector2(-r * 0.28, -r * 0.22), c + Vector2(r * 0.34, -r * 0.16), Color.WHITE, 2.2, true)

		# 六边形发光内圈
		var loop_pts := inner.duplicate()
		loop_pts.append(inner[0])
		draw_polyline(loop_pts, accent_color, 2.0, true)


# ==================== 3. 中右部圆形 Turn / Phase 晶球按钮 ====================

class PhaseOrbButton extends BaseButton:
	var turn_number: int = 1
	var phase_code: String = "Main1"
	var is_self_turn: bool = true
	var has_phase_actions: bool = false
	var _pulse_t: float = 0.0
	var _font: Font

	func _init() -> void:
		custom_minimum_size = Vector2(112, 112)
		mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		_font = ThemeDB.fallback_font

	func set_orb_state(p_turn: int, p_phase: String, p_is_self: bool, p_can_switch: bool) -> void:
		turn_number = maxi(1, p_turn)
		phase_code = p_phase
		is_self_turn = p_is_self
		has_phase_actions = p_can_switch
		queue_redraw()

	func _process(delta: float) -> void:
		_pulse_t += delta * 2.8
		if has_phase_actions or is_hovered():
			queue_redraw()

	func _draw() -> void:
		var c := size * 0.5
		var r := minf(size.x, size.y) * 0.46
		var hovered := is_hovered()
		var team_col := Color(0.14, 0.62, 0.98) if is_self_turn else Color(0.92, 0.24, 0.32)
		var rim_gold := Color(0.86, 0.72, 0.32)

		# 阴影与外发光
		draw_circle(c + Vector2(0, 3), r + 3.0, Color(0, 0, 0, 0.52))
		if has_phase_actions or hovered:
			var glow_a := 0.28 + 0.16 * sin(_pulse_t)
			var glow_col := COL_CYAN if is_self_turn else COL_CRIMSON
			if hovered:
				glow_col = COL_LIME
				glow_a = 0.45
			draw_circle(c, r + 6.0, Color(glow_col.r, glow_col.g, glow_col.b, glow_a))

		# 鎏金金属外圈 + 亮青/绯红能量环 + 深海蓝球芯
		draw_circle(c, r, rim_gold)
		draw_circle(c, r - 4.0, team_col.lightened(0.22 if hovered else 0.0))
		draw_circle(c, r - 8.0, Color(0.03, 0.14, 0.30, 0.97) if is_self_turn else Color(0.24, 0.05, 0.09, 0.97))
		# 球面高光弧
		draw_arc(c, r - 6.0, deg_to_rad(-145.0), deg_to_rad(-35.0), 28, Color(0.75, 0.95, 1.0, 0.65), 2.5, true)
		draw_arc(c, r - 11.0, 0.0, TAU, 40, Color(rim_gold.r, rim_gold.g, rim_gold.b, 0.55), 1.4, true)

		# 文字：Turn X + Phase
		var turn_str := "Turn %d" % turn_number
		draw_string(
			_font,
			Vector2(0.0, c.y - 8.0),
			turn_str,
			HORIZONTAL_ALIGNMENT_CENTER,
			size.x,
			15,
			Color(0.84, 0.94, 1.0, 0.95)
		)
		draw_string(
			_font,
			Vector2(0.0, c.y + 15.0),
			phase_code,
			HORIZONTAL_ALIGNMENT_CENTER,
			size.x,
			20,
			Color(1.0, 0.99, 0.92, 1.0)
		)


# ==================== 4. 阶段跳转模态窗中的圆形阶段节点 (Screenshot 2) ====================

class PhaseNodeButton extends BaseButton:
	## state_mode: 0 = 不可选/已过(灰暗), 1 = 当前所处阶段(荧光黄绿高亮), 2 = 可前往目标阶段(纯白高亮可点)
	var phase_id: String = "Main1"
	var state_mode: int = 0
	var _font: Font

	func _init(p_phase_id: String = "Main1") -> void:
		phase_id = p_phase_id
		custom_minimum_size = Vector2(112, 112)
		_font = ThemeDB.fallback_font

	func set_phase_state(p_mode: int) -> void:
		state_mode = p_mode
		disabled = (p_mode != 2)
		mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if p_mode == 2 else Control.CURSOR_ARROW
		queue_redraw()

	func _draw() -> void:
		var c := size * 0.5
		var r := minf(size.x, size.y) * 0.45
		var hovered := is_hovered() and state_mode == 2

		var bg_col := Color(0.09, 0.13, 0.18, 0.68)
		var ring_col := Color(0.36, 0.42, 0.50, 0.58)
		var icon_col := Color(0.42, 0.48, 0.56, 0.62)
		var ring_w := 2.0

		if state_mode == 1:
			bg_col = Color(0.06, 0.13, 0.08, 0.92)
			ring_col = COL_LIME
			icon_col = COL_LIME
			ring_w = 3.6
			draw_circle(c, r + 5.0, Color(COL_LIME.r, COL_LIME.g, COL_LIME.b, 0.22))
		elif state_mode == 2:
			bg_col = Color(0.12, 0.18, 0.26, 0.95) if hovered else Color(0.08, 0.12, 0.18, 0.88)
			ring_col = COL_LIME if hovered else Color(0.95, 0.98, 1.0, 0.96)
			icon_col = COL_LIME if hovered else Color(0.96, 0.98, 1.0, 0.98)
			ring_w = 3.2
			if hovered:
				draw_circle(c, r + 5.0, Color(COL_LIME.r, COL_LIME.g, COL_LIME.b, 0.26))

		draw_circle(c, r, bg_col)
		draw_arc(c, r, 0.0, TAU, 48, ring_col, ring_w, true)
		draw_arc(c, r - 5.0, 0.0, TAU, 48, Color(ring_col.r, ring_col.g, ring_col.b, 0.28), 1.2, true)

		# 绘制每个阶段专属几何矢量图标（对应 Screenshot 2 的 6 个图标语义）
		var ic := c + Vector2(0, -11)
		match phase_id:
			"Draw":
				# 卡堆 + 向下抽卡箭头
				draw_rect(Rect2(ic + Vector2(-12, -13), Vector2(24, 15)), icon_col, false, 2.2)
				draw_line(ic + Vector2(0, -4), ic + Vector2(0, 12), icon_col, 2.6, true)
				draw_line(ic + Vector2(-6, 6), ic + Vector2(0, 12), icon_col, 2.6, true)
				draw_line(ic + Vector2(6, 6), ic + Vector2(0, 12), icon_col, 2.6, true)
			"Standby":
				# 准备框 + 向右步进箭头
				draw_rect(Rect2(ic + Vector2(-13, -12), Vector2(22, 24)), icon_col, false, 2.2)
				draw_line(ic + Vector2(-6, 0), ic + Vector2(12, 0), icon_col, 2.6, true)
				draw_line(ic + Vector2(6, -6), ic + Vector2(12, 0), icon_col, 2.6, true)
				draw_line(ic + Vector2(6, 6), ic + Vector2(12, 0), icon_col, 2.6, true)
			"Main1", "Main2":
				# 双扇牌图标 + 数字 1 / 2
				draw_rect(Rect2(ic + Vector2(-13, -13), Vector2(16, 22)), icon_col, false, 2.0)
				draw_rect(Rect2(ic + Vector2(-3, -11), Vector2(16, 22)), bg_col, true)
				draw_rect(Rect2(ic + Vector2(-3, -11), Vector2(16, 22)), icon_col, false, 2.2)
				var num_txt := "1" if phase_id == "Main1" else "2"
				draw_string(_font, Vector2(ic.x - 10, ic.y + 6), num_txt, HORIZONTAL_ALIGNMENT_CENTER, 28.0, 14, icon_col)
			"Battle":
				# 双剑交叉图标
				draw_line(ic + Vector2(-12, 11), ic + Vector2(12, -11), icon_col, 2.8, true)
				draw_line(ic + Vector2(-12, -11), ic + Vector2(12, 11), icon_col, 2.8, true)
				draw_line(ic + Vector2(-10, 4), ic + Vector2(-4, 10), icon_col, 2.4, true)
				draw_line(ic + Vector2(4, 10), ic + Vector2(10, 4), icon_col, 2.4, true)
			"End":
				# 门框退出图标
				draw_polyline(PackedVector2Array([
					ic + Vector2(4, -12),
					ic + Vector2(-12, -12),
					ic + Vector2(-12, 12),
					ic + Vector2(4, 12),
				]), icon_col, 2.2, true)
				draw_line(ic + Vector2(-4, 0), ic + Vector2(14, 0), icon_col, 2.6, true)
				draw_line(ic + Vector2(8, -6), ic + Vector2(14, 0), icon_col, 2.6, true)
				draw_line(ic + Vector2(8, 6), ic + Vector2(14, 0), icon_col, 2.6, true)

		draw_string(
			_font,
			Vector2(0.0, c.y + 26.0),
			phase_id,
			HORIZONTAL_ALIGNMENT_CENTER,
			size.x,
			16,
			icon_col
		)


# ==================== 5. 右侧抽屉结构化卡片战报条目 (Screenshot 3) ====================

static func create_log_entry_row(
	side: String,
	card_title: String,
	action_summary: String,
	card_tex: Texture2D,
	zone_tag: String,
	on_click_inspect: Callable
) -> PanelContainer:
	var row := PanelContainer.new()
	row.custom_minimum_size = Vector2(268, 72)
	row.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND

	var stripe_col := COL_CYAN
	if side == "oppo" or side == "opponent":
		stripe_col = COL_CRIMSON
	elif side == "era":
		stripe_col = Color(0.95, 0.45, 0.72)

	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.04, 0.06, 0.10, 0.88)
	sb.border_color = stripe_col
	sb.border_width_left = 5
	sb.border_width_bottom = 1
	sb.content_margin_left = 10.0
	sb.content_margin_right = 8.0
	sb.content_margin_top = 6.0
	sb.content_margin_bottom = 6.0
	row.add_theme_stylebox_override("panel", sb)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 4)
	row.add_child(vbox)

	if card_title != "":
		var title_lbl := Label.new()
		title_lbl.text = card_title
		title_lbl.clip_text = true
		title_lbl.add_theme_font_size_override("font_size", 13)
		title_lbl.add_theme_color_override("font_color", Color(0.96, 0.98, 1.0))
		vbox.add_child(title_lbl)

	var hbox := HBoxContainer.new()
	hbox.add_theme_constant_override("separation", 10)
	vbox.add_child(hbox)

	var thumb := TextureRect.new()
	thumb.custom_minimum_size = Vector2(36, 50)
	thumb.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	thumb.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	thumb.texture = card_tex
	hbox.add_child(thumb)

	var right_col := VBoxContainer.new()
	right_col.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right_col.alignment = BoxContainer.ALIGNMENT_CENTER
	right_col.add_theme_constant_override("separation", 2)
	hbox.add_child(right_col)

	var act_lbl := Label.new()
	act_lbl.text = action_summary
	act_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	act_lbl.add_theme_font_size_override("font_size", 13)
	act_lbl.add_theme_color_override("font_color", Color(0.88, 0.93, 0.99))
	right_col.add_child(act_lbl)

	if zone_tag != "":
		var z_lbl := Label.new()
		z_lbl.text = zone_tag
		z_lbl.add_theme_font_size_override("font_size", 11)
		z_lbl.add_theme_color_override("font_color", Color(0.56, 0.78, 0.98))
		right_col.add_child(z_lbl)

	row.gui_input.connect(func(ev: InputEvent) -> void:
		if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
			if on_click_inspect.is_valid():
				on_click_inspect.call()
	)
	return row
