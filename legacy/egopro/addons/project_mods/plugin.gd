@tool
extends EditorPlugin

const CardSkinExport := preload("res://addons/project_mods/card_skin_export.gd")

var _exporter: EditorExportPlugin
var _card_skins: EditorExportPlugin


func _enter_tree() -> void:
	_exporter = ProjectMods.new()
	_card_skins = CardSkinExport.new()
	add_export_plugin(_exporter)
	add_export_plugin(_card_skins)


func _exit_tree() -> void:
	remove_export_plugin(_card_skins)
	_card_skins = null
	remove_export_plugin(_exporter)
	_exporter = null


class ProjectMods extends EditorExportPlugin:
	const Reader := preload("res://addons/project_mods/ProjectModReader.cs")
	const ROOT := "res://mods"
	const CONTENT := ["data", "scripts", "localization", "portraits", "avatars", "cg", "backgrounds", "assets", "package"]
	const EXTENSIONS := ["erc", "erk", "ers", "json", "po", "csv", "tsv", "png", "jpg", "jpeg", "webp", "ogg", "wav", "ttf", "otf", "pck"]

	func _get_name() -> String:
		return "EgoProProjectMods"

	# 导出预设继续排除整个 mods 目录，避免用户安装的其他 Mod、存档或本地加载顺序混入。
	func _export_begin(_features: PackedStringArray, _debug: bool, _path: String, _flags: int) -> void:
		var root := DirAccess.open(ROOT)
		if root == null: return
		for folder in root.get_directories():
			if root.is_link(folder): continue
			var base := ROOT.path_join(folder)
			var folder_dir := DirAccess.open(base)
			if folder_dir == null: continue
			var manifest := base.path_join("mod.ers")
			if FileAccess.file_exists(manifest):
				if folder_dir.is_link("mod.ers"): continue
				if not Reader.new().ShouldBundle(FileAccess.get_file_as_string(manifest)): continue
			else:
				manifest = base.path_join("mod.json")
				if not FileAccess.file_exists(manifest) or folder_dir.is_link("mod.json"): continue
				var config = JSON.parse_string(FileAccess.get_file_as_string(manifest))
				if not config is Dictionary or config.get("bundle", false) != true: continue
			var count := 0
			for directory in CONTENT:
				var path := base.path_join(directory)
				if DirAccess.dir_exists_absolute(path) and not DirAccess.open(base).is_link(directory):
					count += _include_tree(path)
			add_file(manifest, FileAccess.get_file_as_bytes(manifest), false)
			print("[ProjectMods] ", folder, "  ", count + 1, " files")

	func _include_tree(path: String) -> int:
		var src := DirAccess.open(path)
		if src == null: return 0
		var count := 0
		for filename in src.get_files():
			if src.is_link(filename) or not filename.get_extension().to_lower() in EXTENSIONS: continue
			var file := path.path_join(filename)
			add_file(file, FileAccess.get_file_as_bytes(file), false)
			count += 1
		for child in src.get_directories():
			if not src.is_link(child) and child.to_lower() not in ["pics", "saves", "external_data", "diy", "user_data"]:
				count += _include_tree(path.path_join(child))
		return count
