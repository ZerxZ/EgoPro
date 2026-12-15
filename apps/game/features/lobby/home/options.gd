extends ColorRect

signal dismiss
signal display_changed(payload: Dictionary)
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Styles := preload("res://generated/egogui/cards/card_styles.gd")
const Style := preload("res://generated/egogui/skin.gd")

func setup(text: Dictionary, about: bool) -> void:
	set_meta("previous",get_viewport().gui_get_focus_owner())
	color = Color("061a388e")
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.panel(Color("f3fbff")))
	center.add_child(panel)
	var box := Style.column(Style.pad(panel,38,34),16)
	box.custom_minimum_size.x = 590
	box.add_child(Style.label(text["home.credits" if about else "home.settings_title"],34))
	var buttons := []
	var series: Button
	var frame: Button
	var sleeve: Button
	if about:
		var body := Style.label(text["home.notice"],23,Style.DIM)
		body.text += "\n\n" + text["design.about"]
		body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		box.add_child(body)
	else:
		var root := get_tree().root
		var row := Style.row(box)
		series = Style.button("")
		series.name = "CardSeries"
		series.custom_minimum_size.x = 128
		row.add_child(series)
		buttons.append(series)
		frame = Style.button("")
		frame.name = "ChangeFrame"
		Style.fill(frame)
		var refresh := func():
			var mode: String = root.get_meta("card_frame",Face.FULL)
			series.text = Styles.series_caption(mode,text)
			series.tooltip_text = Styles.series_hint(mode,text)
			series.accessibility_name = series.tooltip_text
			frame.text = text["design.appearance"].format({"frame":text["design." + Styles.base(mode)]})
		refresh.call()
		series.pressed.connect(func():
			root.set_meta("card_frame",Styles.other(root.get_meta("card_frame",Face.FULL)))
			refresh.call()
			_save())
		frame.pressed.connect(func():
			root.set_meta("card_frame",Face.next_style(root))
			refresh.call()
			_save())
		row.add_child(frame)
		buttons.append(frame)
		sleeve = Style.button("")
		sleeve.name = "ChangeSleeve"
		sleeve.expand_icon = true
		sleeve.add_theme_constant_override("icon_max_width",42)
		sleeve.custom_minimum_size.y = 80
		var show_sleeve := func():
			var id: String = root.get_meta("sleeve_id")
			sleeve.text = text["design.sleeve_"+id]
			sleeve.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
			sleeve.icon = preload("res://generated/egogui/cards/sleeve.gd").get_texture(root.get_meta("sleeves")[id])
		show_sleeve.call()
		sleeve.pressed.connect(func():
			var ids: Array = root.get_meta("sleeves").keys()
			root.set_meta("sleeve_id",ids[(ids.find(root.get_meta("sleeve_id"))+1)%ids.size()])
			show_sleeve.call()
			_save())
		box.add_child(sleeve)
		buttons.append(sleeve)
		var foil := _toggle(box,text["design.foil"],root.get_meta("card_foil",true))
		foil.name = "Foil"
		foil.toggled.connect(func(on: bool):
			root.set_meta("card_foil",on)
			_save())
		buttons.append(foil)
		var speed := Style.button("")
		speed.name = "DuelSpeedSetting"
		speed.icon = preload("res://generated/starcity/art/icons/fast-forward.svg")
		speed.add_theme_constant_override("icon_max_width",25)
		for state in ["normal","hover","focus","pressed"]:
			speed.add_theme_color_override("icon_"+state+"_color",Style.BLUE)
		speed.add_theme_color_override("icon_disabled_color",Style.DIM)
		var show_speed := func():
			speed.disabled = root.get_meta("reduce_motion",false)
			var fast: bool = root.get_meta("fast_duel_motion",false)
			speed.text = text["home.duel_reduced" if speed.disabled else "home.duel_fast" if fast else "home.duel_normal"]
		show_speed.call()
		speed.pressed.connect(func():
			root.set_meta("fast_duel_motion",not root.get_meta("fast_duel_motion",false))
			show_speed.call()
			_save())
		box.add_child(speed)
		buttons.append(speed)
		var motion := _toggle(box,text["home.motion"],get_tree().root.get_meta("reduce_motion",false))
		motion.name = "ReduceMotion"
		motion.toggled.connect(func(on: bool):
			root.set_meta("reduce_motion",on)
			show_speed.call()
			_save())
		buttons.append(motion)
		if not OS.has_feature("mobile") and DisplayServer.get_name() != "headless":
			var full := _toggle(box,text["home.fullscreen"],get_window().mode == Window.MODE_FULLSCREEN)
			full.toggled.connect(func(on: bool): get_window().mode = Window.MODE_FULLSCREEN if on else Window.MODE_WINDOWED)
			buttons.append(full)
	var back := Style.button(text["common.back"],true)
	back.name = "Dismiss"
	back.pressed.connect(dismiss.emit)
	box.add_child(back)
	buttons.append(back)
	for i in buttons.size():
		var b: Button = buttons[i]
		b.focus_previous = b.get_path_to(buttons[i-1])
		b.focus_next = b.get_path_to(buttons[(i+1)%buttons.size()])
		b.focus_neighbor_top = b.focus_previous
		b.focus_neighbor_bottom = b.focus_next
		b.focus_neighbor_left = b.get_path_to(b)
		b.focus_neighbor_right = b.get_path_to(b)
	if series:
		series.focus_neighbor_right = series.get_path_to(frame)
		frame.focus_neighbor_left = frame.get_path_to(series)
		series.focus_neighbor_bottom = series.get_path_to(sleeve)
		frame.focus_neighbor_top = frame.get_path_to(back)
	buttons[0].grab_focus.call_deferred()

func _save() -> void:
	var root := get_tree().root
	display_changed.emit({"card_frame":root.get_meta("card_frame",Face.FULL),
		"sleeve_id":root.get_meta("sleeve_id"),
		"fast_duel_motion":root.get_meta("fast_duel_motion",false),
		"card_foil":root.get_meta("card_foil",true),"reduce_motion":root.get_meta("reduce_motion",false)})

func _toggle(box: Control, caption: String, initial: bool) -> Button:
	var b := Style.button(caption)
	b.toggle_mode = true
	b.button_pressed = initial
	var mark := func(enabled: bool): b.text = ("●   " if enabled else "○   ") + caption
	b.toggled.connect(mark)
	mark.call(initial)
	box.add_child(b)
	return b
