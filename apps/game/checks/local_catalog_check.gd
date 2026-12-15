extends RefCounted

const ArtCheck := preload("catalog_art_check.gd")
const Library := preload("deck_library_check.gd")

static func run(flow: Node, editor: Control) -> void:
	var live: bool = "01e-cdb-live" in flow.shot_names
	var stress: bool = not live and "01e-cdb-art" in flow.shot_names
	var fixture := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
	var path := OS.get_environment("EGOPRO_CDB_SAMPLE") if live else fixture.path_join("cards.cdb")
	if not live:
		if not FileAccess.file_exists(path) or not DirAccess.dir_exists_absolute(fixture.path_join("pics")):
			flow._fail("missing isolated card database")
			return
		ArtCheck.prepare(editor,fixture,54 if stress else 0)
	var revision: int = editor.draft.revision
	await Library.manage_from_editor(flow)
	if flow.failed: return
	var library: Control = flow.app.current
	var sources := library.find_child("LocalSources",true,false)
	if live and path in ["mdpro","ygopro","ygopro2","all"]:
		await _installed(flow,path)
		return
	for i in 3: await flow._press("SourceToggle_"+str(i))
	if flow.failed: return
	if not live:
		sources.add_file(path+".missing")
		await flow._press("SourceApply")
		for i in 120:
			if sources._poll.is_stopped(): break
			await flow.get_tree().process_frame
		await flow._settle()
		if library._request.call("local_state",0,"","").total!=0 or sources.rows[3].status!="missing":
			flow._fail("bad file changed workshop")
			return
		sources._change("remove",3)
	sources.add_file(path)
	if not live:
		sources._apply()
		sources.find_child("LocalCancel",true,false).pressed.emit()
		await flow._settle()
		if library._request.call("local_state",0,"","").total!=0:
			flow._fail("cancelled file changed workshop")
			return
	var start := Time.get_ticks_msec()
	await flow._press("SourceApply")
	await Library.return_to_editor(flow)
	if flow.failed: return
	editor = flow.app.current
	var elapsed := Time.get_ticks_msec()-start
	if not editor.draft.mounted or editor.draft.revision<=revision:
		flow._fail("cannot mount local catalog")
		return
	if not unified(editor):
		flow._fail("manual import did not extend the default catalog")
		return
	if not live:
		if "01e-merged" in flow.shot_names:
			await ArtCheck.wait_ready(flow,editor.get_node("LocalArtStream"))
			await flow._page("workshop","01e-merged")
			if flow.failed: return
		await _add_from_catalog(flow,editor)
		if flow.failed: return
	await flow._press("LocalCards")
	var browser := editor.find_child("LocalBrowser",true,false)
	if not browser or browser._total<13:
		flow._fail("cannot browse local catalog")
		return
	var stream := editor.get_node("LocalArtStream")
	await ArtCheck.wait_ready(flow,stream)
	if stress: await ArtCheck.run(flow,browser)
	if flow.failed: return
	await _scroll_browser(flow,editor,browser)
	if flow.failed: return
	if live:
		var total: int = browser._total
		await flow._press("CloseLocal")
		await _scroll_pool(flow,editor)
		if flow.failed: return
		print("CDB LIVE OK rows=%d mount_ms=%d" % [total,elapsed])
		return
	await flow._press("LocalTrap")
	await flow._press("LocalInspect")
	await ArtCheck.wait_ready(flow,stream)
	if flow.failed: return
	if not editor.find_child("ShowOriginal",true,false).disabled:
		flow._fail("missing art opened a different card")
		return
	await flow._press("CloseCardZoom")
	await flow._press("LocalAll")
	var search := browser.find_child("LocalSearch",true,false) as LineEdit
	search.text = "no-such-card"
	search.text_changed.emit(search.text)
	await flow._press("LocalInspect")
	if is_instance_valid(editor._zoom) or not browser._selected.is_empty() or not browser._tabs[0].has_focus():
		flow._fail("pending search opened a stale preview or lost focus")
		return
	search.text = "下降600"
	search.text_submitted.emit(search.text)
	await flow._settle()
	if browser.items._cells.size()!=1 or not _visible(browser._scroll,browser.items._cells,90079999):
		flow._fail("card text search lost the matching card")
		return
	search.clear()
	search.text_submitted.emit("")
	await flow._settle()
	await ArtCheck.wait_ready(flow,stream)
	await flow._press("LocalAddSide")
	await flow._page("workshop","01e-cdb")
	if flow.failed: return
	var other := browser.find_child("LocalPick_90079996",true,false)
	if not other or other.card.side_error!="error.draft_limit":
		flow._fail("same name capacity ignored on local card")
		return
	if not editor.draft.external or editor.draft.ready or not editor.draft.drawable or not editor.draft.side.has(90079999):
		flow._fail("local side card lost the distinction between native play and practice")
		return
	for action in ["Save","TryHand","WorkshopDuel"]:
		if editor.find_child(action,true,false).disabled:
			flow._fail("local side card disabled "+action)
			return
	var chosen: int = browser._selected.id
	var texture: Texture2D = browser.items._cells[chosen]._thumbnail.face.illustration()
	await flow._press("LocalToggleView")
	if not browser.grid_mode or browser._selected.get("id")!=chosen or not texture or (
			not _visible(browser._scroll,browser.items._cells,chosen) or
			texture!=browser.items._cells[chosen]._thumbnail.face.illustration()):
		flow._fail("grid switch lost current card or thumbnail")
		return
	await flow._page("workshop","01e-cdb-grid")
	await flow._press("LocalPick_90079998")
	await flow._press("LocalToggleView")
	if browser.grid_mode or browser._selected.get("id")!=90079998:
		flow._fail("list switch lost grid selection")
		return
	await flow._press("LocalPick_90079999")
	if stress: await ArtCheck.check_fallback(flow,editor,texture)
	if flow.failed: return
	await flow._press("LocalInspect")
	await ArtCheck.wait_ready(flow,stream)
	await flow._page("workshop","01e-cdb-card")
	await flow._press("ShowOriginal")
	await flow._press("ReturnToCard")
	await flow._press("CloseCardZoom")
	await flow._press("CloseLocal")
	await flow._press("LocalPool")
	await _scroll_pool(flow,editor)
	var pool := editor.get_node("%Pool")
	if flow.failed: return
	await ArtCheck.wait_ready(flow,stream)
	await flow._press("Pool_90079999")
	if editor._code!=90079999 or not editor.cards[90079999].external:
		flow._fail("inline local selection did not reach the inspector")
		return
	await flow._page("workshop","01e-cdb-pool")
	pool.search.text = "下降600"
	pool.search.text_submitted.emit(pool.search.text)
	await flow._settle()
	if pool._grid._cells.size()!=1 or not _visible(pool.scroll,pool._grid._cells,90079999):
		flow._fail("inline card text search failed")
		return
	await flow._press("ResetSearch")
	await flow._press("Back")
	await flow._press("EditDeck")
	await flow._page("workshop")
	if flow.failed: return
	editor = flow.app.current
	if not editor.cards.has(90079999) or not editor.draft.external:
		flow._fail("lost local cards after reentering the workshop")
		return
	if not unified(editor):
		flow._fail("reentering the workshop did not restore the full catalog")
		return
	await query(flow,editor,"90079999")
	if flow.failed: return
	await flow._press("ResetSearch")
	await flow._press("Ydk")
	if flow.failed: return
	if not editor.find_child("YdkText",true,false).text.contains("90079999"):
		flow._fail("local card missing from YDK")
		return
	await flow._press("CloseYdk")
	await flow._press("Banlist")
	if flow.failed: return
	var limits := editor.find_child("LimitList",true,false)
	limits.import_text("!练习赛\n90079999 1\n")
	await flow._settle()
	await flow._press("BanCard_90079999")
	await flow._press("CloseCardZoom")
	if flow.failed: return
	limits._choose(0)
	await flow._press("CloseBanlist")
	await flow._press("Save")
	await flow._press("CloseRecipes")
	await flow._press("TryHand")
	await flow._press("Redraw")
	if flow.failed: return
	if not editor.find_child("Trial",true,false) or not editor.close_modal():
		flow._fail("local deck could not redraw or leave practice")
		return
	await flow._settle()
	await flow._press("WorkshopDuel")
	await flow._press("TrialBack")
	if flow.failed: return
	if flow.app.current!=editor or not editor.draft.external or not editor.draft.side.has(90079999):
		flow._fail("script check discarded or changed the local draft")
		return
	await flow._press("Undo")
	if editor.draft.external or not editor.draft.ready or editor.draft.dirty:
		flow._fail("undo did not unlock the original deck")
		return
	print("CDB OK unified catalog, image, missing art, limits, side, YDK, practice, script guard, undo")

static func unified(editor: Control) -> bool:
	var pool := editor.get_node("%Pool")
	return editor.draft.mounted and pool._source==0 and pool._local!=null and pool._local._total>0 and (
		pool._grid._count()==pool._cards.size()+pool._local._total)

static func query(flow: Node, editor: Control, text: String) -> void:
	var pool := editor.get_node("%Pool")
	pool.search.grab_focus()
	pool.search.text = text
	pool.search.text_changed.emit(text)
	await flow.get_tree().create_timer(0.18).timeout
	await flow._settle()
	if pool._source!=0 or not pool.search.has_focus() or pool.search.text!=text:
		flow._fail("catalog query lost focus or changed source")
		return
	if not _visible(pool.scroll,pool._grid._cells,int(text)) or pool._grid._count()!=1:
		flow._fail("catalog query did not isolate the requested card")

static func _add_from_catalog(flow: Node, editor: Control) -> void:
	var pool := editor.get_node("%Pool")
	var original: PackedInt32Array = editor.draft.main
	await query(flow,editor,str(original[0]))
	if flow.failed: return
	if not is_same(pool._grid._cells[original[0]].data,editor.cards[original[0]]):
		flow._fail("combined catalog replaced the package card")
		return
	await query(flow,editor,"90079998")
	if flow.failed: return
	await flow._press("Pool_90079998")
	await flow._press("AddCard")
	if not editor.draft.external or not editor.draft.main.has(90079998) or not editor.draft.drawable:
		flow._fail("combined search could not add a local card to the main deck")
		return
	await flow._press("Undo")
	await flow._press("ResetSearch")
	if editor.draft.main!=original or editor.draft.external or not unified(editor):
		flow._fail("combined catalog change did not undo cleanly")

static func _last_id(editor: Control, total: int) -> int:
	# 宿主将超出范围的批号钳制到最后一批。只核对末卡，不记录本机卡号。
	var result: Dictionary = editor._local.request("local_search",total,"","")
	if result.get("total")!=total or result.get("cards",[]).is_empty(): return 0
	return result.cards.back().id

static func _visible(scroll: ScrollContainer, cells: Dictionary, code: int) -> bool:
	var tile := cells.get(code) as Control
	return tile and tile.is_visible_in_tree() and scroll.get_global_rect().has_point(tile.get_global_rect().get_center())

static func _wheel(flow: Node, scroll: ScrollContainer) -> void:
	var point := scroll.get_global_transform_with_canvas()*Vector2(scroll.size.x*0.4,32)
	var move := InputEventMouseMotion.new()
	move.position = point
	flow.get_tree().root.push_input(move,true)
	for pressed in [true,false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = MOUSE_BUTTON_WHEEL_DOWN
		event.pressed = pressed
		flow.get_tree().root.push_input(event,true)
	await flow._settle()
	if scroll.scroll_vertical<=0: flow._fail("wheel over a card did not scroll the results")

static func _scroll_browser(flow: Node, editor: Control, browser: Control) -> void:
	if flow.failed: return
	var scroll: ScrollContainer = browser._scroll
	var first: int = browser._selected.get("id",0)
	var last := _last_id(editor,browser._total)
	await _wheel(flow,scroll)
	if flow.failed: return
	# 在列表中间换成网格再换回，对齐原来的可见区域，右侧效果仍然对应选中的卡。
	if browser._total>50:
		scroll.scroll_vertical = floori(scroll.get_v_scroll_bar().max_value*0.5)
		await flow._settle()
		var anchor: int = browser.items.top_index()
		await flow._press("LocalToggleView")
		await flow._press("LocalToggleView")
		if absi(browser.items.top_index()-anchor)>5:
			flow._fail("local view change lost the current range %d -> %d" % [anchor,browser.items.top_index()])
			return
	for grid in [false,true]:
		if grid: await flow._press("LocalToggleView")
		if flow.failed: return
		scroll.scroll_vertical = ceili(scroll.get_v_scroll_bar().max_value)
		await flow._settle()
		if browser.grid_mode!=grid or not _visible(scroll,browser.items._cells,last) or (
				scroll.scroll_vertical>scroll.size.y*2 and browser.items._cells.has(first)):
			flow._fail("local results did not reach the last card or recycle the first")
			return
		if browser._selected.get("id")!=first or not browser._right.visible or browser._preview._code!=first:
			flow._fail("scrolling the local results changed the selected card or effect")
			return
		scroll.scroll_vertical = 0
		await flow._settle()
		if not _visible(scroll,browser.items._cells,first):
			flow._fail("local results failed to restore the first card")
			return
	await flow._press("LocalToggleView")

static func _scroll_pool(flow: Node, editor: Control) -> void:
	if flow.failed: return
	var pool := editor.get_node("%Pool")
	if not pool.is_local(): await flow._press("LocalPool")
	var scroll: ScrollContainer = pool.scroll
	var last := _last_id(editor,pool._local._total)
	var bar := scroll.get_v_scroll_bar()
	# 竖屏宽卡池可能一屏放下整组小样本，改用列表验证跨来源的位置恢复。
	var fits := not bar.visible or bar.max_value<=bar.page
	if fits: await flow._press("ToggleList")
	await _wheel(flow,scroll)
	if flow.failed: return
	if not fits and pool._local._total>50:
		scroll.scroll_vertical = floori((bar.max_value-bar.page)*0.5)
		await flow._settle()
		var anchor: int = pool._grid.top_index()
		await flow._press("ToggleList")
		await flow._press("ToggleList")
		if pool._grid.top_index()!=anchor:
			flow._fail("inline view change lost the current row")
			return
	scroll.scroll_vertical = ceili(bar.max_value)
	await flow._settle()
	var offset := scroll.scroll_vertical
	if offset<=0 or not _visible(scroll,pool._grid._cells,last):
		flow._fail("inline local catalog did not scroll to the final card")
		return
	await flow._press("Catalog")
	await flow._press("ResetSearch")
	await flow._press("LocalPool")
	if not pool.is_local() or absi(scroll.scroll_vertical-offset)>1 or not _visible(scroll,pool._grid._cells,last):
		flow._fail("inline local catalog lost the scroll position across sources")
		return
	scroll.scroll_vertical = 0
	await flow._settle()
	if fits: await flow._press("ToggleList")

static func _installed(flow: Node, client: String) -> void:
	# 只在调用者指定的本机客户端上检查。此段不保存界面、卡号、路径或卡文。
	var ids := ["mdpro","ygopro","ygopro2"]
	for i in 3:
		if client!="all" and ids[i]!=client: await flow._press("SourceToggle_"+str(i))
	await flow._press("SourceApply")
	await Library.return_to_editor(flow)
	if flow.failed: return
	var editor: Control = flow.app.current
	var pool := editor.get_node("%Pool")
	if not unified(editor) or editor._local.client!=("file" if client=="all" else client) or pool._grid._cells.is_empty():
		flow._fail("client did not open the right-hand pool: "+client)
		return
	await flow._press("LocalPool")
	await ArtCheck.wait_ready(flow,editor.get_node("LocalArtStream"))
	var count := 0
	for slot in pool._grid._cells.values():
		var art: Texture2D = slot._thumbnail.face.illustration()
		if art: count += 1
	if count==0:
		flow._fail("no artwork loaded from client: "+client)
		return
	await _scroll_pool(flow,editor)
	if flow.failed: return
	await flow._press("LocalCards")
	if flow.failed: return
	await _scroll_browser(flow,editor,editor._sheet)
	await flow._press("CloseLocal")
	if flow.failed: return
	print("CDB LIVE OK client=%s rows=%d thumbnails=%d" % [client,pool._local._total,count])
	await flow._press("Catalog")
	if client=="all":
		await Library.manage_from_editor(flow)
		if flow.failed: return
		for row: Dictionary in flow.app.current._sheet.rows:
			if row.status!="ok" or row.count<=0:
				flow._fail("an installed client was skipped")
				return
			print("SOURCE OK / %s / rows=%d new=%d" % [row.client,row.count,row.added])
		await flow._press("SourcesBack")
		await Library.return_to_editor(flow)
		if not flow.failed: await preload("client_recipe_check.gd").run(flow,flow.app.current)
