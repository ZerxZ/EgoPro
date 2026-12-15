extends RefCounted

## 仅在本次隔离目录用项目原画生成 54 个独立 JPEG 样本，验证结束后统一回收。
static func prepare(editor: Control, folder: String) -> void:
	var sources := [90000332,90000319,90000209,90000109,90000321,90000309]
	for card: Dictionary in editor.cards.values():
		if card.id in [90000101,90000102,90000105,90000106,90000107,90000108] or card.has("full_art") or card.id in sources: continue
		sources.append(card.id)
		if sources.size()==54: break
	for index in sources.size():
		var card: Dictionary = editor.cards[sources[index]]
		var path := folder.path_join("pics/%d.jpg" % (90079000+index))
		if not FileAccess.file_exists(path):
			var image := (load(card.art) as Texture2D).get_image()
			image.resize(512,512,Image.INTERPOLATE_LANCZOS)
			image.save_jpg(path,0.86)

static func run(flow: Node, browser: Control) -> void:
	if flow.get_window().size==Vector2i(620,1070): return
	var stream := flow.app.current.get_node("LocalArtStream") as Node
	var scroll: ScrollContainer = browser._scroll
	var bar := scroll.get_v_scroll_bar()
	var bottom := ceili(bar.max_value-bar.page)
	var first: int = browser._selected.id
	var step := maxi(1,floori(scroll.size.y/77.0)-1)*77
	if bottom<=0:
		flow._fail("art sample did not create a scrollable list")
		return
	# 快速来回后再逐段检查。只统计滚动触发的同步工作，不计解码和 GPU 回读。
	var times: Array[int] = []
	for part in [1,2,3,4,0,1,2,3,4,0]:
		var start := Time.get_ticks_usec()
		scroll.scroll_vertical = roundi(bottom*part/4.0)
		times.append(Time.get_ticks_usec()-start)
		await flow.get_tree().process_frame
	times.sort()
	var signatures := {}
	var peak := 0
	var stops := range(0,bottom,step)
	stops.append(bottom)
	stops.append(0)
	for offset in stops:
		scroll.scroll_vertical = offset
		await flow.get_tree().process_frame
		await wait_ready(flow,stream)
		if flow.failed: return
		peak = maxi(peak,stream._recent.size())
		if browser._selected.get("id")!=first or browser._preview._code!=first or (
				offset==bottom and browser.items._cells.has(first)) or (
				offset==0 and not browser.items._cells.has(first)):
			flow._fail("local art scrolling lost the preview or failed to recycle entries")
			return
		for row in browser.items._cells.values():
			var code: int = row.card.id
			var texture: Texture2D = row._thumbnail.face.illustration()
			if code in [90079992,90079993]:
				if texture:
					flow._fail("missing artwork received a stale texture")
					return
				continue
			if not texture or texture.get_width()>384:
				flow._fail("invalid or absent thumbnail")
				return
			if offset!=0 and signatures.has(code): continue
			var signature := hash(texture.get_image().get_data())
			if signatures.get(code,signature)!=signature:
				flow._fail("same card changed after eviction")
				return
			signatures[code] = signature
	var distinct := {}
	for value in signatures.values(): distinct[value] = true
	if distinct.size()!=60 or peak>stream.MAX_THUMBNAILS:
		flow._fail("expected 60 distinct card images and a bounded thumbnail cache")
		return
	print("ART OK / unique=%d cached=%d median_us=%d worst_us=%d" % [distinct.size(),peak,roundi((times[4]+times[5])*0.5),times[-1]])

static func check_fallback(flow: Node, editor: Control, thumbnail: Texture2D) -> void:
	# 模拟翻看详情前原文件被占用，只让本次原图请求失败，不改动本机文件。
	var stream := editor.get_node("LocalArtStream")
	await wait_ready(flow,stream)
	var poll: Callable = stream.poll
	stream.poll = func(_keys): return {"images":{-90079999:null}}
	await flow._press("LocalInspect")
	stream.poll = poll
	if flow.failed: return
	var zoom: CanvasLayer = editor._zoom
	if not zoom._original.disabled or zoom._gallery.get_child(0).illustration()!=thumbnail or zoom._background.texture!=thumbnail:
		flow._fail("failed original did not preserve the current thumbnail")
		return
	await flow._press("CloseCardZoom")

static func wait_ready(flow: Node, stream: Node) -> void:
	for frame in 180:
		if not stream.is_processing(): return
		await flow.get_tree().process_frame
	flow._fail("local artwork did not settle")
