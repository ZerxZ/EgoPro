extends Node
## 只在工坊页面内复用缩图。待处理项仅记录弱引用，翻页销毁的卡位不再消耗上传带宽。

const Art := preload("res://generated/egogui/cards/card_texture.gd")
const MAX_THUMBNAILS := 36

var poll: Callable
var _waiting: Dictionary[int,WeakRef] = {}
var _recent: Dictionary[int,Art.Request] = {}

func _init() -> void:
	name = "LocalArtStream"
	set_process(false)

func reset() -> void:
	_waiting.clear()
	_recent.clear()
	set_process(false)

func read(compact: bool, code: int) -> Art.Request:
	# 两种分辨率独立排队。原图请求排在缩图前，关闭详情即可释放原图。
	var key := code if compact else -code
	var cached: Art.Request = _recent.get(code)
	if compact and cached:
		_recent.erase(code)
		_recent[code] = cached
		return cached
	if _waiting.has(key):
		var active := _waiting[key].get_ref() as Art.Request
		if active: return active
	var job := Art.Request.new()
	if cached: job.texture = cached.texture
	_waiting[key] = weakref(job)
	set_process(true)
	return job

func _process(_delta: float) -> void:
	var keys := PackedInt32Array()
	for key: int in _waiting.keys():
		if not _waiting[key].get_ref():
			_waiting.erase(key)
		elif key<0: keys.insert(0,key)
		else: keys.append(key)
	var batch: Dictionary = poll.call(keys)
	var images: Dictionary = batch.get("images",{})
	for key: int in images:
		var job := _waiting[key].get_ref() as Art.Request
		_waiting.erase(key)
		if not job: continue
		if key>0 and images[key]:
			if _recent.size()>=MAX_THUMBNAILS: _recent.erase(_recent.keys()[0])
			_recent[key] = job
		job.finish(images[key])
	if _waiting.is_empty() and not batch.get("busy",false): set_process(false)
