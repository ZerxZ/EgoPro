extends RefCounted
## 浏览页只持有当页结果。牌盘按实际入组编号取卡，图片只在需要绘制时索取。

var _page: Control
var _edit: Callable
var _art := preload("local_art_stream.gd").new()

func bind(page: Control, edit: Callable, poll: Callable) -> void:
	_page = page
	_edit = edit
	_art.poll = poll
	page.add_child(_art)

func request(action: String, code: int, zone: String, text: String) -> Dictionary:
	var revision: int = _page.draft.revision
	if action=="local_add":
		var next: Dictionary = _edit.call(revision,"add",code,zone,"")
		if next.has("error"): return next
		_page.apply_draft(next)
		return {}
	var result: Dictionary = _edit.call(revision,action,code,zone,text)
	if result.has("draft"): _page.apply_draft(result.draft)
	for card: Dictionary in result.get("cards",[]): card.read_art = _art.read.bind(card.id)
	return result

func lookup(code: int, revision: int) -> Dictionary:
	var card: Dictionary = _edit.call(revision,"local_card",code,"","")
	if card.has("error"): return {}
	card.read_art = _art.read.bind(code)
	return card

func sync(snapshot: Dictionary, cards: Dictionary) -> void:
	if not snapshot.get("mounted",false): return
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
