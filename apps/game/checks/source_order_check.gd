extends RefCounted

const Library := preload("deck_library_check.gd")

static func run(flow: Node, editor: Control) -> void:
	var fixture := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
	await Library.manage_from_editor(flow)
	if flow.failed: return
	var sheet: Control = flow.app.current._sheet
	if sheet.rows.size()!=4 or sheet.rows.any(func(row: Dictionary): return row.client=="ygopromobile"):
		flow._fail("desktop roster mismatch")
		return
	await flow._press("SourceRemove_3")
	if flow.failed: return
	sheet.set_directory(fixture.path_join("Games/MDPro3"),0)
	sheet.set_directory(fixture,1)
	sheet.set_directory(fixture.path_join("Games/YGOPro2"),2)
	await flow._settle()
	await flow._press("SourceReset_1")
	if flow.failed: return
	if sheet.rows[1].assigned or not sheet.rows[0].assigned or not sheet.rows[2].assigned:
		flow._fail("reset should only affect the chosen client")
		return
	sheet.set_directory(fixture,1)
	sheet.add_file(fixture.path_join("扩展/星轨校订.cdb"))
	await flow._settle()
	for i in [3,2,1]: await flow._press("SourceUp_"+str(i))
	if flow.failed: return
	if sheet.rows.size()!=4 or not sheet.rows[0].label.contains("星轨校订"):
		flow._fail("custom source order not changed, source count=%s scroll=%s" % [
			sheet.rows.size(),sheet.content.get_parent().scroll_vertical])
		return
	await flow._press("SourceApply")
	await Library.return_to_editor(flow)
	if flow.failed: return
	editor = flow.app.current
	if not _correct(editor):
		flow._fail("wrong source won the conflict")
		return
	await flow._press("Back")
	await flow._press("ConfirmDeck")
	await flow._press("Reload")
	await flow._press("Loadout")
	await flow._press("Choice_5")
	flow.app.get_node("BackendBridge").Changed.connect(_search_before_load.bind(flow),CONNECT_ONE_SHOT)
	await flow._press("EditDeck")
	if flow.failed: return
	editor = flow.app.current
	var pool := editor.get_node("%Pool")
	await _wait(flow,editor)
	if not _correct(editor):
		flow._fail("approved source order did not auto-load")
		return
	if pool._source!=0 or pool.search.text!="校订版卡文" or not pool.search.has_focus() or pool._grid._count()!=1:
		flow._fail("auto-load lost the active query, input focus or merged result")
		return
	await preload("catalog_art_check.gd").wait_ready(flow,editor.get_node("LocalArtStream"))
	var tile := editor.find_child("Pool_90079999",true,false)
	if not tile or not tile.is_visible_in_tree() or not tile._thumbnail.face.illustration():
		flow._fail("missing artwork did not fall back to the next source")
		return
	await flow._page("workshop","01e-cdb-loaded")
	await flow._press("ResetSearch")
	if not preload("local_catalog_check.gd").unified(editor):
		flow._fail("reset after auto-load omitted package or local cards")
		return
	if "01e-clients" in flow.shot_names:
		await preload("client_recipe_check.gd").sample(flow,editor)
		if flow.failed: return
	await Library.manage_from_editor(flow)
	if flow.failed: return
	var saved: Array = flow.app.current._sheet.rows
	if saved.size()!=4 or saved.any(func(row: Dictionary): return not row.assigned or row.status!="ok") or (
			saved[1].client!="mdpro" or saved[1].count!=5 or saved[2].client!="ygopro" or saved[2].count<13
			or saved[3].client!="ygopro2" or saved[3].count!=9):
		flow._fail("client directories or priority changed after reload")
		return
	await flow._page("draft","01e-cdb-order")
	await flow._press("SourceNone")
	await Library.return_to_editor(flow)
	if flow.failed: return
	editor = flow.app.current
	pool = editor.get_node("%Pool")
	if editor.draft.mounted or not editor.draft.ready or pool.is_local() or pool._grid._count()!=pool._cards.size():
		flow._fail("disabling local imports did not restore the built-in catalog")
		return
	print("SOURCES OK / three client folders + reset + reorder + auto-load + fallback + off")

static func _search_before_load(_view: Dictionary, flow: Node) -> void:
	# 牌盒可能已完成自动挂载。在工坊创建后立即输入，核对两种到达顺序都保留搜索。
	if flow.app.screen!="workshop":
		flow._fail("expected a fresh workshop after restoring source priority")
		return
	var pool := flow.app.current.get_node("%Pool") as Control
	pool.search.text = "校订版卡文"
	pool.search.text_changed.emit(pool.search.text)
	pool.search.grab_focus.call_deferred()

static func _correct(editor: Control) -> bool:
	if not editor.draft.mounted: return false
	var result: Dictionary = editor._local.request("local_search",0,"","校订版卡文")
	return result.total==1 and result.cards[0].id==90079999

static func _wait(flow: Node, editor: Control) -> void:
	for frame in 320:
		if not is_instance_valid(editor._sheet) and editor._local._automatic.is_stopped():
			await flow._settle()
			return
		await flow.get_tree().process_frame
	flow._fail("source update timeout")
