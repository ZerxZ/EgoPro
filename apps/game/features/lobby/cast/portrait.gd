extends RefCounted

## Determine horizontal face alignment from the upper silhouette once, including Mod art.
var texture: Texture2D
var anchor := 0.5
var top := 0.0
var _alpha: BitMap


func _init(path: String) -> void:
	if path.is_empty() or not ResourceLoader.exists(path):
		return
	texture = load(path) as Texture2D
	if not texture or not texture.has_alpha():
		return
	var source := texture.get_image()
	if not source or (source.is_compressed() and source.decompress() != OK):
		return
	_alpha = BitMap.new()
	_alpha.create_from_image_alpha(source, 0.24)
	var bounds := texture.get_size()
	var total := 0.0
	var samples := 0
	for row in 24:
		var y := (row + 0.5) / 80.0
		for column in range(1, 40):
			var x := column / 40.0
			if not _alpha.get_bit(int(bounds.x * x), int(bounds.y * y)):
				continue
			if samples == 0:
				top = maxf(0, y - 0.018)
			total += x
			samples += 1
	if samples:
		anchor = clampf(total / samples, 0.34, 0.66)


func bounds(center_x: float, y: float, width: float) -> Rect2:
	var height := width * texture.get_height() / texture.get_width()
	return Rect2(center_x - width * anchor, y - height * top, width, height)


func covers(rect: Rect2, point: Vector2) -> bool:
	if not rect.has_point(point):
		return false
	var pixel := (point - rect.position) / rect.size * texture.get_size()
	return not _alpha or _alpha.get_bit(int(pixel.x), int(pixel.y))
