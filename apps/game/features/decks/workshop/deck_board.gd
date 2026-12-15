extends PanelContainer

signal created(slot: Button)
signal command(verb: String)

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("res://generated/egogui/decks/editor_style.gd")
const Slot = preload("slot.gd")
const ZONES := ["main","extra","side"]
const TINTS := {"main":Ui.CYAN,"extra":Ui.VIOLET,"side":Ui.GOLD}
const MAT := Color("04142463")

var _zones := {}
var _grids := {}
var _labels := {}
var _empty := {}
var _stats := {}
var _totals := {}
var _title: Label
var _stack: VBoxContainer
var _undo: Button
var _redo: Button
var _dense := false
var _words: Dictionary

func setup(words: Dictionary, summary: Control) -> void:
	_words = words
	add_theme_stylebox_override("panel",Ui.pane(9,0.70))
	_stack = Skylight.column(self,8)
	var tools := Skylight.row(_stack,6)
	_title = Skylight.label("",23,Ui.PAPER)
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_title.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title)
	tools.add_child(_title)
	for pair in [["SortDeck","sort"],["Shuffle","shuffle"],["Undo","undo"],["Redo","redo"]]:
		var btn := Ui.button(tools,pair[0],words["workshop."+pair[1]])
		btn.theme_type_variation = &"WorkshopQuiet"
		btn.pressed.connect(command.emit.bind(pair[1]))
		if pair[1]=="undo": _undo = btn
		if pair[1]=="redo": _redo = btn
	for key in ["monster","spell","trap","extra","side"]:
		var group := Skylight.row(summary,5)
		var badge := Skylight.label(words["workshop.badge_"+key],17,Ui.INK)
		var tag := Ui.panel(Ui.KIND_COLORS[key],0,Color.TRANSPARENT,5)
		tag.content_margin_left = 5
		tag.content_margin_right = 5
		badge.add_theme_stylebox_override("normal",tag)
		badge.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		group.add_child(badge)
		var label := Skylight.label("",25,Ui.PAPER)
		label.theme_type_variation = &"WorkshopBadge"
		label.custom_minimum_size.x = 33
		group.add_child(label)
		_totals[key] = label
	for zone in ZONES: _section(zone)

func _section(zone: String) -> void:
	var section := Ui.plate(_stack,MAT,3)
	section.name = zone.capitalize()+"Section"
	Skylight.fill(section,true)
	_zones[zone] = section
	var body := BoxContainer.new()
	body.add_theme_constant_override("separation",2)
	section.add_child(body)
	var tint: Color = TINTS[zone]
	var heading := PanelContainer.new()
	heading.add_theme_stylebox_override("panel",Ui.panel(Ui.INK.lerp(tint,0.18),0,Color.TRANSPARENT,6))
	body.add_child(heading)
	var bar := Skylight.row(Skylight.pad(heading,10,1),2)
	var label := Skylight.label("",19,tint)
	label.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	Skylight.fill(label)
	bar.add_child(label)
	_labels[zone] = label
	var stats := Skylight.label("",16,Ui.PAPER)
	bar.add_child(stats)
	_stats[zone] = stats
	var holder := Control.new()
	Skylight.fill(holder)
	Skylight.fill(holder,true)
	body.add_child(holder)
	_empty[zone] = _empty_row(holder,tint)
	var grid := GridContainer.new()
	grid.name = zone.capitalize()+"Grid"
	grid.add_theme_constant_override("h_separation",0)
	grid.add_theme_constant_override("v_separation",0)
	grid.columns = 10
	holder.add_child(grid)
	grid.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_grids[zone] = grid
	holder.resized.connect(_fit.bind(zone))

func _empty_row(holder: Control, tint: Color) -> Control:
	var row := Skylight.row(holder,6)
	row.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var cell := Ui.panel(Color(tint,0.035),0,Color(tint,0.18),6)
	for i in 9:
		if i==4:
			var hint := Skylight.label(_words["workshop.empty"],18,Ui.MUTED)
			hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			hint.size_flags_stretch_ratio = 2.0
			Skylight.fill(hint)
			row.add_child(hint)
		else:
			var slot := Panel.new()
			slot.add_theme_stylebox_override("panel",cell)
			Skylight.fill(slot)
			row.add_child(slot)
	return row

func fit(dense: bool) -> void:
	_dense = dense
	for zone in ZONES:
		var body: BoxContainer = _zones[zone].get_child(0)
		body.vertical = not dense
		body.get_child(0).custom_minimum_size.x = 82 if dense else 0
		# 主卡构成已在页眉随编辑刷新，牌盘只补充额外与副卡的分项。
		_stats[zone].visible = not dense and zone!="main"
		_labels[zone].horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER if dense else HORIZONTAL_ALIGNMENT_LEFT
		_heading(zone)

func _heading(zone: String) -> void:
	var count: int = _grids[zone].get_child_count()
	var weight := 0.81 if count==0 and not _dense else 1.0
	if zone=="main": weight = 4.0 if _dense else 3.36
	_zones[zone].size_flags_stretch_ratio = weight
	_labels[zone].text = _words["workshop."+zone]+("\n" if _dense else "   ")+str(count)

func display(draft: Dictionary, cards: Dictionary) -> void:
	_title.text = draft.name
	_title.tooltip_text = draft.name
	_undo.disabled = not draft.undo
	_redo.disabled = not draft.redo
	for zone in ZONES:
		var grid: GridContainer = _grids[zone]
		var list: PackedInt32Array = draft[zone]
		_empty[zone].visible = list.is_empty()
		grid.columns = maxi(10,ceili(list.size()/4.0) if zone=="main" else list.size())
		while grid.get_child_count()>list.size():
			var child := grid.get_child(-1)
			grid.remove_child(child)
			child.queue_free()
		var types := {"monster":0,"spell":0,"trap":0}
		for index in list.size():
			var card: Dictionary = cards[list[index]]
			var group: String = card.frame if zone=="extra" else card.kind
			if not card.get("unavailable",false): types[group] = types.get(group,0)+1
			if index < grid.get_child_count():
				grid.get_child(index).show_card(card)
				continue
			var slot := Slot.new()
			slot.setup(card,zone,zone.capitalize()+"_"+str(index))
			grid.add_child(slot)
			created.emit(slot)
		_heading(zone)
		_count(zone,list.size(),types)
		_fit(zone)

func _count(zone: String, n: int, types: Dictionary) -> void:
	var parts := PackedStringArray()
	for key: String in types:
		var label: String = _words["workshop.stat_"+key]+" "+str(types[key])
		if zone=="main": _totals[key].text = str(types[key])
		if types[key]>0: parts.append(label)
	if zone!="main": _totals[zone].text = str(n)
	_stats[zone].text = "    ".join(parts)

func _fit(zone: String) -> void:
	var grid: GridContainer = _grids[zone]
	var available: Vector2 = grid.get_parent().size
	var rows := 4 if zone=="main" else 1
	var cell := Vector2(floorf(available.x/grid.columns),floorf(available.y/rows))
	for tile in grid.get_children(): tile.custom_minimum_size = cell

func mark(code: int, zone: String, index: int, favorites: PackedInt32Array) -> void:
	for key in ZONES:
		for slot in _grids[key].get_children():
			slot.mark(slot.data.id==code and key==zone and slot.get_index()==index,0,favorites.has(slot.data.id))

func over(point: Vector2) -> String:
	if not is_visible_in_tree(): return ""
	for zone in ZONES:
		if _contains(_zones[zone],point): return zone
	return ""

func index_at(zone: String, point: Vector2) -> int:
	for slot in _grids[zone].get_children():
		if _contains(slot,point): return slot.get_index()
	return -1

func focus_slot(zone: String, index: int) -> void:
	_grids[zone].get_child(index).grab_focus()

# 与实际铺牌共用列数，垂直移动保留列号，空分区不拦截焦点。
func navigate(slot: Slot, key: Key) -> bool:
	if key not in [KEY_LEFT,KEY_RIGHT,KEY_UP,KEY_DOWN]: return false
	var vertical := key in [KEY_UP,KEY_DOWN]
	var direction := -1 if key in [KEY_LEFT,KEY_UP] else 1
	var zone := ZONES.find(slot.zone)
	var grid: GridContainer = _grids[slot.zone]
	var column := slot.get_index()%grid.columns
	var next := slot.get_index()+direction*(grid.columns if vertical else 1)
	var count := grid.get_child_count()
	if next>=count and vertical and next-column<count: next = count-1
	if next>=0 and next<count:
		focus_slot(slot.zone,next)
		return true
	zone += direction
	while zone>=0 and zone<ZONES.size():
		grid = _grids[ZONES[zone]]
		count = grid.get_child_count()
		if count>0:
			next = 0 if direction>0 else count-1
			if vertical:
				next = mini(next-next%grid.columns+mini(column,grid.columns-1),count-1)
			focus_slot(ZONES[zone],next)
			return true
		zone += direction
	return false

func _contains(item: Control, point: Vector2) -> bool:
	return Rect2(Vector2.ZERO,item.size).has_point(item.get_global_transform_with_canvas().affine_inverse()*point)

func highlight(target: String) -> void:
	for zone in ZONES:
		var style: StyleBoxFlat = _zones[zone].get_theme_stylebox("panel")
		style.bg_color = Color("7853219a") if zone==target else MAT
		style.border_color = Ui.GOLD if zone==target else Ui.LINE
