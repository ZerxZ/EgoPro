extends PanelContainer

const Actions := preload("reading_actions.gd")
const Palette := preload("res://generated/egogui/palette.gd")

## 只显示已完成台词。可重读目标由故事模块提供并再次校验。
signal closed
signal rewind_requested(index: int)

const Skylight = preload("res://generated/egogui/skin.gd")

func setup(entries: Array, words: Dictionary) -> void:
	name = "HistoryPanel"
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT,Control.PRESET_MODE_MINSIZE,0)
	add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),.88),0))
	var pad := Skylight.pad(self,0,32)
	var fit := func() -> void:
		var margin := maxi(48,roundi((size.x-minf(1370,size.x*.84))*.5))
		pad.add_theme_constant_override("margin_left",margin)
		pad.add_theme_constant_override("margin_right",margin)
	resized.connect(fit)
	fit.call_deferred()
	var box := Skylight.column(pad,24)
	var header := Skylight.row(box)
	var title := Skylight.label(words["dialogue.history"],32,Palette.glow())
	header.add_child(title)
	Skylight.fill(title)
	var back := Button.new()
	back.text = words["dialogue.resume"]
	back.name = "CloseHistory"
	header.add_child(back)
	Actions.decorate(back,Actions.Arrow,true)
	back.pressed.connect(func() -> void: closed.emit())
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	scroll.focus_mode = Control.FOCUS_ALL
	Skylight.fill(scroll,true)
	box.add_child(scroll)
	var list := Skylight.column(scroll,16)
	list.name = "HistoryLines"
	Skylight.fill(list)
	for item: Dictionary in entries:
		var panel := PanelContainer.new()
		var rule := Skylight.panel(Color.TRANSPARENT,0)
		rule.border_color = Color(Palette.glow(),.25)
		rule.border_width_top = 1
		panel.add_theme_stylebox_override("panel",rule)
		list.add_child(panel)
		var row := Skylight.column(Skylight.pad(panel,7,10),2)
		var heading := Skylight.row(row,16)
		var speaker := Skylight.label(item.speaker,26,Palette.glow())
		speaker.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		Skylight.fill(speaker)
		heading.add_child(speaker)
		if item.has("target"):
			var rewind := Skylight.button(words["dialogue.rewind"])
			rewind.name = "Rewind%d" % item.target
			rewind.pressed.connect(rewind_requested.emit.bind(item.target))
			heading.add_child(rewind)
			Actions.decorate(rewind,Actions.Back)
		var text := Skylight.label(item.text,28,Color.WHITE)
		text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		row.add_child(text)
	back.grab_focus()
	# 等自动换行确定实际高度再滚动到最近一句。
	await get_tree().process_frame
	if is_inside_tree():
		scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
