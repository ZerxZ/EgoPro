extends RefCounted
## 仅在明确指定客户端实机检查时读取目录。保留卡组草稿，不输出用户路径、名称、卡号或图片。

static func sample(flow: Node, editor: Control) -> void:
	await flow._press("Recipes")
	await flow._press("ClientDecks")
	if flow.failed: return
	var view: Control = editor.canvas.get_node("WorkshopTools")._recipes._clients
	for i in 200:
		if view._poll.is_stopped(): break
		await flow.get_tree().process_frame
	await flow._settle()
	var fan := view.find_child("Covers",true,false)
	if view._entries.size()!=5 or not fan or fan.get_child_count()!=3:
		flow._fail("fixture client list lost a deck or its three cover cards")
		return
	await preload("catalog_art_check.gd").wait_ready(flow,editor.get_node("LocalArtStream"))
	await flow._page("workshop","01e-clients")
	await flow._press("ClientDecksBack")
	await flow._press("CloseRecipes")

static func run(flow: Node, editor: Control) -> void:
	var revision: int = editor.draft.revision
	await flow._press("Recipes")
	await flow._press("ClientDecks")
	if flow.failed: return
	var view: Control = editor.canvas.get_node("WorkshopTools")._recipes._clients
	await _catalog(flow,view,false)
	if flow.failed: return
	var directory := OS.get_environment("EGOPRO_MASTER_DECKS")
	if not directory.is_empty():
		view._start(directory)
		await _catalog(flow,view,true)
		if flow.failed: return
	await flow._press("ClientDecksBack")
	await flow._press("CloseRecipes")
	if editor.draft.revision!=revision or editor.canvas.has_node("WorkshopTools"):
		flow._fail("browsing client recipes unexpectedly changed the draft or left a modal open")

static func _catalog(flow: Node, view: Control, master: bool) -> void:
	for i in 950:
		if view._poll.is_stopped(): break
		await flow.get_tree().process_frame
	await flow._settle()
	var valid: Dictionary
	for entry: Dictionary in view._entries:
		if (entry.client=="master")!=master:
			flow._fail("client folder was mixed with a previous scan")
			return
		if valid.is_empty() and entry.error.is_empty() and entry.main>0 and not entry.name.is_empty():
			valid = entry
	if valid.is_empty() or not view._poll.is_stopped():
		flow._fail("no usable structure recipe in the requested catalog")
		return
	await flow._press("ClientFilter_"+valid.client)
	if flow.failed: return
	view._search.text = valid.name
	view._search.text_changed.emit(valid.name)
	await flow._settle()
	var button := view.find_child("ClientOpen_"+str(valid.index),true,false) as Button
	if not button or button.disabled or view._matches.is_empty() or view._matches.size()>view._entries.size():
		flow._fail("client recipe search lost a usable entry or changed its index")
		return
	if view._matches.any(func(item: Dictionary): return item.client!=valid.client or item.name.findn(valid.name)<0):
		flow._fail("client recipe filter leaked unrelated entries")
		return
	print("CLIENT RECIPES OK / master=%s / rows=%d" % [master,view._entries.size()])
