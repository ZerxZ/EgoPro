extends Node
## 只在当前页面内复用缩图。待处理项仅记录弱引用，卡位换绑后可取消无人查看的旧图。

const Art := preload("card_texture.gd")
const LocalPrint := preload("local_print.gd")
const MAX_THUMBNAILS := 36
const MAX_BATCH := 128
const DESKTOP_BYTES := 16 << 20
const MOBILE_BYTES := 6 << 20

var poll: Callable
var _waiting: Dictionary[int,WeakRef] = {}
var _recent: Dictionary[int,Art.Request] = {}
var _live: Dictionary[int,WeakRef] = {}
var _budget: int
var _cached_bytes := 0

func _init(mobile := OS.has_feature("mobile")) -> void:
	name = "LocalArtStream"
	_budget = MOBILE_BYTES if mobile else DESKTOP_BYTES
	set_process(false)

func _enter_tree() -> void:
	LocalPrint.bind_windows(get_tree().root.get_meta("local_art_windows",{}))

func reset() -> void:
	_waiting.clear()
	_live.clear()
	_release_cache()
	set_process(false)

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_OS_MEMORY_WARNING:
		_release_cache()

func _release_cache() -> void:
	_recent.clear()
	_cached_bytes = 0

func read(compact: bool, code: int) -> Art.Request:
	# 两种分辨率独立排队。原图请求排在缩图前，关闭详情即可释放原图。
	var key := code if compact else -code
	# 超过缓存预算时，仍在牌盘上的卡位继续持有缩图。用弱引用避免为同一张图重复上传。
	var cached := _live[code].get_ref() as Art.Request if _live.has(code) else null
	if compact and cached:
		if _recent.erase(code): _recent[code] = cached
		return cached
	if _waiting.has(key):
		var active := _waiting[key].get_ref() as Art.Request
		if active: return active
	var job := Art.Request.new()
	if cached: job.texture = cached.texture
	_waiting[key] = weakref(job)
	set_process(true)
	return job

static func _weight(texture: Texture2D) -> int:
	# 保守按 RGBA8 和完整 mip 链估算，不回读 GPU 图像。
	var width := texture.get_width()
	var height := texture.get_height()
	var pixels := width*height
	while width>1 or height>1:
		width = maxi(1,width>>1)
		height = maxi(1,height>>1)
		pixels += width*height
	return pixels*4

func _remember(code: int, job: Art.Request, texture: Texture2D) -> void:
	if _live.size()>=MAX_BATCH:
		for id: int in _live.keys():
			if not _live[id].get_ref(): _live.erase(id)
	_live[code] = weakref(job)
	var cost := _weight(texture)
	if cost>_budget: return
	while _recent.size()>=MAX_THUMBNAILS or _cached_bytes+cost>_budget:
		var oldest: int = _recent.keys()[0]
		_cached_bytes -= _weight(_recent[oldest].texture)
		_recent.erase(oldest)
	_recent[code] = job
	_cached_bytes += cost

func _process(_delta: float) -> void:
	var keys := PackedInt32Array()
	for key: int in _waiting.keys():
		if not _waiting[key].get_ref():
			_waiting.erase(key)
		elif key<0: keys.insert(0,key)
		elif keys.size()<MAX_BATCH: keys.append(key)
	# 原图排在队首，过量请求保留在等待表，否则桥接会拒绝整批。
	if keys.size()>MAX_BATCH: keys.resize(MAX_BATCH)
	var batch: Dictionary = poll.call(keys)
	var images: Dictionary = batch.get("images",{})
	for key: int in images:
		if not _waiting.has(key): continue
		var job := _waiting[key].get_ref() as Art.Request
		_waiting.erase(key)
		if not job: continue
		if key>0 and images[key]: _remember(key,job,images[key])
		job.finish(images[key])
	# 上传批次仅传递一次。立即释放跨语言字典留存的强引用，让纹理跟随卡位和缓存回收。
	images.clear()
	if _waiting.is_empty() and not batch.get("busy",false): set_process(false)
