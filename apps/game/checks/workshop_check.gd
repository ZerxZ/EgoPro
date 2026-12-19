extends RefCounted

static func run(flow: Node) -> void:
	if "01e-cdb-sources" in flow.shot_names:
		await flow._press("ManageSources")
		await flow._page("draft","01e-cdb-sources")
		await flow._press("SourcesBack")
	await flow._press("EditDeck")
	await flow._page("workshop","01e-workshop")
	if flow.failed: return
	var editor: Control = flow.app.current
	if "01e-scale" in flow.shot_names and flow.get_window().size==Vector2i(1440,810):
		await _scale_pool(flow,editor)
		if flow.failed: return
	if "01e-pad" in flow.shot_names:
		await preload("workshop_pad_check.gd").run(flow,editor)
		if flow.failed: return
	var original: PackedInt32Array = editor.draft.main
	var groups: Array[String] = []
	for tile in editor.find_child("MainGrid",true,false).get_children():
		var kind: String = tile.data.kind
		if groups.is_empty() or groups.back()!=kind: groups.append(kind)
	if groups!=["monster","spell","trap"] or editor.draft.dirty or editor.draft.undo:
		flow._fail("preset must open grouped without an edit")
		return
	await flow._press("Sort")
	await flow._press("ResetSearch")
	await flow._press("Banlist")
	await flow._press("BanLimited")
	await flow._page("workshop","01e-banlist")
	await flow._press("CloseBanlist")
	await flow._press("Filters")
	await flow._page("workshop","01e-filters")
	await flow._press("ApplyFilters")
	await flow._press("ToggleFavorite")
	await flow._press("Favorites")
	if flow.failed: return
	if not editor.get_node("%Pool").favorites.has(original[0]):
		flow._fail("favorited card missing from workshop")
		return
	await flow._press("Catalog")
	await flow._press("RemoveCard")
	if editor.draft.main.size() != 39 or editor.draft.ready:
		flow._fail("incomplete draft entered practice")
		return
	await flow._press("Undo")
	await flow._press("Redo")
	await flow._press("Back")
	await flow._page("draft")
	await flow._press("EditDeck")
	await flow._page("workshop")
	if flow.failed: return
	editor = flow.app.current
	if editor.draft.main.size() != 39:
		flow._fail("draft disappeared when returning")
		return
	await flow._press("Undo")
	if editor.draft.main != original:
		flow._fail("undo did not restore original card order")
		return
	var main := editor.find_child("Main_0",true,false) as Control
	var side := editor.find_child("SideSection",true,false) as Control
	await _drag(flow, _center(main), _center(side))
	if flow.failed: return
	if editor.draft.side.size() != 1 or editor.draft.main.size() != 39:
		flow._fail("a cross-zone drop must move exactly one copy")
		return
	await flow._press("Undo")
	var scroll := editor.find_child("PoolScroll",true,false) as ScrollContainer
	var start := _center(scroll.find_child("Pool_*",true,false) as Control)
	await _drag(flow,start,start-Vector2(0,125),true)
	if flow.failed: return
	var offset := scroll.scroll_vertical
	if offset <= 0 or editor.draft.main != original or not editor.draft.side.is_empty():
		flow._fail("vertical pool gesture must scroll without changing cards")
		return
	await _limits(flow,editor,original)
	if flow.failed: return
	if scroll.scroll_vertical!=offset:
		flow._fail("switching lists reset the pool scroll")
		return
	await flow._press("Limited")
	await flow._page("workshop","01e-limited")
	await flow._press("All")
	await flow._press("Inspect")
	await flow._page("workshop","01e-detail")
	await flow._press("ShowOriginal")
	await flow._press("ReturnToCard")
	await flow._press("CloseCardZoom")
	if flow.failed: return
	if scroll.scroll_vertical != offset:
		flow._fail("pool position changed from %s to %s" % [offset,scroll.scroll_vertical])
		return
	await flow._press("Ydk")
	await flow._page("workshop","01e-ydk")
	if flow.failed: return
	var exchange := editor.find_child("YdkText",true,false) as TextEdit
	if not exchange.text.contains("#main") or not exchange.text.contains("!side"):
		flow._fail("YDK text missing sections")
		return
	exchange.text = "#main\n1\n"
	await flow._settle()
	await flow._press("ImportYdk")
	if editor.draft.main != original or not is_instance_valid(exchange):
		flow._fail("invalid import changed the deck")
		return
	var extended := "#main\n%d\n#extra\n!side\n#pickup\n#0\n#0\n#0\n#case\n" % original[0]
	exchange.text = extended + "#-1\n"
	await flow._settle()
	await flow._press("ImportYdk")
	if flow.failed: return
	if not is_instance_valid(exchange) or exchange.get_selected_text() != "#-1" or editor.draft.main != original:
		flow._fail("invalid cosmetic line was not selected or replaced the draft")
		return
	await flow.capture_frame("01e-ydk-line")
	exchange.text = extended + "#1080001\n##1080001\n"
	await flow._settle()
	await flow._press("ImportYdk")
	if editor.draft.main != PackedInt32Array([original[0]]) or is_instance_valid(exchange):
		flow._fail("valid YDK should replace the draft and close the editor dialog")
		return
	await flow._press("Undo")
	if editor.draft.main != original:
		flow._fail("YDK import must be a single undo step")
		return
	var catalog_checks := ["01e-merged","01e-cdb","01e-cdb-live","01e-cdb-art","01e-cdb-grid","01e-cdb-card","01e-cdb-sources","01e-cdb-pool","01e-cdb-order"]
	if catalog_checks.any(func(label: String): return label in flow.shot_names):
		await preload("local_catalog_check.gd").run(flow,editor)
		if flow.failed: return
		editor = flow.app.current
		if "01e-cdb-pool" in flow.shot_names and not editor.tall:
			await preload("local_catalog_check.gd").query(flow,editor,"90079998")
			if flow.failed: return
			var source := editor.find_child("Pool_90079998",true,false) as Control
			var target := editor.find_child("SideSection",true,false) as Control
			await _drag(flow,_center(source),_center(target))
			if editor.draft.side!=PackedInt32Array([90079998]) or not editor.draft.external:
				flow._fail("dragging an unselected local card did not add it once")
				return
			await flow._press("Undo")
			await flow._press("ResetSearch")
		if "01e-cdb-order" in flow.shot_names:
			await preload("source_order_check.gd").run(flow,editor)
			if flow.failed: return
			editor = flow.app.current
	await flow._press("TryHand")
	await flow._press("Redraw")
	await flow._press("CardFrame")
	await flow._press("CardFrame")
	if flow.failed: return
	if not editor.find_child("Trial",true,false) or not editor.close_modal():
		flow._fail("draft practice cannot return to workshop")
		return
	await flow._page("workshop","01e-framed")
	if flow.get_tree().root.get_meta("card_frame") != "framed" or editor.draft.main != original:
		flow._fail("print style lost or draft changed after practice")
		return
	await flow._press("Back")
	await flow._page("draft")

static func _center(item: Control) -> Vector2:
	return item.get_global_transform_with_canvas() * (item.size * 0.5)

static func _limits(flow: Node, editor: Control, original: PackedInt32Array) -> void:
	# 不读写系统剪贴板，使用与点击粘贴相同的导入函数。
	await flow._press("Banlist")
	if flow.failed: return
	var dialog := editor.find_child("LimitList",true,false)
	var code := original[0]
	var source := "!星辉城 · 冬季邀请赛\n%d 0\n90079999 1\n" % code
	var used := {code:true}
	for id in original:
		if not used.has(id) and used.size()<7:
			source += "%d %d\n" % [id,1 if used.size()%2 else 2]
			used[id] = true
	dialog.import_text(source+"!公开练习\n90079999 2")
	await flow._page("workshop","01e-rules")
	if flow.failed: return
	var rev: int = editor.draft.revision
	if editor.draft.ready or editor.draft.violations==0 or editor.draft.main!=original or editor.draft.dirty \
			or not editor.find_child("Save",true,false).disabled or editor.cards[code].limit!=0 \
			or editor.find_child("Main_0",true,false)._shown_limit!=0 or editor.find_child("Pool_"+str(code),true,false)._shown_limit!=0:
		flow._fail("new rules did not reach the deck and pool without an edit")
		return
	await flow._press("BanInDeck")
	await flow._press("BanForbidden")
	await flow._press("BanCard_"+str(code))
	await flow._press("CloseCardZoom")
	if flow.failed: return
	await flow._press("BanInDeck")
	await flow._press("BanAll")
	var search := dialog.find_child("BanSearch",true,false) as LineEdit
	search.text = "90079999"
	search.text_changed.emit(search.text)
	await flow._settle()
	if not dialog.find_child("BanPick_90079999",true,false) or dialog.find_child("BanCard_90079999",true,false):
		flow._fail("unmounted card needs an id without a card preview")
		return
	dialog.import_text("!invalid\n90079999 4")
	if editor.draft.revision!=rev or search.text!="90079999":
		flow._fail("failed list import changed draft or search")
		return
	await flow._press("BanNextTable")
	if not editor.draft.ready or editor.draft.main!=original:
		flow._fail("legal table did not release trial")
		return
	await flow._press("BanNextTable")
	await flow._press("CloseBanlist")
	if editor.draft.table!="" or editor.cards[code].limit!=editor.cards[code].base_limit:
		flow._fail("pack limits not restored")

static func _drag(flow: Node, start: Vector2, end: Vector2, diagonal := false) -> void:
	var gesture := flow.app.current.get_node("%Gesture") as Node
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = start
	flow.get_tree().root.push_input(touch,true)
	if not gesture.is_processing_input():
		flow._fail("workshop did not capture touch at " + str(start))
		return
	await flow.get_tree().process_frame
	var drag := InputEventScreenDrag.new()
	if diagonal:
		drag.position = start-Vector2(20,18)
		flow.get_tree().root.push_input(drag,true)
		if gesture._preview.visible:
			flow._fail("slightly diagonal pool movement started a drag")
			return
	drag.relative = end-start
	drag.position = end
	flow.get_tree().root.push_input(drag,true)
	await flow.get_tree().process_frame
	if not gesture.is_processing_input():
		flow._fail("drag interrupted before release at %s, focused=%s" % [end,flow.get_window().has_focus()])
		return
	touch = InputEventScreenTouch.new()
	touch.position = end
	flow.get_tree().root.push_input(touch,true)
	await flow._settle()

static func _scale_pool(flow: Node, editor: Control) -> void:
	# 只测列表开销。复用同一张已授权插图，不扩充卡库，不写入档案。
	var sample: Array[Dictionary] = []
	var template: Dictionary = editor.cards.values()[0]
	for i in 10000:
		var card := template.duplicate()
		card.id = 91000000+i
		card.name = str(card.id)
		card.sort_rank = i
		sample.append(card)
	var pool := preload("res://features/decks/workshop/card_pool.gd").new()
	editor.canvas.add_child(pool)
	pool.size = Vector2(466,740)
	var start := Time.get_ticks_msec()
	pool.setup(editor.words,{"pool":sample})
	var setup_ms := Time.get_ticks_msec()-start
	await flow._settle()
	pool.scroll.scroll_vertical = 10000000
	await flow._settle()
	var last := pool.find_child("Pool_91009999",true,false)
	if not last or last.data.id!=91009999 or pool._grid.get_child_count()>80 or pool.find_child("Pool_91000000",true,false):
		flow._fail("large pool did not recycle the first row or reach its end")
		return
	pool._toggle_view(pool.find_child("ToggleList",true,false))
	await flow._settle()
	pool.search.text = "91009998"
	pool.search.text_changed.emit(pool.search.text)
	await flow._settle()
	var row := pool.find_child("Pool_91009998",true,false)
	if not row or not row._summary.text.begins_with("91009998") or pool._grid._cells.size()!=1:
		flow._fail("list reused a previous card after filtering")
		return
	print("POOL OK / 10000 rows / ",pool._grid.get_child_count()," slots / setup ",setup_ms," ms")
	pool.queue_free()
	await flow._settle()
