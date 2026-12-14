extends SceneTree
## 用示例工程与真实桥接校验原画编号、纹理解码、缩略图与显存缓存淘汰。


func _initialize() -> void:
	_run.call_deferred()


func _verify(cache: Node, bridge: Node, code: int) -> bool:
	var card: Dictionary = bridge.get_card_detail(code)
	var path: String = card.get("art_path", "")
	if path.get_file() != str(code) + ".png": return false
	var image := Image.load_from_file(path)
	if image == null or image.is_empty() or image.get_width() != image.get_height(): return false
	var texture: Texture2D = cache.get_card_art(code, path, card.type, card.attribute)
	return texture.get_width() == image.get_width() and texture == cache.get_card_art(code, path)


func _run() -> void:
	var bridge := root.get_node("BackendBridge")
	var cache := root.get_node("CardTextureCache")
	var cards := range(101, 111) + range(201, 216) + range(301, 311) + range(313, 323) + range(325, 335) + range(337, 341)
	for suffix: int in cards:
		if not _verify(cache, bridge, 90000000 + suffix):
			push_error("示例卡图缺失或解码失败 " + str(suffix))
			quit(1)
			return
		if cache._art_bytes > cache.DESKTOP_ART_BYTES:
			push_error("卡图缓存超出桌面预算")
			quit(1)
			return
		await process_frame
	cache.clear_art_cache()
	cache._is_mobile = true
	var card: Dictionary = bridge.get_card_detail(90000301)
	var small: Texture2D = cache.get_card_art(90000301, card.art_path)
	if small.get_width() > cache.MOBILE_MAX_ART_DIM or cache._art_cache.size() != 1:
		push_error("移动端卡图缩放或清理失败")
		quit(1)
		return
	print("Starter art UI smoke OK / ", cards.size(), " originals / mobile ", small.get_width())
	quit(0)
