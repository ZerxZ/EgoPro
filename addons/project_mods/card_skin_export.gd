@tool
extends EditorExportPlugin

## 按清单把原始素材写入 PCK。此目录由 .gdignore 排除在纹理和字体导入器之外。
const ROOT := "res://assets/card_skins/"
const INDEX := ROOT + "index.json"
const SOURCE := ROOT + "dataeditory/yugioh/"


func _get_name() -> String:
	return "EgoProCardSkins"


func _export_begin(_features: PackedStringArray, _debug: bool, _path: String, _flags: int) -> void:
	var original := _read_regular_file(INDEX)
	if original.is_empty():
		_reject("Missing, empty or linked manifest: " + INDEX)
		return
	var index = JSON.parse_string(original.get_string_from_utf8())
	if not index is Dictionary or not index.get("files") is Dictionary or index.files.is_empty():
		_reject("Expected a non-empty files object in " + INDEX)
		return

	# 先验证全部内容，避免后面的文件校验失败时留下半套素材。
	var verified: Dictionary[String, PackedByteArray] = {}
	var seen := {}
	for name: String in index.files:
		if not _is_allowed(name) or seen.has(name.to_lower()):
			_reject("Invalid or duplicate asset path: " + name)
			return
		seen[name.to_lower()] = true
		var bytes := _read_regular_file(SOURCE + name)
		if bytes.is_empty():
			_reject("Missing, empty or linked asset: " + name)
			return
		var hash := HashingContext.new()
		hash.start(HashingContext.HASH_SHA256)
		hash.update(bytes)
		if not index.files[name] is String or hash.finish().hex_encode() != index.files[name]:
			_reject("SHA-256 mismatch: " + name)
			return
		verified[name] = bytes

	for name: String in verified:
		add_file(SOURCE + name, verified[name], false)
	add_file(INDEX, original, false)
	print("[CardSkins] ", verified.size(), " verified assets and index.json")


func _export_file(path: String, _type: String, _features: PackedStringArray) -> void:
	# 即使导出预设包含其他散文件，本目录也只接受上面核验过的原始字节。
	if path.begins_with(ROOT):
		skip()


func _is_allowed(name: String) -> bool:
	for part in name.split("/"):
		if part.is_empty() or not part.is_valid_filename() or part != part.strip_edges():
			return false
		if part.begins_with(".") or part.ends_with("."):
			return false
	if name.begins_with("image/"):
		return name.get_extension().to_lower() in ["png", "svg"]
	return name == "font/font-list.json" or (name.begins_with("font/") and name.get_extension().to_lower() == "woff2")


func _read_regular_file(path: String) -> PackedByteArray:
	var folder := DirAccess.open("res://")
	var parts := path.trim_prefix("res://").split("/")
	for i in parts.size():
		if folder == null or folder.is_link(parts[i]):
			return PackedByteArray()
		if i < parts.size() - 1 and folder.change_dir(parts[i]) != OK:
			return PackedByteArray()
	if not folder.file_exists(parts[-1]):
		return PackedByteArray()
	return FileAccess.get_file_as_bytes(path)


func _reject(message: String) -> void:
	get_export_platform().add_message(EditorExportPlatform.EXPORT_MESSAGE_ERROR, _get_name(), message)
	# 4.7 的批量导出遇到插件错误仍可能以 0 退出。只对命令行导出在本帧末标记失败。
	for arg in OS.get_cmdline_args():
		if arg in ["--export-pack", "--export-release", "--export-debug", "--export-patch"]:
			Engine.get_main_loop().call_deferred("quit", 1)
			return
