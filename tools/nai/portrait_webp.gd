extends SceneTree

## 离线烘焙整张透明立绘。输入为单个 PNG 或同一造型的目录，绝不覆盖原件。
func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 3 or args.size() > 4 or not args[0].is_valid_float() or not (float(args[0]) > 0 and float(args[0]) <= 1):
		printerr("Usage: -- QUALITY INPUT_PNG_OR_FOLDER OUTPUT_FOLDER [BASE_PNG]")
		quit(2)
		return
	var source := args[1].replace("\\","/")
	var target := args[2].replace("\\","/")
	var single := FileAccess.file_exists(source)
	var folder := source.get_base_dir() if single else source
	var inputs := PackedStringArray([source.get_file()]) if single else DirAccess.get_files_at(folder)
	var normal := args[3] if args.size() == 4 else folder.path_join("normal.png")
	var tasks := {}
	for file in inputs:
		if not file.ends_with(".png"): continue
		var output := target.path_join(file.trim_suffix(".png").trim_suffix(".face")+".webp")
		if tasks.has(output) or FileAccess.file_exists(output):
			printerr("Duplicate target: ",output)
			quit(2)
			return
		tasks[output] = folder.path_join(file)
	if tasks.is_empty() or DirAccess.make_dir_recursive_absolute(target) != OK:
		printerr("Check input and output: ",source," → ",target)
		quit(2)
		return
	var total := 0
	for output: String in tasks:
		var bytes := _encode(tasks[output],normal,float(args[0]))
		if bytes.is_empty():
			printerr("Failed to encode or verify ",tasks[output])
			quit(1)
			return
		var stream := FileAccess.open(output,FileAccess.WRITE)
		if not stream or not stream.store_buffer(bytes):
			printerr("Cannot save ",output)
			quit(1)
			return
		stream.close()
		total += bytes.size()
	print("WEBP OK / ",tasks.size()," / ",total," bytes / alpha verified / ",source)
	quit()

func _encode(source: String, normal: String, quality: float) -> PackedByteArray:
	var patch := source.ends_with(".face.png")
	var image := Image.load_from_file(normal if patch else source)
	if not image or image.is_empty() or image.detect_alpha() == Image.ALPHA_NONE: return []
	image.convert(Image.FORMAT_RGBA8)
	var original := image.get_data()
	if patch:
		var face := Image.load_from_file(source)
		if not face or face.get_size() != image.get_size() or not face.get_used_rect().has_area(): return []
		face.convert(Image.FORMAT_RGBA8)
		# 只更换 RGB，保留发梢、睫毛和衣服轮廓原有的半透明度。
		var pixels := original.duplicate()
		var overlay := face.get_data()
		var rect := face.get_used_rect()
		for y in range(rect.position.y,rect.end.y):
			for x in range(rect.position.x,rect.end.x):
				var i := 4 * (y * image.get_width() + x)
				var weight := overlay[i+3]
				if not weight: continue
				for channel in 3:
					pixels[i+channel] = roundi(lerpf(original[i+channel],overlay[i+channel],weight/255.0))
		image.set_data(image.get_width(),image.get_height(),false,Image.FORMAT_RGBA8,pixels)
	image.fix_alpha_edges()
	var bytes := image.save_webp_to_buffer(true,quality)
	var check := Image.new()
	if check.load_webp_from_buffer(bytes) != OK or check.get_size() != image.get_size(): return []
	check.convert(Image.FORMAT_RGBA8)
	var decoded := check.get_data()
	for i in range(3,original.size(),4):
		if original[i] != decoded[i]: return []
	return bytes
