extends RefCounted

const ArtCheck := preload("catalog_art_check.gd")

static func run(flow: Node, editor: Control) -> void:
	var live: bool = "01e-cdb-live" in flow.shot_names
	var stress: bool = "01e-cdb-art" in flow.shot_names
	var fixture := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
	var path := OS.get_environment("EGOPRO_CDB_SAMPLE") if live else fixture.path_join("cards.cdb")
	if not live:
		# 只为本次隔离目录制作小尺寸样本，三种窗口共用。最后两张故意缺图。
		if not FileAccess.file_exists(path) or not DirAccess.dir_exists_absolute(fixture.path_join("pics")):
			flow._fail("missing isolated card database")
			return
		for i in 6:
			var source: int = [102,101,108,105,106,107][i]
			var base := fixture.path_join("pics").path_join(str(90079999-i))
			if FileAccess.file_exists(base+".jpg") or FileAccess.file_exists(base+".png"): continue
			var image := (load("res://generated/starcity/art/cards/90000%d.png" % source) as Texture2D).get_image()
			image.resize(360,360,Image.INTERPOLATE_LANCZOS)
			if i==0: image.save_png(base+".png")
			else: image.save_jpg(base+".jpg")
		if stress: ArtCheck.prepare(editor,fixture)
	var revision: int = editor.draft.revision
	await flow._press("LocalCards")
	if flow.failed: return
	var browser := editor.find_child("LocalBrowser",true,false)
	if not live:
		browser.select_file(path+".missing")
		for i in 120:
			if browser._poll.is_stopped(): break
			await flow.get_tree().process_frame
		await flow._settle()
		if editor.draft.revision!=revision or editor.draft.mounted:
			flow._fail("bad file changed workshop")
			return
		browser.select_file(path)
		# 在首次轮询前取消，哪怕工作线程已经完成也不能把结果交给下一次请求。
		browser.find_child("LocalCancel",true,false).pressed.emit()
		await flow._settle()
		if editor.draft.revision!=revision or editor.draft.mounted:
			flow._fail("cancelled file changed workshop")
			return
	var start := Time.get_ticks_msec()
	browser.select_file(path)
	for i in 240:
		if browser.find_child("LocalNext",true,false): break
		await flow.get_tree().process_frame
	var elapsed := Time.get_ticks_msec()-start
	if not editor.draft.mounted or editor.draft.revision<=revision or browser._total<13:
		flow._fail("cannot mount or page local catalog, mounted=%s count=%d revision=%d status=%s" % [
			editor.draft.mounted,browser._total,editor.draft.revision,browser._state.text])
		return
	await flow._settle()
	var stream := editor.get_node("LocalArtStream")
	await ArtCheck.wait_ready(flow,stream)
	if stress: await ArtCheck.run(flow,browser)
	if flow.failed: return
	await flow._press("LocalNext")
	if flow.failed: return
	if browser._page!=1 or browser.items.get_child_count()>12:
		flow._fail("local catalog page mismatch")
		return
	await flow._press("LocalPrev")
	if live:
		print("CDB LIVE OK rows=%d first_page_ms=%d" % [browser._total,elapsed])
		await flow._press("CloseLocal")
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
	if is_instance_valid(editor._zoom) or browser._selected or not browser._tabs[0].has_focus():
		flow._fail("pending search opened a stale preview or lost focus")
		return
	search.text = "下降600"
	search.text_submitted.emit(search.text)
	await flow._settle()
	if browser.items.get_child_count()!=1 or not browser.find_child("LocalPick_90079999",true,false):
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
	if not editor.draft.external or editor.draft.ready or not editor.draft.side.has(90079999) or not editor.find_child("Save",true,false).disabled:
		flow._fail("local side card failed to lock the native deck")
		return
	var chosen := browser._selected as Control
	var texture: Texture2D = chosen._thumbnail.face.illustration()
	await flow._press("LocalToggleView")
	if not browser.grid_mode or browser._selected!=chosen or not texture or texture!=chosen._thumbnail.face.illustration():
		flow._fail("grid switch lost current card or thumbnail")
		return
	await flow._page("workshop","01e-cdb-grid")
	await flow._press("LocalPick_90079998")
	await flow._press("LocalToggleView")
	if browser.grid_mode or browser._selected.card.id!=90079998:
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
	await flow._press("Back")
	await flow._press("EditDeck")
	await flow._page("workshop")
	if flow.failed: return
	editor = flow.app.current
	if not editor.cards.has(90079999) or not editor.draft.external:
		flow._fail("lost local cards after reentering the workshop")
		return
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
	await flow._press("Undo")
	if editor.draft.external or not editor.draft.ready or editor.draft.dirty:
		flow._fail("undo did not unlock the original deck")
		return
	print("CDB OK browse, image, missing art, limits, side, YDK, undo")
