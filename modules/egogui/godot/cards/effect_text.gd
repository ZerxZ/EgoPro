extends VBoxContainer
## 行序来自卡片声明。用本席已确认的索引标记发动历史，不读取正文判断状态。
const Style := preload("../skin.gd")
const Tick := preload("effect_mark.gd")

func display(card: Dictionary, words: Dictionary, pixels: int, dark: bool, active := PackedInt32Array(), hint := "") -> void:
	for node in get_children():
		remove_child(node)
		node.queue_free()
	size_flags_horizontal = SIZE_EXPAND_FILL
	mouse_filter = MOUSE_FILTER_IGNORE
	add_theme_constant_override("separation",16 if pixels >= 22 else 12)
	var normal := Color("e6f4ff") if dark else Color("122e49")
	var secondary := Color("b4cee3") if dark else Color("365776")
	# CDB 的印刷序号不保证与 Lua 效果索引对应，不能据此打勾。
	if card.get("external",false): active = PackedInt32Array()
	if card.get("pendulum",false) and not card.get("pendulum_effect","").is_empty():
		var used := active.has(card.pendulum_index)
		var heading: BoxContainer = Style.column(self,4) if pixels < 22 else _line(self)
		var title: String = words["design.p_used" if used else "design.p_effect"]
		if used and card.has("recorded_turn"): title = words["design.p_recorded"].format({"turn":card.recorded_turn})
		_label(heading,title,pixels-2,
			Color("ffcf61" if dark else "895300") if used else Color("4de1c6" if dark else "006557"))
		_label(heading,words["design.scales"].format({"l":card.left_scale,"r":card.right_scale}),pixels-2,secondary,pixels<22)
		var pane := PanelContainer.new()
		pane.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(pane)
		var fill := Color("0d3a42" if dark else "d3f4ea")
		var paper := Style.panel(Color("513b19" if dark else "ffdf80") if used else fill,4)
		paper.set_content_margin_all(12)
		pane.add_theme_stylebox_override("panel",paper)
		var content := _line(pane)
		if used:
			var tick := Tick.new()
			content.add_child(tick)
			tick.configure(1,true,pixels+6)
		_label(content,card.pendulum_effect,pixels,Color("ffecac") if used and dark else normal)
		_label(self,words["design.m_effect"],pixels-2,Color("79dcff" if dark else "006292"))
	if not card.get("link_directions","").is_empty():
		var arrows := _line(self)
		_label(arrows,words["design.arrows"],pixels-3,Color("79dcff") if dark else Color("006292"),false)
		_label(arrows,card.link_directions,pixels-2,Color("ffc1b4") if dark else Color("9b2544"))
	for field in ["materials","restriction"]:
		if card.get(field, "").is_empty(): continue
		var row := _line(self)
		_label(row,words["design."+field],pixels-2,Color("79dcff") if dark else Color("006292"),false)
		_label(row,card[field],pixels-1,secondary)
	if not card.get("local_note","").is_empty():
		_label(self,card.local_note,pixels-1,secondary)
	var effects: PackedStringArray = card.get("effects", PackedStringArray())
	if effects.is_empty():
		_label(self,card.get("description",hint),pixels,normal)
		return
	for i in effects.size():
		var used := active.has(i)
		var bar := PanelContainer.new()
		bar.name = "Effect%d" % (i+1)
		bar.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(bar)
		var ink := Color("ffecac") if used and dark else normal
		var skin := Style.panel(Color.TRANSPARENT,4)
		if used:
			skin.bg_color = Color("513b19" if dark else "ffedb5")
			skin.set_content_margin_all(12)
			skin.border_width_left = 4
			skin.border_color = Color("ffcc4b")
		bar.add_theme_stylebox_override("panel",skin)
		var row := _line(bar)
		var mark := Tick.new()
		row.add_child(mark)
		mark.configure(i+1,used,pixels+6)
		var column := Style.column(row,8 if pixels >= 22 else 4)
		column.size_flags_horizontal = SIZE_EXPAND_FILL
		column.mouse_filter = MOUSE_FILTER_IGNORE
		if used:
			var key := "design.recorded" if card.has("recorded_turn") else "design.activated"
			var title: String = words[key].format({"n":i+1,"turn":card.get("recorded_turn",0)})
			_label(column,title,pixels-4,Color("ffcf61" if dark else "795000"))
		var lines := effects[i].split("\n",true,1)
		if lines.size() == 2:
			_label(column,lines[0],pixels-1,ink if used else secondary)
		_label(column,lines[-1],pixels,ink)

func _line(parent: Control) -> HBoxContainer:
	var row := Style.row(parent,12)
	row.mouse_filter = MOUSE_FILTER_IGNORE
	return row

func _label(parent: Control, caption: String, pixels: int, ink: Color, wrap := true) -> Label:
	var label := Style.label(_keep_titles(caption),pixels,ink)
	label.mouse_filter = MOUSE_FILTER_IGNORE
	label.size_flags_vertical = SIZE_SHRINK_BEGIN
	if wrap:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		label.size_flags_horizontal = SIZE_EXPAND_FILL
	label.add_theme_constant_override("line_spacing",4)
	var root := get_tree().root
	if root.has_meta("card_body"): label.add_theme_font_override("font",root.get_meta("card_body"))
	parent.add_child(label)
	return label

# 普通宽度下尽量把卡名放到同一行，特别长的名字仍由智能换行兜底。
func _keep_titles(caption: String) -> String:
	if not caption.contains("「"): return caption
	var result := ""
	var quoted := false
	for ch in caption:
		if quoted: result += "\u2060"
		result += ch
		if ch == "「": quoted = true
		if ch == "」": quoted = false
	return result
