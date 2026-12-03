@tool
extends EditorPlugin
## EgoProMaker EditorPlugin — 为 Godot 4.7 注入 EraScript (.ers/.erc/.erk) 与 Lua (.lua) 文件显示、语法高亮及类 RPG Maker 主屏工作台

const TEXT_EXTENSIONS_SETTING := "docks/filesystem/textfile_extensions"
const REQUIRED_EXTENSIONS: PackedStringArray = ["ers", "erc", "erk", "lua", "puml", "uml", "uxml", "ess", "uss", "ydk", "conf"]

var _era_highlighter: EraScriptSyntaxHighlighter
var _lua_highlighter: LuaSyntaxHighlighter
var _main_panel: EgoProMakerDock


func _enter_tree() -> void:
	_era_highlighter = EraScriptSyntaxHighlighter.new()
	_lua_highlighter = LuaSyntaxHighlighter.new()
	var script_editor: ScriptEditor = EditorInterface.get_script_editor()
	if script_editor != null:
		script_editor.register_syntax_highlighter(_era_highlighter)
		script_editor.register_syntax_highlighter(_lua_highlighter)
		if not script_editor.editor_script_changed.is_connected(_on_editor_script_changed):
			script_editor.editor_script_changed.connect(_on_editor_script_changed)

	_main_panel = EgoProMakerDock.new()
	_main_panel.name = "EgoProMakerWorkspace"
	EditorInterface.get_editor_main_screen().add_child(_main_panel)
	_make_visible(false)
	call_deferred("_ensure_textfile_extensions")


func _exit_tree() -> void:
	var script_editor: ScriptEditor = EditorInterface.get_script_editor()
	if script_editor != null:
		if script_editor.editor_script_changed.is_connected(_on_editor_script_changed):
			script_editor.editor_script_changed.disconnect(_on_editor_script_changed)
		if _era_highlighter != null:
			script_editor.unregister_syntax_highlighter(_era_highlighter)
		if _lua_highlighter != null:
			script_editor.unregister_syntax_highlighter(_lua_highlighter)

	if is_instance_valid(_main_panel):
		_main_panel.queue_free()
		_main_panel = null


func _has_main_screen() -> bool:
	return true


func _make_visible(visible_state: bool) -> void:
	if is_instance_valid(_main_panel):
		_main_panel.visible = visible_state
		if visible_state:
			_main_panel.refresh_workspace()


func _get_plugin_name() -> String:
	return "EgoProMaker"


func _get_plugin_icon() -> Texture2D:
	return EditorInterface.get_editor_theme().get_icon("Script", "EditorIcons")


func _ensure_textfile_extensions() -> void:
	var settings: EditorSettings = EditorInterface.get_editor_settings()
	if settings == null or not settings.has_setting(TEXT_EXTENSIONS_SETTING):
		return

	var current_raw: Variant = settings.get_setting(TEXT_EXTENSIONS_SETTING)
	var current_str: String = String(current_raw)
	var parts: PackedStringArray = current_str.split(",", false)
	var existing: Dictionary = {}
	for p in parts:
		existing[p.strip_edges().to_lower()] = true

	var changed: bool = false
	for ext in REQUIRED_EXTENSIONS:
		if not existing.has(ext):
			parts.append(ext)
			existing[ext] = true
			changed = true

	if changed:
		var updated: String = ",".join(parts)
		settings.set_setting(TEXT_EXTENSIONS_SETTING, updated)
		var fs: EditorFileSystem = EditorInterface.get_resource_filesystem()
		if fs != null and not fs.is_scanning():
			fs.scan()


func _on_editor_script_changed(script_res: Script) -> void:
	if script_res == null:
		return
	var rpath: String = script_res.resource_path.to_lower()
	_apply_highlighter_for_path(rpath)


func _apply_highlighter_for_path(rpath: String) -> void:
	var script_editor: ScriptEditor = EditorInterface.get_script_editor()
	if script_editor == null:
		return
	var current_editor: ScriptEditorBase = script_editor.get_current_editor()
	if current_editor == null:
		return
	var base_ed: Control = current_editor.get_base_editor()
	if not (base_ed is CodeEdit):
		return
	var code_ed: CodeEdit = base_ed as CodeEdit
	if rpath.ends_with(".ers") or rpath.ends_with(".erc") or rpath.ends_with(".erk"):
		code_ed.syntax_highlighter = _era_highlighter._create()
	elif rpath.ends_with(".lua"):
		code_ed.syntax_highlighter = _lua_highlighter._create()
