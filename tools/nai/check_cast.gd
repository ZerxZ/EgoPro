extends SceneTree

## 离线核对随包发出的整套立绘。剧情检查只会走到剧本实际使用的表情。
const REACTIONS := ["normal","smile","happy","excited","serious","confident","proud","smirk",
	"blush","shy","flustered","surprised","shocked","sad","annoyed","angry"]
const HOME := ["shiori","hayate","harbor_collector","family_daughter",
	"tushan_qingzhi","tushan_feiying","tushan_ruotao"]
const DRAGONS := ["ryugu_aori","ryugu_aone","ryugu_aoya"]
var _seen := {}
var _failures := 0

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 1 or not DirAccess.dir_exists_absolute(args[0]):
		printerr("Usage: -- CONTENT_DIRECTORY")
		quit(2)
		return
	var star := args[0].path_join("projects/starcity/art")
	var mod := args[0].path_join("mods/ryugu_sisters/art")
	for id in HOME:
		_set_of(star,id)
	for id in DRAGONS:
		_set_of(mod,id)
		_check(mod.path_join("scenes/"+id+"_full.webp"),true)
	_set_of(mod,"ryugu_aoya","stream")
	for special in ["ryugu_aori/default/brick_panic","ryugu_aone/default/yandere","ryugu_aoya/stream/stream_caught"]:
		_check(mod.path_join("actors/"+special+".webp"))
	if _failures == 0:
		print("CAST ASSETS OK / ", _seen.size(), " distinct transparent WebP portraits")
	quit(1 if _failures else 0)

func _set_of(folder: String, id: String, look := "default") -> void:
	for face in REACTIONS:
		var file := "actors/%s/%s/%s.webp" % [id,look,face]
		if face == "normal" and look == "default" and id not in ["shiori","hayate"]:
			file = "scenes/%s.webp" % id
		_check(folder.path_join(file))

func _check(path: String, full := false) -> void:
	if not FileAccess.file_exists(path):
		_reject(path,"missing")
		return
	var image := Image.load_from_file(path)
	if not image or image.get_size() != Vector2i(832,1216) or image.detect_alpha() == Image.ALPHA_NONE:
		_reject(path,"expected 832 x 1216 with alpha")
		return
	var fingerprint := FileAccess.get_sha256(path)
	if _seen.has(fingerprint):
		_reject(path,"same file as "+_seen[fingerprint])
		return
	_seen[fingerprint] = path
	if image.get_used_rect().size.y < 800:
		_reject(path,"missing full figure")
		return
	# 忽略发丝边缘近乎全透明的像素，与 inspect_png 使用相同阈值。
	for border in 6:
		for x in image.get_width():
			if _solid(image,x,border) or (full and _solid(image,x,image.get_height()-1-border)):
				_reject(path,"check vertical clearance")
				return
		if full:
			for y in image.get_height():
				if _solid(image,border,y) or _solid(image,image.get_width()-1-border,y):
					_reject(path,"check horizontal clearance")
					return

func _solid(image: Image, x: int, y: int) -> bool:
	return image.get_pixel(x,y).a8 >= 64

func _reject(path: String, reason: String) -> void:
	_failures += 1
	printerr(path, " / ", reason)
