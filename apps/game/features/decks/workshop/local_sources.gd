extends "res://generated/egogui/decks/editor_sheet.gd"
## 仅编辑本轮排序，不直接读盘。保存后才让宿主按顺序读取启用的卡库。

signal applied(result: Dictionary)

const Folder := preload("res://generated/starcity/art/icons/folder-open.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const COVERS := {
	"mdpro": "res://generated/starcity/art/cards/90000102.png",
	"ygopro": "res://generated/starcity/art/cards/90000101.png",
	"ygopro2": "res://generated/starcity/art/cards/90000332.png",
	"ygopromobile": "res://generated/starcity/art/cards/90000209.png"
}

var _request: Callable
var _status: Label
var _additions: HBoxContainer
var _save: Button
var _none: Button
var _stop: Button
var _poll := Timer.new()
var _needs_grant := -1
var rows: Array = []

func setup(text: Dictionary, request: Callable) -> void:
	name = "LocalSources"
	_request = request
	open_sheet(text,"workshop.sources_title","SourcesBack")
	_back.get_parent().get_child(0).add_theme_color_override("font_color",Ui.CYAN)
	var state := _edit("open")
	var mobile := _mobile_index(state.get("rows",[]))>=0
	var guide := Skylight.label(words["workshop.sources_mobile" if mobile else "workshop.sources_hint"],20,Ui.PAPER)
	guide.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(guide)
	body.move_child(guide,1)
	_additions = Skylight.row(body,12)
	var directory := Ui.button(_additions,"LocalDirectory",words["workshop.local_directory"],false,true)
	directory.icon = Folder
	directory.pressed.connect(_pick.bind(directory.text,true))
	var file := Ui.button(_additions,"LocalChoose",words["workshop.local_choose"],false,true)
	file.icon = Book
	file.pressed.connect(_pick.bind(file.text,false))
	_status = Skylight.label("",18,Ui.MUTED)
	_status.name = "SourceState"
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status.custom_minimum_size.y = 48
	_status.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	body.add_child(_status)
	var actions := Skylight.row(body,12)
	_none = Ui.button(actions,"SourceNone",words["workshop.sources_none"],false,true)
	_none.pressed.connect(_disable_all)
	_save = Ui.button(actions,"SourceApply",words["workshop.sources_apply"],true,true)
	_save.pressed.connect(_apply)
	_stop = Ui.button(actions,"LocalCancel",words["common.cancel"],false,true)
	_stop.pressed.connect(_stop_reading)
	for button in [_save,_none,_stop]: button.custom_minimum_size.y = 55
	_poll.wait_time = 0.1
	_poll.timeout.connect(_check)
	add_child(_poll)
	_show_rows(state,-1)

func _mobile_index(items: Array) -> int:
	for i in items.size():
		if items[i].client=="ygopromobile": return i
	return -1

func _edit(command: String, index := 0, path := "") -> Dictionary:
	return _request.call("local_sources",index,command,path)

func _show_rows(state: Dictionary, focus: int) -> void:
	_busy(false)
	if state.has("rows"): rows = state.rows
	_back.text = words["workshop.back" if state.get("configured",false) else "workshop.sources_later"]
	for item in content.get_children():
		content.remove_child(item)
		item.queue_free()
	var rank := 0
	content.add_theme_constant_override("separation",6 if rows.size()>3 else 12)
	for i in rows.size():
		if rows[i].enabled:
			if focus<0: focus = i
			rank += 1
		_row(rows[i],i,rank)
	_save.text = words["workshop.sources_apply" if rank>0 else "workshop.sources_save"]
	var mobile := _mobile_index(rows)
	_needs_grant = mobile if mobile>=0 and rows[mobile].enabled and not rows[mobile].assigned else -1
	if _needs_grant>=0: _save.text = words["workshop.sources_grant_apply"]
	_none.disabled = rank==0
	var key: String = state.get("error","workshop.sources_deferred" if state.get("deferred",false) else "workshop.sources_note")
	_status.text = words.get(key,words["workshop.local_invalid"])
	_status.add_theme_color_override("font_color",Ui.WARNING if state.has("error") else Ui.MUTED)
	_fit_sheet()
	if rows.is_empty(): return
	_reveal(find_child("SourceToggle_"+str(clampi(focus,0,rows.size()-1)),true,false))

func _reveal(target: Control) -> void:
	# 容器换序后高度在下一次布局时才确定。连续添加、取消或保存时旧按钮可能已离树。
	await get_tree().process_frame
	await get_tree().process_frame
	if not is_instance_valid(target) or not target.is_visible_in_tree() or not _poll.is_stopped(): return
	target.grab_focus()
	(content.get_parent() as ScrollContainer).ensure_control_visible(target)

func _row(source: Dictionary, index: int, rank: int) -> void:
	var live: bool = source.enabled
	var first := live and rank==1
	var compact := rows.size()>3
	var padding := 5 if compact else 8
	var panel := Ui.plate(content,Ui.INK,padding)
	if first: panel.add_theme_stylebox_override("panel",Ui.panel(Color("12364e"),padding,Ui.CYAN))
	var layout := BoxContainer.new()
	layout.add_theme_constant_override("separation",9)
	panel.add_child(layout)
	var row := Skylight.row(layout,9)
	Skylight.fill(row)
	row.custom_minimum_size.y = (68 if rows.size()==4 else 52) if compact else 82
	var number := Skylight.label("%02d" % rank if live else "–",25,Ui.GOLD if first else Ui.MUTED)
	number.custom_minimum_size.x = 42
	number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	row.add_child(number)
	var art := TextureRect.new()
	art.custom_minimum_size.x = 110 if compact else 135
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	if COVERS.has(source.client):
		var cover := AtlasTexture.new()
		cover.atlas = CardTexture.read(COVERS[source.client],true)
		var pixels := cover.atlas.get_size()
		cover.region = Rect2(0,0,pixels.x,pixels.y*(0.66 if source.client=="mdpro" else 0.84))
		art.texture = cover
	else:
		art.texture = Folder
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		art.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		art.custom_minimum_size.y = 32
		art.modulate = Ui.CYAN
	row.add_child(art)
	var info := Skylight.column(row,0 if compact else 3)
	Skylight.fill(info)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	var title: String = source.label if source.client.is_empty() else words["workshop.local_"+source.client]
	var caption := Skylight.label(title,20 if compact else 23,Ui.PAPER)
	caption.tooltip_text = title
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(caption)
	var status: String = source.status
	if status=="off": status = "pending"
	if status=="pending" and source.client.is_empty(): status = "custom"
	var mobile: bool = source.client=="ygopromobile"
	var detail: String = words["workshop.sources_"+status].format(source)
	if mobile and not source.assigned: detail = words["workshop.sources_authorize"]
	if mobile and status=="missing": detail = words["workshop.sources_regrant"]
	if source.assigned and not source.client.is_empty():
		detail = source.label if status=="pending" else detail+"  ·  "+source.label
	var tint := Ui.WARNING if status in ["missing","limit"] else Ui.MUTED
	var meta := Skylight.label(detail,16 if compact else 17,tint)
	meta.tooltip_text = detail
	meta.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(meta)
	if not live:
		info.modulate.a = 0.64
		art.modulate.a = 0.42
	var actions := Skylight.row(layout,9)
	actions.alignment = BoxContainer.ALIGNMENT_END
	if not source.client.is_empty():
		_directory_buttons(actions,index,title,mobile,source.assigned)
	else:
		var remove := Ui.button(actions,"SourceRemove_"+str(index),words["workshop.sources_remove"])
		remove.custom_minimum_size = Vector2(114,50)
		remove.accessibility_name = remove.text+" "+title
		remove.pressed.connect(_change.bind("remove",index))
	var toggle := Ui.button(actions,"SourceToggle_"+str(index),words["workshop.sources_on" if live else "workshop.sources_off"],live)
	toggle.accessibility_name = title+" "+toggle.text
	toggle.custom_minimum_size = Vector2(102,50)
	toggle.pressed.connect(_change.bind("toggle",index))
	if rows.size()==1: return
	for action: String in ["up","down"]:
		var button := Ui.button(actions,"Source"+action.capitalize()+"_"+str(index),"↑" if action=="up" else "↓")
		button.custom_minimum_size = Vector2(52,50)
		button.add_theme_font_size_override("font_size",25)
		button.tooltip_text = words["workshop.sources_"+action]
		button.accessibility_name = button.tooltip_text+" "+title
		button.disabled = (action=="up" and index==0) or (action=="down" and index==rows.size()-1)
		button.pressed.connect(_change.bind(action,index))

func _directory_buttons(row: Control, index: int, title: String, mobile: bool, assigned: bool) -> void:
	var key := "change" if assigned else ("grant" if mobile else "directory")
	var folder := Ui.button(row,"SourceDirectory_"+str(index),words["workshop.sources_"+key])
	folder.custom_minimum_size = Vector2(114,50)
	folder.icon = Folder
	folder.tooltip_text = words["workshop.sources_authorize"] if mobile else words["workshop.sources_folder_hint"].format({"client":title})
	folder.accessibility_name = title+" "+folder.text
	folder.pressed.connect(_pick.bind(folder.tooltip_text,true,index))
	if not assigned: return
	key = "forget" if mobile else "reset"
	var reset := Ui.button(row,"SourceReset_"+str(index),words["workshop.sources_"+key])
	reset.custom_minimum_size = Vector2(66,50)
	reset.tooltip_text = words["workshop.sources_"+key+"_hint"]
	reset.accessibility_name = title+" "+reset.tooltip_text
	reset.pressed.connect(_change.bind("reset",index))

func _change(command: String, index: int) -> void:
	var next := index+1 if command=="down" else (index-1 if command=="up" else index)
	_show_rows(_edit(command,index),next)

func add_file(path: String) -> void:
	_show_rows(_edit("add",0,path),rows.size())

func set_directory(path: String, index: int, apply_after := false) -> void:
	var result := _edit("directory",index,path)
	_show_rows(result,index)
	if apply_after and not result.has("error"): _apply()

func _pick(title: String, folder: bool, index := -1, apply_after := false) -> void:
	var picker := FileDialog.new()
	picker.title = title
	picker.access = FileDialog.ACCESS_FILESYSTEM
	picker.file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILES
	picker.use_native_dialog = true
	if index>=0: picker.dir_selected.connect(set_directory.bind(index,apply_after))
	elif folder: picker.dir_selected.connect(add_file)
	else:
		picker.add_filter("*.cdb",title)
		picker.files_selected.connect(func(paths: PackedStringArray):
			var result: Dictionary
			for path in paths:
				result = _edit("add",0,path)
				if result.has("error"): break
			if not result.is_empty(): _show_rows(result,99))
	(picker.dir_selected if folder else picker.files_selected).connect(picker.queue_free.unbind(1))
	picker.canceled.connect(picker.queue_free)
	add_child(picker)
	picker.popup_centered_ratio(0.8)

func _disable_all() -> void:
	var state := _edit("none")
	_show_rows(state,0)
	_apply()

func _busy(loading: bool) -> void:
	_additions.visible = not loading
	_stop.visible = loading
	_none.visible = not loading
	_save.visible = not loading
	content.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED if loading else Control.MOUSE_BEHAVIOR_INHERITED
	content.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if loading else Control.FOCUS_BEHAVIOR_INHERITED
	if loading:
		_stop.grab_focus()
		_status.text = words["workshop.local_loading"]
		_status.add_theme_color_override("font_color",Ui.CYAN)

func _apply() -> void:
	if _needs_grant>=0:
		_pick(words["workshop.sources_authorize"],true,_needs_grant,true)
		return
	var result := _edit("apply")
	if result.has("error"):
		_show_rows(result,0)
		return
	_busy(true)
	_poll.start()

func _stop_reading() -> void:
	_poll.stop()
	_show_rows(_edit("stop"),0)

func _check() -> void:
	var result: Dictionary = _request.call("local_state",0,"","")
	if result.get("state","")=="loading": return
	_poll.stop()
	if result.has("error"): _show_rows(result,0)
	else: applied.emit(result)

func close() -> void:
	_poll.stop()
	_request.call("local_cancel",0,"","")
	super.close()

func _fit_sheet() -> void:
	var narrow := size.x<1030
	var height := mini(1000,420+rows.size()*160) if narrow else mini(716,402+rows.size()*106)
	_panel.custom_minimum_size = Vector2(990,height).min(size-Vector2(54,60))
	for panel in content.get_children():
		var layout := panel.get_child(0) as BoxContainer
		layout.vertical = narrow
		for button in layout.get_child(1).get_children():
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL if narrow else Control.SIZE_FILL
