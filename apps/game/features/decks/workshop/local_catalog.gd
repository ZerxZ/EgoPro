extends RefCounted
## 浏览页只持有可见区域附近的结果。牌盘按实际入组编号取卡，图片只在需要绘制时索取。

var _page: Control
var _edit: Callable
var _art := preload("local_art_stream.gd").new()
var _automatic := Timer.new()
var client := ""

func bind(page: Control, edit: Callable, poll: Callable) -> void:
	_page = page
	_edit = edit
	_art.poll = poll
	page.add_child(_art)
	_automatic.wait_time = 0.1
	_automatic.timeout.connect(_check)
	page.add_child(_automatic)

func start() -> void:
	if not _page.is_inside_tree() or _page.is_queued_for_deletion(): return
	var result := request("local_start",0,"","")
	match result.get("state",""):
		"unsupported": _page._library.hide()
		"setup": _page._configure_sources()
		"ready": _page._sources_result(result,false)
		"loading":
			_page._library.disabled = true
			_page._library.tooltip_text = _page.words["workshop.local_loading"]
			_automatic.start()

func _check() -> void:
	# 不在拖动、编辑文本或打开另一层对话框时替换卡位。
	if _page._blocked() or _page.get_node("%Gesture").is_processing_input(): return
	var result := request("local_state",0,"","")
	if result.get("state","")=="loading": return
	_automatic.stop()
	_page._library.disabled = false
	_page._sources_result(result,false)

func request(action: String, code: int, zone: String, text: String) -> Dictionary:
	var revision: int = _page.draft.revision
	if action=="local_add":
		var next: Dictionary = _edit.call(revision,"add",code,zone,"")
		if next.has("error"): return next
		_page.apply_draft(next)
		return {}
	var result: Dictionary = _edit.call(revision,action,code,zone,text)
	if result.has("client"): client = result.client
	if result.has("draft"):
		_art.reset()
		_page.replace_catalog(result.draft)
	for card: Dictionary in result.get("cards",[]): card.read_art = _art.read.bind(card.id)
	return result

func lookup(code: int, revision: int) -> Dictionary:
	var card: Dictionary = _edit.call(revision,"local_card",code,"","")
	if card.has("error"): return {}
	card.read_art = _art.read.bind(code)
	return card

func sync(snapshot: Dictionary, cards: Dictionary) -> void:
	if not snapshot.get("mounted",false): return
	if client.is_empty():
		client = _edit.call(snapshot.revision,"local_state",0,"","").get("client","file")
	# 换草稿后不积累整库的卡面。最近查过的卡仅保留编号，回看时再读。
	var keep := {_page._code:true}
	for zone: String in ["main","extra","side"]:
		for code: int in snapshot[zone]:
			keep[code] = true
	for code: int in cards.keys():
		if not cards[code].get("external",false): continue
		if not keep.has(code): cards.erase(code)
		elif snapshot.has("limits"):
			cards[code].limit = lookup(code,snapshot.revision).get("limit",cards[code].base_limit)
	for code: int in keep:
		if code>0 and not cards.has(code): cards[code] = lookup(code,snapshot.revision)

func release_preview(code: int, cards: Dictionary, counts: Dictionary) -> void:
	if not counts.has(code) and cards.get(code,{}).get("external",false):
		cards.erase(code)
