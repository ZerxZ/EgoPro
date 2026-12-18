extends ColorRect

const Palette := preload("res://generated/egogui/palette.gd")
const ThemePicker := preload("res://features/lobby/home/theme_picker.gd")
const DisplayOptions := preload("res://features/lobby/home/display_options.gd")
var _picker: Control
var _center: CenterContainer
var _picker_origin: Button

signal dismiss
signal display_changed(payload: Dictionary)
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Styles := preload("res://generated/egogui/cards/card_styles.gd")
const Style := preload("res://generated/egogui/skin.gd")

func setup(text: Dictionary, about: bool) -> void:
	set_meta("previous",get_viewport().gui_get_focus_owner())
	color = Color(Palette.night(),0.55)
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_center = CenterContainer.new()
	add_child(_center)
	_center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.sheet())
	_center.add_child(panel)
	var box := Style.column(Style.pad(panel,36,26),11)
	box.custom_minimum_size.x = 590
	box.add_child(Style.label(text["home.credits" if about else "home.settings_title"],34,Palette.ink()))
	var buttons := []
	var series: Button
	var frame: Button
	var sleeve: Button
	var effects: Button
	var music: Button
	var open_theme: Button
	if about:
		var body := Style.label(text["home.notice"],23,Palette.muted())
		body.text += "\n\n" + text["design.about"]
		body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		box.add_child(body)
	else:
		var root := get_tree().root
		var current := str(root.get_meta("ui_theme","sky"))
		var title: String = text["theme.custom"]
		for preset in root.get_meta("ui_themes",[]):
			if preset.id == current: title = preset.name
		open_theme = Style.button(text["theme.title"] + "     ·     " + title)
		open_theme.name = "ThemePicker"
		open_theme.clip_text = true
		open_theme.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		open_theme.tooltip_text = open_theme.text
		open_theme.pressed.connect(_pick.bind(ThemePicker,open_theme,text,_save))
		box.add_child(open_theme)
		buttons.append(open_theme)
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
			speed.add_theme_color_override("icon_"+state+"_color",Palette.accent())
		speed.add_theme_color_override("icon_disabled_color",Palette.muted())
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
		var audio := Style.row(box)
		effects = _toggle(audio,text["home.sfx"],root.get_meta("sound_effects",true))
		effects.name = "SoundEffects"
		Style.fill(effects)
		effects.toggled.connect(func(on: bool):
			root.set_meta("sound_effects",on)
			GameSfx.set_enabled(on)
			display_changed.emit({"sound_effects":on}))
		buttons.append(effects)
		music = _toggle(audio,text["home.music"],not root.get_meta("duel_music_muted",false))
		music.name = "DuelMusicSetting"
		Style.fill(music)
		music.toggled.connect(func(on: bool):
			root.set_meta("duel_music_muted",not on)
			display_changed.emit({"duel_music":on}))
		buttons.append(music)
		if OS.has_feature("mobile"):
			var mobile_size := Style.label("",21,Palette.muted())
			mobile_size.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			box.add_child(mobile_size)
			var show_size := func():
				mobile_size.text = text["display.mobile"].format({"size":DisplayOptions.dimensions(root.size)})
			show_size.call()
			resized.connect(show_size)
		elif DisplayServer.get_name() != "headless":
			var display := Style.button(DisplayOptions.caption(root,text))
			display.name = "DisplayOptions"
			display.pressed.connect(_pick.bind(DisplayOptions,display,text,display_changed.emit))
			box.add_child(display)
			buttons.append(display)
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
		frame.focus_neighbor_top = frame.get_path_to(open_theme)
		effects.focus_neighbor_right = effects.get_path_to(music)
		music.focus_neighbor_left = music.get_path_to(effects)
		effects.focus_neighbor_bottom = effects.get_path_to(buttons[buttons.find(music)+1])
		music.focus_neighbor_top = music.get_path_to(buttons[buttons.find(effects)-1])
	buttons[0].grab_focus.call_deferred()

func _pick(picker: GDScript, origin: Button, words: Dictionary, save: Callable) -> void:
	if is_instance_valid(_picker): return
	_picker_origin = origin
	_center.hide()
	_picker = picker.new()
	add_child(_picker)
	_picker.cancelled.connect(close_picker)
	_picker.chosen.connect(save)
	_picker.setup(words)

func close_picker() -> bool:
	if not is_instance_valid(_picker): return false
	_picker.hide()
	_picker.queue_free()
	_picker = null
	_center.show()
	_picker_origin.grab_focus()
	return true

func _save(id := "", custom := "") -> void:
	var root := get_tree().root
	var values := {"card_frame":root.get_meta("card_frame",Face.FULL),
		"sleeve_id":root.get_meta("sleeve_id"),
		"fast_duel_motion":root.get_meta("fast_duel_motion",false),
		"card_foil":root.get_meta("card_foil",true),"reduce_motion":root.get_meta("reduce_motion",false)}
	if not id.is_empty():
		values.ui_theme = id
		values.ui_custom = custom
	display_changed.emit(values)

func _toggle(box: Control, caption: String, initial: bool) -> Button:
	var b := Style.button(caption)
	b.toggle_mode = true
	b.button_pressed = initial
	var mark := func(enabled: bool): b.text = ("●   " if enabled else "○   ") + caption
	b.toggled.connect(mark)
	mark.call(initial)
	box.add_child(b)
	return b
