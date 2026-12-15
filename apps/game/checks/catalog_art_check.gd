extends RefCounted

const Stream := preload("res://generated/egogui/cards/local_art_stream.gd")
const LocalPrint := preload("res://generated/egogui/cards/local_print.gd")

## 仅在本次隔离目录用项目原画生成样本，验证结束后统一回收。最后两张怪兽区样本故意缺图。
static func prepare(editor: Control, folder: String, spell_count := 54) -> void:
	for i in 6:
		var source: int = [102,101,108,105,106,107][i]
		var base := folder.path_join("pics").path_join(str(90079999-i))
		if FileAccess.file_exists(base+".jpg") or FileAccess.file_exists(base+".png"): continue
		var art := (load("res://generated/starcity/art/cards/90000%d.png" % source) as Texture2D).get_image()
		art.resize(360,360,Image.INTERPOLATE_LANCZOS)
		if i==0 and spell_count==54:
			# 模拟整卡来源，亮色外框若渗进画窗，在缩图和放大图都能立即看出。
			var sheet := Image.create_empty(500,700,false,art.get_format())
			sheet.fill(Color("e62494"))
			sheet.blit_rect(art,Rect2i(0,0,360,360),Vector2i(70,140))
			art = sheet
		if i==0: art.save_png(base+".png")
		else: art.save_jpg(base+".jpg")
	if not spell_count: return
	var sources := [90000332,90000319,90000209,90000109,90000321,90000309]
	for card: Dictionary in editor.cards.values():
		if card.id in [90000101,90000102,90000105,90000106,90000107,90000108] or card.has("full_art") or card.id in sources: continue
		sources.append(card.id)
		if sources.size()>=spell_count: break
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
	var peak_bytes := 0
	var stops := range(0,bottom,step)
	stops.append(bottom)
	stops.append(0)
	for offset in stops:
		scroll.scroll_vertical = offset
		await flow.get_tree().process_frame
		await wait_ready(flow,stream)
		if flow.failed: return
		peak = maxi(peak,stream._recent.size())
		var used := 0
		for job in stream._recent.values(): used += Stream._weight(job.texture)
		if used!=stream._cached_bytes or used>stream._budget:
			flow._fail("thumbnail byte count drifted or exceeded the cache budget")
			return
		peak_bytes = maxi(peak_bytes,used)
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
			if not texture or maxi(texture.get_width(),texture.get_height())>384:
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
	if not _mobile_cache(browser.items._cells[first]._thumbnail.face.illustration()):
		flow._fail("mobile cache exceeded budget, lost priority or stalled with more than 128 requests")
		return
	print("ART OK / unique=%d cached=%d estimated_bytes=%d median_us=%d worst_us=%d" % [
		distinct.size(),peak,peak_bytes,roundi((times[4]+times[5])*0.5),times[-1]])

# 桌面只模拟缓存策略和批次交接，复用同一纹理引用，避免额外解码或写盘。
static func _mobile_cache(texture: Texture2D) -> bool:
	var stream := Stream.new(true)
	var requests := []
	for code in range(1,Stream.MAX_BATCH+2):
		requests.append(stream.read(true,code))
	var detail := stream.read(false,1)
	var batches: Array[PackedInt32Array] = []
	stream.poll = func(keys: PackedInt32Array):
		batches.append(keys)
		var images := {}
		for key: int in keys: images[key] = texture
		return {"images":images}
	stream._process(0.0)
	stream._process(0.0)
	var ok: bool = batches.size()==2 and batches[0].size()==Stream.MAX_BATCH and batches[0][0]==-1 and (
		not detail.pending and not stream.is_processing() and stream._waiting.is_empty() and
		stream._cached_bytes>0 and stream._cached_bytes<=Stream.MOBILE_BYTES and
		stream._recent.size()<Stream.MAX_THUMBNAILS and not stream._recent.has(1) and
		stream.read(true,1)==requests[0])
	stream.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	ok = ok and stream._cached_bytes==0 and stream._recent.is_empty() and requests[0].texture==texture
	stream.reset()
	ok = ok and stream.read(true,1)!=requests[0]
	stream.free()
	return ok

static func check_fallback(flow: Node, editor: Control, thumbnail: Texture2D) -> void:
	if not thumbnail is LocalPrint or thumbnail.get_width()!=thumbnail.get_height() or (
			LocalPrint.original(thumbnail).get_height()!=384 or thumbnail.region.position.y<76):
		flow._fail("external print did not preserve its source and square art window")
		return
	# 模拟翻看详情前原文件被占用，只让本次原图请求失败，不改动本机文件。
	var stream := editor.get_node("LocalArtStream")
	await wait_ready(flow,stream)
	var poll: Callable = stream.poll
	stream.poll = func(_keys): return {"images":{-90079999:null}}
	await flow._press("LocalInspect")
	stream.poll = poll
	if flow.failed: return
	var zoom: CanvasLayer = editor._zoom
	var projected: Dictionary = zoom._gallery.get_child(0)._card
	if projected.effects.size()!=2 or projected.get("local_note","").is_empty() or not projected.description.contains("①"):
		flow._fail("explicit local paragraphs were lost or original text was replaced")
		return
	if not zoom._original.disabled or not zoom._adjust.disabled or (
			zoom._gallery.get_child(0).illustration()!=thumbnail or zoom._background.texture!=thumbnail):
		flow._fail("failed original did not preserve the current thumbnail")
		return
	await flow._press("CloseCardZoom")
	if "01e-cdb-window" in flow.shot_names and not flow.failed:
		await flow._press("LocalInspect")
		await wait_ready(flow,stream)
		if not flow.failed: await preload("art_window_check.gd").run(flow,editor._zoom,thumbnail)

static func wait_ready(flow: Node, stream: Node) -> void:
	for frame in 180:
		if not stream.is_processing(): return
		await flow.get_tree().process_frame
	flow._fail("local artwork did not settle")
