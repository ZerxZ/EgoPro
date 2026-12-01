extends Control
class_name HandCardFan
## HandCardFan — 屏幕底端正中紧凑扇形手牌（对齐参考图底边微露叠放、增量抽卡飞入、可行动外发光光晕与悬停抬升）

signal hand_card_clicked(hand_seq: int, card_data: Dictionary, global_anchor: Vector2)
signal hand_card_hovered(card_data: Dictionary)

const CARD_W := 112.0
const CARD_H := 162.0

var _holders: Array[Control] = []
var _hovered_idx: int = -1
var _actionable_seqs: Dictionary = {} # seq(0-based) -> String ("summon" | "activate" | "set")
var _last_hand_sig: String = ""


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func _process(delta: float) -> void:
	var n := _holders.size()
	if n == 0:
		return

	# 默认半收在底边（像参考图一样自然贴底，不遮挡我方魔陷格位；悬停时完整弹出！）
	var center := Vector2(size.x * 0.5, size.y - 44.0)
	var max_spread := minf(size.x * 0.54, 520.0)
	var step_x := minf(88.0, max_spread / float(maxi(1, n)))
	var base_scale := 1.0 if n <= 6 else clampf(6.8 / float(n), 0.74, 0.96)

	for i in range(n):
		var holder := _holders[i]
		if not is_instance_valid(holder):
			continue

		var rel := float(i) - float(n - 1) * 0.5
		var tx := center.x + rel * step_x
		var ty := center.y + absf(rel) * absf(rel) * 2.4
		var tangle := clampf(rel * 2.4, -12.0, 12.0)
		var tscale := Vector2(base_scale, base_scale)

		if _hovered_idx >= 0:
			if i == _hovered_idx:
				ty = size.y - CARD_H * 0.62 - 16.0
				tangle = 0.0
				tscale = Vector2(1.22, 1.22)
				holder.z_index = 50
			else:
				var dist := absf(float(_hovered_idx - i))
				var push := lerpf(36.0, 0.0, minf(1.0, dist / 4.0))
				tx -= signf(float(_hovered_idx - i)) * push
				holder.z_index = i
		else:
			holder.z_index = i

		holder.position = holder.position.lerp(Vector2(tx, ty), minf(1.0, delta * 11.5))
		holder.scale = holder.scale.lerp(tscale, minf(1.0, delta * 12.0))
		holder.rotation_degrees = lerpf(holder.rotation_degrees, tangle, minf(1.0, delta * 14.0))


func set_actionable_hand_sequences(seq_map: Dictionary) -> void:
	_actionable_seqs = seq_map.duplicate()
	_refresh_borders()


func rebuild_hand(hand_cards: Array) -> void:
	# 计算手牌签名：手牌未变化时只更新序列与数据，绝不重复飞入抖动！
	var parts := PackedStringArray()
	for i in range(hand_cards.size()):
		var c: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		parts.append("%d:%d" % [int(c.get("sequence", i)), int(c.get("code", 0))])
	var new_sig := "|".join(parts)

	if new_sig == _last_hand_sig and _holders.size() == hand_cards.size():
		for i in range(hand_cards.size()):
			var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
			var seq := int(cdata.get("sequence", i))
			_holders[i].set_meta("hand_seq", seq)
			_holders[i].set_meta("card_data", cdata)
		_refresh_borders()
		return

	var prev_count := _holders.size()
	_last_hand_sig = new_sig
	_hovered_idx = -1
	for h in _holders:
		if is_instance_valid(h):
			h.queue_free()
	_holders.clear()

	var n := hand_cards.size()
	var center := Vector2(size.x * 0.5, size.y - 44.0)
	var step_x := minf(88.0, minf(size.x * 0.54, 520.0) / float(maxi(1, n)))
	var deck_spawn_pos := Vector2(size.x * 0.78, size.y - 30.0)

	for i in range(n):
		var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		var seq := int(cdata.get("sequence", i))
		var holder := _create_card_holder(i, seq, cdata)
		var rel := float(i) - float(n - 1) * 0.5
		var settled_pos := Vector2(center.x + rel * step_x, center.y + absf(rel) * absf(rel) * 2.4)
		# 仅新抽上手的末尾手牌从右下卡组方向滑入；已有手牌直接就位平滑过渡
		holder.position = deck_spawn_pos if i >= prev_count else settled_pos
		add_child(holder)
		_holders.append(holder)

	_refresh_borders()


func _create_card_holder(slot_idx: int, hand_seq: int, card_data: Dictionary) -> Control:
	var holder := Control.new()
	holder.custom_minimum_size = Vector2.ZERO
	holder.size = Vector2.ZERO
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	holder.set_meta("hand_seq", hand_seq)
	holder.set_meta("card_data", card_data)

	var code := int(card_data.get("code", 0))
	var card_type := int(card_data.get("type", 0))
	var attribute := int(card_data.get("attribute", 0))
	var art_path := String(card_data.get("art_path", ""))
	var cname := String(card_data.get("name", ""))
	var atk := int(card_data.get("attack", 0))
	var def_val := int(card_data.get("defense", 0))
	var lvl := int(card_data.get("level", 0))

	# 外发光流光光晕（对应参考图中可发动/可召唤手牌外圈青色/金色辉光！）
	var glow_panel := Panel.new()
	glow_panel.name = "GlowBorder"
	glow_panel.position = Vector2(-CARD_W * 0.5 - 5.0, -CARD_H * 0.5 - 5.0)
	glow_panel.size = Vector2(CARD_W + 10.0, CARD_H + 10.0)
	glow_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var glow_sb := StyleBoxFlat.new()
	glow_sb.bg_color = Color(0.18, 0.90, 1.0, 0.0)
	glow_sb.border_color = Color(0.20, 0.92, 1.0, 0.98)
	glow_sb.set_border_width_all(3)
	glow_sb.set_corner_radius_all(7)
	glow_sb.shadow_color = Color(0.18, 0.88, 1.0, 0.68)
	glow_sb.shadow_size = 11
	glow_panel.add_theme_stylebox_override("panel", glow_sb)
	glow_panel.visible = false
	holder.add_child(glow_panel)

	var frame := Panel.new()
	frame.position = Vector2(-CARD_W * 0.5, -CARD_H * 0.5)
	frame.size = Vector2(CARD_W, CARD_H)
	frame.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var frame_col := CardTextureCache.get_frame_color(card_type)
	var sb := StyleBoxFlat.new()
	sb.bg_color = frame_col.darkened(0.22)
	sb.border_color = Color(0.76, 0.68, 0.48, 0.92)
	sb.set_border_width_all(2)
	sb.set_corner_radius_all(5)
	sb.shadow_color = Color(0, 0, 0, 0.58)
	sb.shadow_size = 6
	frame.add_theme_stylebox_override("panel", sb)
	holder.add_child(frame)

	# 顶部卡名框
	var name_bar := Panel.new()
	name_bar.position = Vector2(5, 5)
	name_bar.size = Vector2(CARD_W - 10, 20)
	name_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var nsb := StyleBoxFlat.new()
	nsb.bg_color = frame_col.darkened(0.45)
	nsb.border_color = frame_col.lightened(0.22)
	nsb.set_border_width_all(1)
	nsb.set_corner_radius_all(2)
	name_bar.add_theme_stylebox_override("panel", nsb)
	frame.add_child(name_bar)

	var title_lbl := Label.new()
	title_lbl.position = Vector2(4, 1)
	title_lbl.size = Vector2(CARD_W - 18, 18)
	title_lbl.text = cname
	title_lbl.clip_text = true
	title_lbl.add_theme_font_size_override("font_size", 11)
	title_lbl.add_theme_color_override("font_color", Color(0.98, 0.97, 0.92))
	name_bar.add_child(title_lbl)

	# 星级小条（怪兽右对齐黄星点）
	if (card_type & 0x1) != 0 and lvl > 0:
		var star_lbl := Label.new()
		star_lbl.position = Vector2(6, 25)
		star_lbl.size = Vector2(CARD_W - 12, 13)
		star_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		star_lbl.text = "★".repeat(mini(lvl, 8))
		star_lbl.add_theme_font_size_override("font_size", 9)
		star_lbl.add_theme_color_override("font_color", Color(1.0, 0.82, 0.24))
		frame.add_child(star_lbl)

	# 卡图窗
	var art_rect := TextureRect.new()
	art_rect.position = Vector2(9, 38)
	art_rect.size = Vector2(CARD_W - 18, CARD_W - 22)
	art_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art_rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art_rect.texture = CardTextureCache.get_card_art(code, art_path, card_type, attribute)
	art_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	frame.add_child(art_rect)

	# 底部描述 / 攻守简栏
	var desc_box := Panel.new()
	desc_box.position = Vector2(5, CARD_H - 32)
	desc_box.size = Vector2(CARD_W - 10, 27)
	desc_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var dsb := StyleBoxFlat.new()
	dsb.bg_color = Color(0.92, 0.89, 0.82, 0.92)
	dsb.border_color = frame_col.darkened(0.25)
	dsb.set_border_width_all(1)
	dsb.set_corner_radius_all(2)
	desc_box.add_theme_stylebox_override("panel", dsb)
	frame.add_child(desc_box)

	var footer := Label.new()
	footer.position = Vector2(3, 2)
	footer.size = Vector2(CARD_W - 16, 23)
	footer.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	footer.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	footer.add_theme_font_size_override("font_size", 10)
	footer.add_theme_color_override("font_color", Color(0.10, 0.10, 0.12))
	if (card_type & 0x1) != 0:
		footer.text = "ATK %d / DEF %d" % [atk, def_val]
	elif (card_type & 0x2) != 0:
		footer.text = "【魔法卡】"
	else:
		footer.text = "【陷阱卡】"
	desc_box.add_child(footer)

	var hitbox := Control.new()
	hitbox.position = Vector2(-CARD_W * 0.5, -CARD_H * 0.5)
	hitbox.size = Vector2(CARD_W, CARD_H)
	hitbox.mouse_filter = Control.MOUSE_FILTER_STOP
	hitbox.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	hitbox.mouse_entered.connect(func() -> void:
		_hovered_idx = slot_idx
		hand_card_hovered.emit(holder.get_meta("card_data", {}))
	)
	hitbox.mouse_exited.connect(func() -> void:
		if _hovered_idx == slot_idx:
			_hovered_idx = -1
	)
	hitbox.gui_input.connect(func(event: InputEvent) -> void:
		if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
			var seq_now := int(holder.get_meta("hand_seq", hand_seq))
			var cd_now: Dictionary = holder.get_meta("card_data", card_data)
			hand_card_clicked.emit(seq_now, cd_now, holder.global_position + Vector2(0, -CARD_H * 0.65))
	)
	holder.add_child(hitbox)

	return holder


func _refresh_borders() -> void:
	for holder in _holders:
		if not is_instance_valid(holder):
			continue
		var seq := int(holder.get_meta("hand_seq", -1))
		var glow: Panel = holder.get_node_or_null("GlowBorder")
		if glow == null:
			continue
		if _actionable_seqs.has(seq):
			glow.visible = true
			var kind := String(_actionable_seqs[seq])
			var sb := glow.get_theme_stylebox("panel").duplicate() as StyleBoxFlat
			if kind == "activate":
				sb.border_color = Color(1.0, 0.84, 0.20, 1.0)
				sb.shadow_color = Color(1.0, 0.80, 0.16, 0.72)
			else:
				sb.border_color = Color(0.20, 0.92, 1.0, 1.0)
				sb.shadow_color = Color(0.18, 0.88, 1.0, 0.72)
			glow.add_theme_stylebox_override("panel", sb)
		else:
			glow.visible = false
