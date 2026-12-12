extends SceneTree

## 用无素材的空工程挂载已经导出的 PCK，避免本地源文件掩盖漏包。
## godot --headless --path <空工程> --script <本脚本绝对路径> -- <PCK绝对路径> <源码index.json绝对路径>
const ROOT := "res://assets/card_skins/"
const INDEX := ROOT + "index.json"
const SOURCE := ROOT + "dataeditory/yugioh/"


func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or not args[0].is_absolute_path() or not args[1].is_absolute_path():
		_fail("Expected -- <absolute PCK path> <absolute source index.json path>")
		return
	if DirAccess.dir_exists_absolute(ROOT):
		_fail("Run with --path pointing to a separate project without local card skins.")
		return
	var source := FileAccess.get_file_as_bytes(args[1])
	var index = JSON.parse_string(source.get_string_from_utf8())
	if not index is Dictionary or not index.get("files") is Dictionary or index.files.is_empty():
		_fail("Invalid source manifest")
		return
	if not ProjectSettings.load_resource_pack(args[0]):
		_fail("Unable to mount " + args[0])
		return
	if not FileAccess.file_exists(INDEX) or FileAccess.get_file_as_bytes(INDEX) != source:
		_fail("Missing or altered manifest in PCK")
		return
	var expected := {INDEX: true}
	for name: String in index.files:
		var path := SOURCE + name
		if not FileAccess.file_exists(path) or FileAccess.get_sha256(path) != index.files[name]:
			_fail("Missing or altered asset in PCK: " + name)
			return
		expected[path] = true
	var unexpected := _check_contents(ROOT, expected)
	if not unexpected.is_empty():
		_fail("Unexpected or inaccessible entry in PCK: " + unexpected)
		return
	if not expected.is_empty():
		_fail("PCK directory missing entry: " + str(expected.keys()[0]))
		return
	print("[CardSkinSmoke] PASS ", index.files.size(), " SHA-256 checks, original manifest, no extra files")
	quit(0)


func _check_contents(path: String, expected: Dictionary) -> String:
	var folder := DirAccess.open(path)
	if folder == null:
		return path
	folder.include_hidden = true
	for file in folder.get_files():
		var key := path.path_join(file)
		if not expected.erase(key):
			return key
	for child in folder.get_directories():
		var failure := _check_contents(path.path_join(child), expected)
		if not failure.is_empty():
			return failure
	return ""


func _fail(message: String) -> void:
	printerr("[CardSkinSmoke] FAIL ", message)
	quit(1)
