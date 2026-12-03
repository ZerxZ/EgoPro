@tool
class_name EgoProMakerDock
extends Control
## EgoProMaker — Godot 4.7 内置类 RPG Maker 可视化创作工作台（EraScript .ers/.erc/.erk + OCG Lua .lua + 一键模板与试玩）

const SCAN_ROOTS: PackedStringArray = ["res://content", "res://mods"]
const SUPPORTED_EXTS: PackedStringArray = ["erc", "erk", "ers", "lua"]

var _era_highlighter: EraScriptSyntaxHighlighter
var _lua_highlighter: LuaSyntaxHighlighter

var _filter_ext: String = "all"
var _current_file_path: String = ""
var _is_dirty: bool = false
var _all_files: Array[Dictionary] = []

var _status_label: Label
var _file_tree: Tree
var _code_edit: CodeEdit
var _outline_list: ItemList
var _path_label: Label
var _save_btn: Button
var _open_script_btn: Button
var _filter_buttons: Dictionary = {}
var _create_dialog: ConfirmationDialog
var _create_name_edit: LineEdit
var _create_kind: String = "erc"
var _outline_lines: Array[int] = []


func _ready() -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	_era_highlighter = EraScriptSyntaxHighlighter.new()
	_lua_highlighter = LuaSyntaxHighlighter.new()
	_build_ui()
	refresh_workspace()


func _build_ui() -> void:
	var root_vbox := VBoxContainer.new()
	root_vbox.set_anchors_preset(Control.PRESET_FULL_RECT)
	root_vbox.add_theme_constant_override("separation", 6)
	add_child(root_vbox)

	# 1. RPG Maker 风格顶部主工具栏
	var toolbar_panel := PanelContainer.new()
	root_vbox.add_child(toolbar_panel)

	var toolbar := HBoxContainer.new()
	toolbar.add_theme_constant_override("separation", 8)
	toolbar_panel.add_child(toolbar)

	var brand := Label.new()
	brand.text = "✦ EgoProMaker  "
	brand.add_theme_font_size_override("font_size", 16)
	brand.add_theme_color_override("font_color", Color(0.98, 0.82, 0.42))
	toolbar.add_child(brand)

	_add_toolbar_btn(toolbar, "＋ 角色数据 (.erc)", func() -> void: _open_create_dialog("erc"))
	_add_toolbar_btn(toolbar, "＋ 口上事件 (.erk)", func() -> void: _open_create_dialog("erk"))
	_add_toolbar_btn(toolbar, "＋ 逻辑脚本 (.ers)", func() -> void: _open_create_dialog("ers"))
	_add_toolbar_btn(toolbar, "＋ DIY 卡脚本 (.lua)", func() -> void: _open_create_dialog("lua"))

	var sep := VSeparator.new()
	toolbar.add_child(sep)

	_add_toolbar_btn(toolbar, "⟳ 刷新工程", refresh_workspace)
	_add_toolbar_btn(toolbar, "▶ 试玩决斗场", _on_playtest_duel)
	_add_toolbar_btn(toolbar, "📦 独立制作器与打包", _on_launch_standalone_maker)

	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	toolbar.add_child(spacer)

	_status_label = Label.new()
	_status_label.text = "就绪"
	_status_label.add_theme_color_override("font_color", Color(0.65, 0.86, 0.98))
	toolbar.add_child(_status_label)

	# 2. 主体三栏工作区（左：RPG Maker 数据库与脚本树 | 中：语法高亮编辑器 | 右：事件/函数大纲）
	var hsplit_outer := HSplitContainer.new()
	hsplit_outer.size_flags_vertical = Control.SIZE_EXPAND_FILL
	hsplit_outer.split_offset = 270
	root_vbox.add_child(hsplit_outer)

	# 左侧面板
	var left_vbox := VBoxContainer.new()
	left_vbox.custom_minimum_size = Vector2(240, 0)
	left_vbox.add_theme_constant_override("separation", 6)
	hsplit_outer.add_child(left_vbox)

	var filter_row := HBoxContainer.new()
	filter_row.add_theme_constant_override("separation", 4)
	left_vbox.add_child(filter_row)
	_add_filter_btn(filter_row, "全部", "all")
	_add_filter_btn(filter_row, ".erc", "erc")
	_add_filter_btn(filter_row, ".erk", "erk")
	_add_filter_btn(filter_row, ".ers", "ers")
	_add_filter_btn(filter_row, ".lua", "lua")

	_file_tree = Tree.new()
	_file_tree.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_file_tree.hide_root = true
	_file_tree.columns = 1
	_file_tree.item_selected.connect(_on_tree_item_selected)
	_file_tree.item_activated.connect(_on_tree_item_activated)
	left_vbox.add_child(_file_tree)

	# 右半部（编辑器 + 大纲）
	var hsplit_inner := HSplitContainer.new()
	hsplit_inner.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	hsplit_inner.size_flags_vertical = Control.SIZE_EXPAND_FILL
	hsplit_inner.split_offset = -240
	hsplit_outer.add_child(hsplit_inner)

	# 中间编辑器
	var center_vbox := VBoxContainer.new()
	center_vbox.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	center_vbox.size_flags_vertical = Control.SIZE_EXPAND_FILL
	center_vbox.add_theme_constant_override("separation", 4)
	hsplit_inner.add_child(center_vbox)

	var editor_bar := HBoxContainer.new()
	editor_bar.add_theme_constant_override("separation", 8)
	center_vbox.add_child(editor_bar)

	_path_label = Label.new()
	_path_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_path_label.text = "请在左侧选择 .erc / .erk / .ers / .lua 脚本"
	_path_label.clip_text = true
	_path_label.add_theme_color_override("font_color", Color(0.92, 0.94, 0.98))
	editor_bar.add_child(_path_label)

	_save_btn = Button.new()
	_save_btn.text = "💾 保存 (Ctrl+S)"
	_save_btn.disabled = true
	_save_btn.pressed.connect(save_current_file)
	editor_bar.add_child(_save_btn)

	_open_script_btn = Button.new()
	_open_script_btn.text = "↗ 在 Godot 脚本页打开"
	_open_script_btn.disabled = true
	_open_script_btn.pressed.connect(_on_open_in_script_editor)
	editor_bar.add_child(_open_script_btn)

	_code_edit = CodeEdit.new()
	_code_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_code_edit.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_code_edit.gutters_draw_line_numbers = true
	_code_edit.gutters_draw_fold_gutter = true
	_code_edit.indent_size = 4
	_code_edit.indent_automatic = true
	_code_edit.auto_brace_completion_enabled = true
	_code_edit.highlight_current_line = true
	_code_edit.add_theme_font_size_override("font_size", 15)
	_code_edit.text_changed.connect(_on_code_text_changed)
	_code_edit.gui_input.connect(_on_code_gui_input)
	center_vbox.add_child(_code_edit)

	# 右侧大纲面板（事件 / @EVENT / @KOJO / function / chara 快速跳转）
	var right_vbox := VBoxContainer.new()
	right_vbox.custom_minimum_size = Vector2(220, 0)
	right_vbox.add_theme_constant_override("separation", 6)
	hsplit_inner.add_child(right_vbox)

	var outline_header := Label.new()
	outline_header.text = "事件与符号大纲 (点击跳转)"
	outline_header.add_theme_color_override("font_color", Color(0.96, 0.84, 0.50))
	right_vbox.add_child(outline_header)

	_outline_list = ItemList.new()
	_outline_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_outline_list.item_selected.connect(_on_outline_selected)
	right_vbox.add_child(_outline_list)

	# 3. 新建模板对话框
	_create_dialog = ConfirmationDialog.new()
	_create_dialog.title = "新建 EgoProMaker 脚本"
	_create_dialog.confirmed.connect(_on_create_confirmed)
	var dlg_vbox := VBoxContainer.new()
	dlg_vbox.custom_minimum_size = Vector2(360, 72)
	var dlg_hint := Label.new()
	dlg_hint.text = "输入文件名（不含扩展名，如 iris 或 c90000110）："
	dlg_vbox.add_child(dlg_hint)
	_create_name_edit = LineEdit.new()
	_create_name_edit.placeholder_text = "例如：iris 或 starlight_event"
	dlg_vbox.add_child(_create_name_edit)
	_create_dialog.add_child(dlg_vbox)
	add_child(_create_dialog)


func _add_toolbar_btn(parent_box: HBoxContainer, label_text: String, cb: Callable) -> void:
	var btn := Button.new()
	btn.text = label_text
	btn.pressed.connect(cb)
	parent_box.add_child(btn)


func _add_filter_btn(parent_box: HBoxContainer, label_text: String, ext_key: String) -> void:
	var btn := Button.new()
	btn.text = label_text
	btn.toggle_mode = true
	btn.button_pressed = (ext_key == "all")
	btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	btn.pressed.connect(func() -> void: _set_filter(ext_key))
	parent_box.add_child(btn)
	_filter_buttons[ext_key] = btn


func _set_filter(ext_key: String) -> void:
	_filter_ext = ext_key
	for k in _filter_buttons.keys():
		var k_str: String = String(k)
		var b: Button = _filter_buttons[k]
		b.set_pressed_no_signal(k_str == ext_key)
	_rebuild_tree()


func refresh_workspace() -> void:
	_all_files.clear()
	for root_dir in SCAN_ROOTS:
		if DirAccess.dir_exists_absolute(root_dir):
			_scan_directory(root_dir)
	_all_files.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		return String(a.get("path", "")) < String(b.get("path", ""))
	)
	_rebuild_tree()
	_status_label.text = "已索引 %d 个脚本（EraScript / Lua）" % _all_files.size()

	# 若尚未打开任何文件，默认加载第一个脚本方便预览
	if _current_file_path == "" and not _all_files.is_empty():
		var first_path: String = String(_all_files[0].get("path", ""))
		if first_path != "":
			load_file(first_path)


func _scan_directory(dir_path: String) -> void:
	var dir := DirAccess.open(dir_path)
	if dir == null:
		return
	dir.list_dir_begin()
	var entry: String = dir.get_next()
	while entry != "":
		if not entry.begins_with("."):
			var full_path: String = dir_path.path_join(entry)
			if dir.current_is_dir():
				_scan_directory(full_path)
			else:
				var ext: String = entry.get_extension().to_lower()
				if SUPPORTED_EXTS.has(ext):
					_all_files.append({
						"path": full_path,
						"file_name": entry,
						"ext": ext,
					})
		entry = dir.get_next()
	dir.list_dir_end()


func _rebuild_tree() -> void:
	_file_tree.clear()
	var root_item: TreeItem = _file_tree.create_item()
	var groups: Dictionary = {
		"erc": _file_tree.create_item(root_item),
		"erk": _file_tree.create_item(root_item),
		"ers": _file_tree.create_item(root_item),
		"lua": _file_tree.create_item(root_item),
	}
	(groups["erc"] as TreeItem).set_text(0, "📦 角色与世界数据 (.erc)")
	(groups["erk"] as TreeItem).set_text(0, "💬 角色口上与事件 (.erk)")
	(groups["ers"] as TreeItem).set_text(0, "⚙ 逻辑与规则脚本 (.ers)")
	(groups["lua"] as TreeItem).set_text(0, "🃏 OCG DIY 卡牌脚本 (.lua)")

	var counts: Dictionary = {"erc": 0, "erk": 0, "ers": 0, "lua": 0}
	for entry in _all_files:
		var ext: String = String(entry.get("ext", ""))
		if _filter_ext != "all" and ext != _filter_ext:
			continue
		if not groups.has(ext):
			continue
		var parent_node: TreeItem = groups[ext]
		var child: TreeItem = _file_tree.create_item(parent_node)
		var fpath: String = String(entry.get("path", ""))
		var rel: String = fpath.replace("res://", "")
		child.set_text(0, "[%s] %s" % [ext.to_upper(), rel])
		child.set_metadata(0, fpath)
		counts[ext] = int(counts[ext]) + 1

	for ext_key in ["erc", "erk", "ers", "lua"]:
		var g_item: TreeItem = groups[ext_key]
		var cnt: int = int(counts[ext_key])
		if _filter_ext != "all" and ext_key != _filter_ext:
			g_item.free()
		elif cnt == 0:
			var empty_child: TreeItem = _file_tree.create_item(g_item)
			empty_child.set_text(0, "（暂无文件，点击顶部 ＋ 新建）")
			empty_child.set_selectable(0, false)


func _on_tree_item_selected() -> void:
	var sel: TreeItem = _file_tree.get_selected()
	if sel == null:
		return
	var meta: Variant = sel.get_metadata(0)
	if meta is String and String(meta) != "":
		load_file(String(meta))


func _on_tree_item_activated() -> void:
	_on_open_in_script_editor()


func load_file(res_path: String) -> void:
	if not FileAccess.file_exists(res_path):
		return
	var f := FileAccess.open(res_path, FileAccess.READ)
	if f == null:
		return
	var content: String = f.get_as_text()
	f.close()

	_current_file_path = res_path
	_is_dirty = false
	var ext: String = res_path.get_extension().to_lower()
	_code_edit.syntax_highlighter = _lua_highlighter if ext == "lua" else _era_highlighter
	_code_edit.text = content
	_path_label.text = res_path
	_save_btn.disabled = false
	_open_script_btn.disabled = false
	_rebuild_outline(content, ext)


func save_current_file() -> void:
	if _current_file_path == "":
		return
	var f := FileAccess.open(_current_file_path, FileAccess.WRITE)
	if f == null:
		_status_label.text = "保存失败：" + _current_file_path
		return
	f.store_string(_code_edit.text)
	f.close()
	_is_dirty = false
	_path_label.text = _current_file_path
	_status_label.text = "已保存：" + _current_file_path.get_file()
	_rebuild_outline(_code_edit.text, _current_file_path.get_extension().to_lower())
	if Engine.is_editor_hint():
		EditorInterface.get_resource_filesystem().scan()


func _on_code_text_changed() -> void:
	if _current_file_path != "":
		_is_dirty = true
		_path_label.text = _current_file_path + " *"


func _on_code_gui_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.ctrl_pressed and event.keycode == KEY_S:
			save_current_file()
			accept_event()


func _rebuild_outline(content: String, ext: String) -> void:
	_outline_list.clear()
	_outline_lines.clear()
	var lines: PackedStringArray = content.split("\n")
	for idx in range(lines.size()):
		var trimmed: String = lines[idx].strip_edges()
		if trimmed == "" or trimmed.begins_with("//") or trimmed.begins_with("--"):
			continue
		var matched: bool = false
		if ext == "erk":
			if trimmed.begins_with("@EVENT") or trimmed.begins_with("@KOJO") or trimmed.begins_with("@CHOICE") or trimmed.begins_with("@SCENE"):
				matched = true
		elif ext == "erc":
			if trimmed.begins_with("chara ") or trimmed.begins_with("talent ") or trimmed.begins_with("item ") or trimmed.begins_with("location ") or trimmed.begins_with("deck ") or trimmed.begins_with("["):
				matched = true
		elif ext == "ers":
			if trimmed.begins_with("function ") or trimmed.begins_with("export function ") or trimmed.begins_with("class ") or trimmed.begins_with("record ") or trimmed.begins_with("enum ") or trimmed.begins_with("fn "):
				matched = true
		elif ext == "lua":
			if trimmed.begins_with("function ") or trimmed.begins_with("local function "):
				matched = true

		if matched:
			_outline_list.add_item("L%d  %s" % [idx + 1, trimmed.substr(0, 42)])
			_outline_lines.append(idx)


func _on_outline_selected(item_idx: int) -> void:
	if item_idx >= 0 and item_idx < _outline_lines.size():
		var target_line: int = _outline_lines[item_idx]
		_code_edit.set_caret_line(target_line)
		_code_edit.center_viewport_to_caret()
		_code_edit.grab_focus()


func _on_open_in_script_editor() -> void:
	if _current_file_path == "" or not Engine.is_editor_hint():
		return
	if _is_dirty:
		save_current_file()
	var res: Resource = ResourceLoader.load(_current_file_path)
	if res != null:
		EditorInterface.edit_resource(res)
		EditorInterface.set_main_screen_editor("Script")
	else:
		EditorInterface.get_resource_filesystem().scan()
		_status_label.text = "已刷新资源索引，请再次点击打开：" + _current_file_path.get_file()


func _on_playtest_duel() -> void:
	if Engine.is_editor_hint():
		EditorInterface.play_custom_scene("res://frontend/duel/duel_stage.tscn")


func _on_launch_standalone_maker() -> void:
	if Engine.is_editor_hint():
		EditorInterface.play_custom_scene("res://frontend/maker/standalone_maker.tscn")


func _open_create_dialog(kind: String) -> void:
	_create_kind = kind
	_create_name_edit.text = ""
	match kind:
		"erc":
			_create_dialog.title = "新建角色/世界数据 (.erc)"
			_create_name_edit.placeholder_text = "例如：iris（将创建于 content/data/chara/）"
		"erk":
			_create_dialog.title = "新建口上/剧情事件 (.erk)"
			_create_name_edit.placeholder_text = "例如：duel_intro（将创建于 content/kojo/）"
		"ers":
			_create_dialog.title = "新建 EraScript 逻辑脚本 (.ers)"
			_create_name_edit.placeholder_text = "例如：custom_rule（将创建于 content/scripts/）"
		"lua":
			_create_dialog.title = "新建 OCG DIY 卡牌脚本 (.lua)"
			_create_name_edit.placeholder_text = "例如：c90000110（请使用 90000001+ 原创卡号）"
	_create_dialog.popup_centered()
	_create_name_edit.grab_focus()


func _on_create_confirmed() -> void:
	var raw_name: String = _create_name_edit.text.strip_edges().get_basename()
	if raw_name == "":
		return
	var target_dir: String = "res://content/scripts"
	var template_body: String = ""
	match _create_kind:
		"erc":
			target_dir = "res://content/data/chara"
			template_body = _make_erc_template(raw_name)
		"erk":
			target_dir = "res://content/kojo/" + raw_name
			template_body = _make_erk_template(raw_name)
		"ers":
			target_dir = "res://content/scripts"
			template_body = _make_ers_template(raw_name)
		"lua":
			target_dir = "res://content/diy/script"
			template_body = _make_lua_template(raw_name)

	DirAccess.make_dir_recursive_absolute(target_dir)
	var target_path: String = target_dir.path_join(raw_name + "." + _create_kind)
	if FileAccess.file_exists(target_path):
		load_file(target_path)
		_status_label.text = "文件已存在，已打开：" + target_path
		return

	var f := FileAccess.open(target_path, FileAccess.WRITE)
	if f != null:
		f.store_string(template_body)
		f.close()
		if Engine.is_editor_hint():
			EditorInterface.get_resource_filesystem().scan()
		refresh_workspace()
		load_file(target_path)
		_status_label.text = "已创建模板：" + target_path


func _make_erc_template(id_str: String) -> String:
	return """// EgoProMaker 原创角色数据定义 (.erc)
chara %s {
    name = "%s"
    title = "原创决斗者"
    deck = "builtin:starlight_aria"
    portrait_prefix = "%s"

    base {
        stamina = 1000
        spirit = 1000
    }

    talent = ["StarlightAffinity", "Duelist"]
}
""" % [id_str, id_str.capitalize(), id_str]


func _make_erk_template(id_str: String) -> String:
	return """// EgoProMaker 原创口上/剧情事件脚本 (.erk)
@EVENT %s_intro {
    @TALK speaker="%s" expr="smile" "欢迎来到星光咖啡馆的立体决斗场！"
    @CHOICE {
        "开始切磋决斗" => "start" {
            @DO favor += 2
            @TALK speaker="%s" expr="happy" "太好了，让我看看你的新卡组吧！"
        }
        "先聊一会儿" => "chat" {
            @DO favor += 1
            @TALK speaker="%s" expr="normal" "没关系，先喝杯星光拿铁休息一下。"
        }
    }
}
""" % [id_str, id_str, id_str, id_str]


func _make_ers_template(id_str: String) -> String:
	return """// EgoProMaker EraScript 逻辑脚本 (.ers)
// 编译至零内置库 Lua 沙箱，严禁调用 os/io/debug

export function on_%s_trigger(favor: int, lp_diff: int): int {
    let bonus: int = 0
    if (favor >= 60 && lp_diff < 0) {
        bonus = 500
    }
    return bonus
}
""" % id_str


func _make_lua_template(id_str: String) -> String:
	var card_tag: String = id_str if id_str.begins_with("c") else ("c" + id_str)
	return """-- EgoProMaker 原创 DIY 卡牌脚本 (%s.lua，零版权原创卡号段 90000001+)
local s, id = GetID()
function s.initial_effect(c)
    -- 发动效果示例：回复我方 500 LP 并抽 1 张卡
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(CATEGORY_RECOVER + CATEGORY_DRAW)
    e1:SetType(EFFECT_TYPE_ACTIVATE)
    e1:SetCode(EVENT_FREE_CHAIN)
    e1:SetTarget(s.target)
    e1:SetOperation(s.activate)
    c:RegisterEffect(e1)
end

function s.target(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, CATEGORY_RECOVER, nil, 0, tp, 500)
    Duel.SetOperationInfo(0, CATEGORY_DRAW, nil, 0, tp, 1)
end

function s.activate(e, tp, eg, ep, ev, re, r, rp)
    if Duel.Recover(tp, 500, REASON_EFFECT) > 0 then
        Duel.Draw(tp, 1, REASON_EFFECT)
    end
end
""" % card_tag
