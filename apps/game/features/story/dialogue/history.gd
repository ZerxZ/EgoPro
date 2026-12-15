extends PanelContainer

## 只读已完成台词。计时、推进和焦点恢复都由原对话页负责。
signal closed

const Skylight = preload("res://generated/egogui/skin.gd")

func setup(entries: Array, words: Dictionary) -> void:
	name = "HistoryPanel"
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT,Control.PRESET_MODE_MINSIZE,44)
	add_theme_stylebox_override("panel",Skylight.panel(Color("0b2643fc"),18))
	var box := Skylight.column(Skylight.pad(self,40,28),24)
	var header := Skylight.row(box)
	var title := Skylight.label(words["dialogue.history"],32,Color("89e9ff"))
	header.add_child(title)
	Skylight.fill(title)
	var back := Skylight.button(words["common.back"],true)
	back.name = "CloseHistory"
	header.add_child(back)
	back.pressed.connect(func() -> void: closed.emit())
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.focus_mode = Control.FOCUS_ALL
	Skylight.fill(scroll,true)
	box.add_child(scroll)
	var list := Skylight.column(scroll,16)
	list.name = "HistoryLines"
	Skylight.fill(list)
	for item: Dictionary in entries:
		var row := Skylight.column(list,6)
		var speaker := Skylight.label(item.speaker,23,Skylight.SUN)
		speaker.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		row.add_child(speaker)
		var text := Skylight.label(item.text,28,Color.WHITE)
		text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		row.add_child(text)
	back.grab_focus()
	# 等自动换行确定实际高度再滚动到最近一句。
	await get_tree().process_frame
	if is_inside_tree():
		scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
