extends Control
class_name DuelSummonNameOverlay
## DuelSummonNameOverlay — Authentic MDPro3 CutinViewer-style Monster Summon Cut-In Showcase!
## Mirrors MDPro3's CutinViewer.Play() 4-layer composition (zero copyrighted assets, 100% procedural shaders + BYOD card art/cutout):
##   1. Full-screen attribute dimensional backdrop (duel_cutin_bg.gdshader)
##   2. Center-stage dynamic Hero Monster Cutout (MDPro3 Picture/Closeup/*.png) or clean cropped illustration emblem
##   3. Sequential Level/Rank star icons (or Link crest) matching SummonMonster_IconTimeline
##   4. Lower-third SummonMonster_Name_near / far obsidian nameplate + Monster Name + ATK / DEF bar!
## Supports instant Left-Click skip just like MDPro3!

signal showcase_finished

const CUTIN_BG_SHADER := preload("res://frontend/duel/shaders/duel_cutin_bg.gdshader")
const BAND_SHADER := preload("res://frontend/duel/shaders/duel_summon_name_band.gdshader")

var _active_root: Control = null
var _active_tween: Tween = null
var _on_complete_cb: Callable = Callable()


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	z_index = 24


func is_showcase_active() -> bool:
	return is_instance_valid(_active_root)


func clear_summon_showcase(invoke_callback: bool = false) -> void:
	if _active_tween != null and _active_tween.is_valid():
		_active_tween.kill()
	_active_tween = null
	if is_instance_valid(_active_root):
		_active_root.queue_free()
	_active_root = null
	var cb := _on_complete_cb
	_on_complete_cb = Callable()
	if invoke_callback and cb.is_valid():
		cb.call()
		showcase_finished.emit()


func skip_active_showcase() -> bool:
	if not is_showcase_active():
		return false
	clear_summon_showcase(true)
	return true


func show_summon_nameplate(
	card_data: Dictionary,
	side: String,
	summon_category: String,
	is_heavy: bool,
	duration: float = 1.48,
	on_complete: Callable = Callable()
) -> void:
	clear_summon_showcase(false)
	_on_complete_cb = on_complete

	var vp := get_viewport_rect().size
	if vp.x <= 1.0 or vp.y <= 1.0:
		vp = Vector2(1280.0, 720.0)

	var is_self := side == "self"
	var code := int(card_data.get("code", 0))
	var ctype := int(card_data.get("type", 0))
	var attr := int(card_data.get("attribute", 0))
	var lvl := int(card_data.get("level", 0))
	var atk := int(card_data.get("attack", 0))
	var def_v := int(card_data.get("defense", 0))
	var art_path := String(card_data.get("art_path", ""))
	var closeup_path := String(card_data.get("closeup_path", ""))
	var is_link := (ctype & 0x4000000) != 0
	var is_xyz := (ctype & 0x800000) != 0

	var palette := _summon_colors(summon_category, attr)
	var col_primary: Color = palette[0]
	var col_accent: Color = palette[1]
	var dur := clampf(duration, 0.85, 1.80)
	var fade_out_s := clampf(dur * 0.12, 0.14, 0.20)
	var fade_out_delay := maxf(0.45, dur - fade_out_s)

	var root_box := Control.new()
	root_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root_box.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(root_box)
	_active_root = root_box

	# 1. Full-screen Attribute Dimensional Cut-In Backdrop (MDPro3 SummonMonster_Bg*_S2 + Thunder feel)
	var bg_rect := ColorRect.new()
	bg_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bg_rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	bg_rect.color = Color.WHITE
	var bg_mat := ShaderMaterial.new()
	bg_mat.shader = CUTIN_BG_SHADER
	bg_mat.set_shader_parameter("color_primary", col_primary)
	bg_mat.set_shader_parameter("color_secondary", col_accent)
	bg_mat.set_shader_parameter("progress", 0.0)
	bg_mat.set_shader_parameter("direction", 1.0 if is_self else -1.0)
	bg_mat.set_shader_parameter("attr_kind", _attribute_kind_index(attr))
	bg_mat.set_shader_parameter("is_heavy", 1.0 if is_heavy else 0.0)
	bg_rect.material = bg_mat
	root_box.add_child(bg_rect)

	# 2. Subtle Widescreen Cinema Letterbox Bars (top & bottom framing)
	var bar_h := 34.0 if is_heavy else 22.0
	var top_bar := ColorRect.new()
	top_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	top_bar.color = Color(0.01, 0.015, 0.035, 0.90)
	top_bar.position = Vector2(0.0, -bar_h - 2.0)
	top_bar.size = Vector2(vp.x, bar_h)
	root_box.add_child(top_bar)

	var bot_bar := ColorRect.new()
	bot_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bot_bar.color = Color(0.01, 0.015, 0.035, 0.90)
	bot_bar.position = Vector2(0.0, vp.y + 2.0)
	bot_bar.size = Vector2(vp.x, bar_h)
	root_box.add_child(bot_bar)

	# 3. Center-Stage Hero Monster Cut-In:
	#    Tier 1: Live BYOD Spine Cut-In (GodotSpineCanvasNode via BackendBridge.SpineService)
	#    Tier 2: MDPro3 transparent Closeup PNG cutout
	#    Tier 3: Cropped card artwork portrait in attribute frame
	var alias_code := int(card_data.get("alias", 0))
	var spine_node: Node2D = null
	if BackendBridge != null and BackendBridge.has_method("has_spine_asset") and BackendBridge.has_spine_asset(code, alias_code):
		spine_node = BackendBridge.create_spine_cutin_node(code, alias_code, vp.x * 0.78, vp.y * 0.82)

	var cutout_tex: Texture2D = null if spine_node != null else CardTextureCache.load_closeup_cutout(code, closeup_path)
	var hero_holder := Control.new()
	hero_holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var hero_center := Vector2(vp.x * 0.5, vp.y * 0.41)
	hero_holder.position = hero_center
	hero_holder.modulate.a = 0.0
	root_box.add_child(hero_holder)

	var use_cutout := spine_node != null or cutout_tex != null
	if spine_node != null:
		hero_holder.add_child(spine_node)
	elif cutout_tex != null:
		var cw := maxf(1.0, float(cutout_tex.get_width()))
		var ch := maxf(1.0, float(cutout_tex.get_height()))
		var asp := clampf(cw / ch, 0.60, 1.55)
		var target_h := vp.y * (0.76 if is_heavy else 0.68)
		var target_w := minf(vp.x * 0.72, target_h * asp)
		target_h = target_w / asp

		# Subtle colored silhouette echo slightly behind the monster cutout for MDPro3 depth (never glaring!)
		var echo_img := TextureRect.new()
		echo_img.mouse_filter = Control.MOUSE_FILTER_IGNORE
		echo_img.texture = cutout_tex
		echo_img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		echo_img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		echo_img.position = Vector2(-target_w * 0.5, -target_h * 0.5) + Vector2(0.0, 6.0)
		echo_img.size = Vector2(target_w, target_h)
		echo_img.scale = Vector2(1.035, 1.035)
		echo_img.pivot_offset = echo_img.size * 0.5
		echo_img.modulate = Color(col_primary.r * 0.72, col_primary.g * 0.72, col_primary.b * 0.72, 0.42)
		hero_holder.add_child(echo_img)

		var main_img := TextureRect.new()
		main_img.mouse_filter = Control.MOUSE_FILTER_IGNORE
		main_img.texture = cutout_tex
		main_img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		main_img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		main_img.position = Vector2(-target_w * 0.5, -target_h * 0.5)
		main_img.size = Vector2(target_w, target_h)
		# Natural studio-true color modulation (never eye-searing!)
		main_img.modulate = Color(0.95, 0.95, 0.96, 1.0)
		hero_holder.add_child(main_img)
	else:
		# Standard YGOPro card scan: crisp cropped pure monster artwork portrait in a refined attribute frame (zero text border!)
		var card_tex: Texture2D = CardTextureCache.get_card_art(code, art_path, ctype, attr)
		var art_sz := vp.y * (0.48 if is_heavy else 0.43)
		var frame_panel := Panel.new()
		frame_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
		frame_panel.position = Vector2(-art_sz * 0.5 - 8.0, -art_sz * 0.5 - 8.0)
		frame_panel.size = Vector2(art_sz + 16.0, art_sz + 16.0)
		var sb := StyleBoxFlat.new()
		sb.bg_color = Color(0.04, 0.06, 0.12, 0.94)
		sb.border_color = Color(col_primary.r * 0.85, col_primary.g * 0.85, col_primary.b * 0.85, 0.92)
		sb.set_border_width_all(3)
		sb.set_corner_radius_all(14)
		sb.shadow_color = Color(col_primary.r * 0.55, col_primary.g * 0.55, col_primary.b * 0.55, 0.50)
		sb.shadow_size = 18
		frame_panel.add_theme_stylebox_override("panel", sb)
		hero_holder.add_child(frame_panel)

		var clip_box := Control.new()
		clip_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
		clip_box.clip_contents = true
		clip_box.position = Vector2(-art_sz * 0.5, -art_sz * 0.5)
		clip_box.size = Vector2(art_sz, art_sz)
		hero_holder.add_child(clip_box)

		if card_tex != null:
			var tw_px := maxf(1.0, float(card_tex.get_width()))
			var th_px := maxf(1.0, float(card_tex.get_height()))
			var card_asp := tw_px / th_px
			var art_rect := TextureRect.new()
			art_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
			art_rect.texture = card_tex
			art_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			art_rect.modulate = Color(0.95, 0.95, 0.96, 1.0)
			if card_asp < 0.85:
				# Full YGOPro portrait scan -> crop precisely onto the inner square illustration window (x:11.5%..88.5%, y:18.6%..71.4%)!
				var full_w := art_sz / 0.770
				var full_h := art_sz / 0.528
				art_rect.position = Vector2(-full_w * 0.115, -full_h * 0.186)
				art_rect.size = Vector2(full_w, full_h)
			else:
				# Already 1:1 square artwork (MDPro3 CardArt)
				art_rect.position = Vector2.ZERO
				art_rect.size = Vector2(art_sz, art_sz)
			clip_box.add_child(art_rect)

	# 4. Authentic MDPro3 SummonMonster_Name_near / far Lower-Third Assembly
	#    Row A: Sequential Pop-In Level ★ / Rank ☆ / LINK-N Icon Bar
	#    Row B: tex_NameBg GPU Slash Ribbon + Huge Monster Name
	#    Row C: tex_StatusBg + Crisp ATK / DEF + Summon Category
	var band_w := minf(vp.x * 0.76, 900.0 if is_heavy else 760.0)
	var band_h := 92.0 if is_heavy else 82.0
	var band_x := (vp.x - band_w) * 0.5
	var band_y := minf(vp.y * 0.725, vp.y - bar_h - band_h - 46.0)

	# 4a. Sequential Level / Rank Star Row (SummonMonster_IconTimeline style!)
	var icon_row := HBoxContainer.new()
	icon_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	icon_row.alignment = BoxContainer.ALIGNMENT_CENTER
	icon_row.add_theme_constant_override("separation", 5)
	icon_row.position = Vector2(band_x, band_y - 34.0)
	icon_row.size = Vector2(band_w, 30.0)
	root_box.add_child(icon_row)

	var star_nodes: Array[Control] = []
	if is_link:
		var link_lbl := Label.new()
		link_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
		link_lbl.text = BackendBridge.format_ui_text("duel.cutin.link_level", {"level": maxi(1, lvl)})
		link_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
		link_lbl.add_theme_font_size_override("font_size", 20)
		link_lbl.add_theme_color_override("font_color", Color(0.42, 0.92, 1.0, 1.0))
		link_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.06, 0.14, 1.0))
		link_lbl.add_theme_constant_override("outline_size", 7)
		link_lbl.modulate.a = 0.0
		icon_row.add_child(link_lbl)
		star_nodes.append(link_lbl)
	elif lvl > 0:
		var star_cnt := clampi(lvl, 1, 13)
		var star_col := Color(0.84, 0.72, 1.0, 1.0) if is_xyz else Color(1.0, 0.84, 0.24, 1.0)
		var star_out := Color(0.14, 0.04, 0.24, 1.0) if is_xyz else Color(0.28, 0.08, 0.02, 1.0)
		for _si in range(star_cnt):
			var sl := Label.new()
			sl.mouse_filter = Control.MOUSE_FILTER_IGNORE
			sl.text = "★"
			sl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
			sl.add_theme_font_size_override("font_size", 22 if star_cnt <= 8 else 18)
			sl.add_theme_color_override("font_color", star_col)
			sl.add_theme_color_override("font_outline_color", star_out)
			sl.add_theme_constant_override("outline_size", 6)
			sl.pivot_offset = Vector2(10.0, 12.0)
			sl.scale = Vector2(2.1, 2.1)
			sl.modulate.a = 0.0
			icon_row.add_child(sl)
			star_nodes.append(sl)

	# 4b. tex_NameBg GPU Slash Ribbon + Monster Name
	var band_bg := ColorRect.new()
	band_bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	band_bg.position = Vector2(band_x, band_y)
	band_bg.size = Vector2(band_w, band_h)
	band_bg.color = Color.WHITE
	var bmat := ShaderMaterial.new()
	bmat.shader = BAND_SHADER
	bmat.set_shader_parameter("color_primary", col_primary)
	bmat.set_shader_parameter("color_accent", col_accent)
	bmat.set_shader_parameter("progress", 0.0)
	bmat.set_shader_parameter("direction", 1.0 if is_self else -1.0)
	band_bg.material = bmat
	root_box.add_child(band_bg)

	var content := Control.new()
	content.mouse_filter = Control.MOUSE_FILTER_IGNORE
	content.position = Vector2(band_x, band_y)
	content.size = Vector2(band_w, band_h + 36.0)
	root_box.add_child(content)

	var slide_dir := -1.0 if is_self else 1.0

	var cat_lbl := Label.new()
	cat_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cat_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	cat_lbl.position = Vector2(slide_dir * 60.0, 7.0)
	cat_lbl.size = Vector2(band_w, 20.0)
	cat_lbl.modulate.a = 0.0
	cat_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	cat_lbl.add_theme_font_size_override("font_size", 13)
	cat_lbl.add_theme_color_override("font_color", col_accent)
	cat_lbl.add_theme_color_override("font_outline_color", Color(0.01, 0.02, 0.06, 0.98))
	cat_lbl.add_theme_constant_override("outline_size", 4)
	var attribute: String = BackendBridge.card_attribute_label(attr) if attr != 0 else ""
	var side_tag: String = BackendBridge.ui_text("duel.cutin.self") if is_self else BackendBridge.ui_text("duel.cutin.other")
	var suffix: String = BackendBridge.format_ui_text("duel.cutin.attribute", {"name": attribute}) if attribute != "" else ""
	cat_lbl.text = BackendBridge.format_ui_text("duel.cutin.header", {"side": side_tag, "summon": _summon_title(summon_category), "attribute": suffix})
	content.add_child(cat_lbl)

	var name_lbl := Label.new()
	name_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	name_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_lbl.clip_text = true
	name_lbl.position = Vector2(slide_dir * 120.0, 27.0 if is_heavy else 24.0)
	name_lbl.size = Vector2(band_w, 52.0 if is_heavy else 46.0)
	name_lbl.modulate.a = 0.0
	name_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	name_lbl.add_theme_font_size_override("font_size", 36 if is_heavy else 30)
	name_lbl.add_theme_color_override("font_color", Color(1.0, 0.99, 0.96, 1.0))
	name_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.03, 0.08, 0.98))
	name_lbl.add_theme_constant_override("outline_size", 10)
	name_lbl.text = String(card_data.get("name", BackendBridge.ui_text("duel.cutin.title")))
	content.add_child(name_lbl)

	# 4c. tex_StatusBg Bar right beneath Name Ribbon (ATK / DEF — exact SummonMonster_Name_near hierarchy!)
	var stat_bg_w := minf(band_w * 0.56, 420.0)
	var stat_bg := ColorRect.new()
	stat_bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	stat_bg.position = Vector2((band_w - stat_bg_w) * 0.5, band_h + 4.0)
	stat_bg.size = Vector2(stat_bg_w, 30.0)
	stat_bg.color = Color(0.02, 0.04, 0.09, 0.86)
	stat_bg.modulate.a = 0.0
	content.add_child(stat_bg)

	var atk_txt := "?" if atk < 0 else str(atk)
	var def_txt := "?" if def_v < 0 else str(def_v)
	var atk_str: String = (BackendBridge.format_ui_text("duel.cutin.attack", {"attack": atk_txt})) if is_link else (BackendBridge.format_ui_text("duel.cutin.stats", {"attack": atk_txt, "defense": def_txt}))
	var stat_lbl := Label.new()
	stat_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	stat_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	stat_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	stat_lbl.position = Vector2(-slide_dir * 55.0, band_h + 4.0)
	stat_lbl.size = Vector2(band_w, 30.0)
	stat_lbl.modulate.a = 0.0
	stat_lbl.add_theme_font_override("font", CardTextureCache.get_ui_font(true))
	stat_lbl.add_theme_font_size_override("font_size", 20 if is_heavy else 18)
	stat_lbl.add_theme_color_override("font_color", Color(0.98, 0.97, 0.92, 1.0))
	stat_lbl.add_theme_color_override("font_outline_color", Color(0.01, 0.02, 0.06, 1.0))
	stat_lbl.add_theme_constant_override("outline_size", 6)
	stat_lbl.text = atk_str
	content.add_child(stat_lbl)

	# 5. Authentic MDPro3 CutinViewer Coordinated Timeline Tween!
	hero_holder.scale = Vector2(1.42, 1.42)
	hero_holder.position = hero_center + Vector2(slide_dir * 75.0, 26.0)

	var tw := create_tween()
	_active_tween = tw
	tw.set_parallel(true)

	# Full-screen attribute background & nameplate shader progress
	tw.tween_method(func(v: float) -> void:
		bg_mat.set_shader_parameter("progress", v)
		bmat.set_shader_parameter("progress", v)
	, 0.0, 1.0, dur)

	# Letterbox bars glide in & out
	tw.tween_property(top_bar, "position:y", 0.0, 0.14).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(bot_bar, "position:y", vp.y - bar_h, 0.14).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(top_bar, "position:y", -bar_h - 2.0, fade_out_s).set_delay(fade_out_delay).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN)
	tw.tween_property(bot_bar, "position:y", vp.y + 2.0, fade_out_s).set_delay(fade_out_delay).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN)

	# Center Hero Monster Cut-In: explosive punch-in (0.22s EXPO OUT) -> subtle heroic zoom drift -> clean exit dissolve
	tw.tween_property(hero_holder, "modulate:a", 1.0, 0.12)
	tw.tween_property(hero_holder, "position", hero_center, 0.24).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
	tw.tween_property(hero_holder, "scale", Vector2(1.03, 1.03), 0.24).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
	var drift_dur := maxf(0.30, fade_out_delay - 0.24)
	tw.tween_property(hero_holder, "scale", Vector2(1.11, 1.11), drift_dur).set_delay(0.24).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
	tw.tween_property(hero_holder, "modulate:a", 0.0, fade_out_s).set_delay(fade_out_delay)

	# Sequential Level/Rank star icons lighting up (SummonMonster_IconTimeline feel!)
	for si in range(star_nodes.size()):
		var sn := star_nodes[si]
		var s_delay := 0.08 + float(si) * 0.026
		tw.tween_property(sn, "modulate:a", 1.0, 0.10).set_delay(s_delay)
		tw.tween_property(sn, "scale", Vector2.ONE, 0.16).set_delay(s_delay).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(icon_row, "modulate:a", 0.0, fade_out_s).set_delay(fade_out_delay)

	# Staggered Nameplate & ATK/DEF entrance + exit
	tw.tween_property(cat_lbl, "position:x", 0.0, 0.18).set_delay(0.05).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(cat_lbl, "modulate:a", 1.0, 0.12).set_delay(0.05)

	tw.tween_property(name_lbl, "position:x", 0.0, 0.22).set_delay(0.08).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
	tw.tween_property(name_lbl, "modulate:a", 1.0, 0.14).set_delay(0.08)

	tw.tween_property(stat_bg, "modulate:a", 1.0, 0.16).set_delay(0.14)
	tw.tween_property(stat_lbl, "position:x", 0.0, 0.20).set_delay(0.14).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(stat_lbl, "modulate:a", 1.0, 0.15).set_delay(0.14)

	tw.tween_property(content, "modulate:a", 0.0, fade_out_s).set_delay(fade_out_delay)

	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(root_box):
			root_box.queue_free()
		if _active_root == root_box:
			_active_root = null
		var cb := _on_complete_cb
		_on_complete_cb = Callable()
		if cb.is_valid():
			cb.call()
		showcase_finished.emit()
	)


func _attribute_kind_index(attr: int) -> int:
	if (attr & 0x10) != 0: return 0 # Light
	if (attr & 0x20) != 0: return 1 # Dark
	if (attr & 0x02) != 0: return 2 # Water
	if (attr & 0x04) != 0: return 3 # Fire
	if (attr & 0x01) != 0: return 4 # Earth
	if (attr & 0x08) != 0: return 5 # Wind
	if (attr & 0x40) != 0: return 6 # Divine
	return 0


func _summon_title(cat: String) -> String:
	match cat:
		"fusion": return BackendBridge.ui_text("duel.cutin.fusion")
		"synchro": return BackendBridge.ui_text("duel.cutin.synchro")
		"xyz": return BackendBridge.ui_text("duel.cutin.xyz")
		"link": return BackendBridge.ui_text("duel.cutin.link")
		"ritual": return BackendBridge.ui_text("duel.cutin.ritual")
		"pendulum": return BackendBridge.ui_text("duel.cutin.pendulum")
		"tribute_high", "tribute_mid": return BackendBridge.ui_text("duel.cutin.tribute")
		"flip": return BackendBridge.ui_text("duel.cutin.flip")
		"special", "special_high": return BackendBridge.ui_text("duel.cutin.special")
		_: return BackendBridge.ui_text("duel.cutin.normal")


func _summon_colors(cat: String, attr: int) -> Array[Color]:
	match cat:
		"fusion": return [Color(0.76, 0.34, 1.0), Color(1.0, 0.56, 0.88)]
		"synchro": return [Color(0.28, 0.94, 0.72), Color(0.95, 0.99, 1.0)]
		"xyz": return [Color(0.42, 0.32, 0.92), Color(1.0, 0.86, 0.28)]
		"link": return [Color(0.16, 0.80, 1.0), Color(0.62, 0.96, 1.0)]
		"ritual": return [Color(0.28, 0.58, 1.0), Color(0.86, 0.95, 1.0)]
		"pendulum": return [Color(0.22, 0.92, 0.78), Color(0.98, 0.44, 0.72)]
	if (attr & 0x10) != 0: return [Color(1.0, 0.84, 0.28), Color(1.0, 0.96, 0.72)]
	if (attr & 0x20) != 0: return [Color(0.78, 0.32, 1.0), Color(1.0, 0.72, 0.96)]
	if (attr & 0x04) != 0: return [Color(1.0, 0.36, 0.20), Color(1.0, 0.82, 0.34)]
	if (attr & 0x02) != 0: return [Color(0.20, 0.86, 1.0), Color(0.80, 0.97, 1.0)]
	if (attr & 0x08) != 0: return [Color(0.28, 0.94, 0.56), Color(0.86, 1.0, 0.72)]
	if (attr & 0x01) != 0: return [Color(0.96, 0.58, 0.22), Color(1.0, 0.88, 0.48)]
	return [Color(0.30, 0.88, 1.0), Color(1.0, 0.86, 0.32)]
