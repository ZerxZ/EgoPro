extends RefCounted
## 浏览页只持有可见区域附近的结果。牌盘按实际入组编号取卡，图片只在需要绘制时索取。

var _page: Control
var _edit: Callable
var _art := preload("res://generated/egogui/cards/local_art_stream.gd").new()
var _automatic := Timer.new()
var client := ""
var supported := true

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
	if result.has("error"):
		_page._sources_result(result,false)
		return
	match result.get("state",""):
		"unsupported":
			supported = false
			_page._library.hide()
			_page.sources_finished()
		"ready": _page._sources_result(result,false)
		"empty","setup": _page.sources_finished()
		"loading":
			_page._library.disabled = true
			_page._library.tooltip_text = _page.words["workshop.local_loading"]
			_automatic.start()

func _check() -> void:
	# 拖动和弹窗期间推迟换库。搜索框保留输入焦点，挂载后按当前关键词重新检索。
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
	var rows: Array = result.get("cards",[])
	for i in rows.size():
		var card: Dictionary = rows[i]
		if card.get("external",false):
			card.read_art = _art.read.bind(card.id)
		elif action=="local_search" and zone=="catalog":
			# 内置和 Mod 的卡图、关联、禁限状态沿用首屏创建的字典。
			rows[i] = _page.cards[card.id]
	return result

func lookup(code: int, revision: int) -> Dictionary:
	var card: Dictionary = _edit.call(revision,"local_card",code,"","")
	if card.has("error"): return {}
	if not card.get("unavailable",false): card.read_art = _art.read.bind(code)
	return card

func sync(snapshot: Dictionary, cards: Dictionary) -> void:
	# 故事配方可能早于本机库载入。只读取草稿所需的占位卡，保持原分区与副本顺序。
	if snapshot.mounted and client.is_empty():
		client = _edit.call(snapshot.revision,"local_state",0,"","").get("client","file")
	# 换草稿后不积累整库的卡面。最近查过的卡仅保留编号，回看时再读。
	var keep := {_page._code:true}
	for zone: String in ["main","extra","side"]:
		for code: int in snapshot[zone]:
			keep[code] = true
	for code: int in cards.keys():
		if not cards[code].get("external",false): continue
		if not keep.has(code): cards.erase(code)
		elif snapshot.mounted and snapshot.has("limits"):
			cards[code].limit = lookup(code,snapshot.revision).get("limit",cards[code].base_limit)
	for code: int in keep:
		if code<=0 or cards.has(code): continue
		var card := lookup(code,snapshot.revision)
		if not card.is_empty(): cards[code] = card

func release_preview(code: int, cards: Dictionary, counts: Dictionary) -> void:
	if not counts.has(code) and cards.get(code,{}).get("external",false):
		cards.erase(code)
