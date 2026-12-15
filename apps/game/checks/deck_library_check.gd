extends RefCounted
## 默认配置只读本次运行生成的样库。实装检查单独指定，不留图、不输出文件名和构筑。
static func run(flow: Node) -> void:
	await flow._press("Loadout")
	if "01e-library-live" in flow.shot_names:
		await _installed(flow)
		return
	var clients: bool = "01e-clients" in flow.shot_names
	await flow._page("draft","" if clients else "01e-library")
	if flow.failed: return
	var library: Control = flow.app.current
	var grid: ScrollContainer = library.get_node("%DeckGrid")
	var first := library.find_child("Choice_0",true,false) as Button
	if not first or first.get_node("%Covers").get_child_count()!=3 or grid.get_h_scroll_bar().visible:
		flow._fail("missing covers or horizontal overflow")
		return
	var search := library.get_node("%SearchDeck") as LineEdit
	search.grab_focus()
	search.text = library._all[0].name
	search.text_changed.emit(search.text)
	await flow._settle()
	if not library.find_child("Choice_0",true,false) or library.find_child("Choice_5",true,false):
		flow._fail("deck search did not preserve the matching id")
		return
	library.close_modal()
	await flow._settle()
	await flow._press("Origin_personal")
	if library._choice or not library.get_node("%ConfirmDeck").disabled:
		flow._fail("empty personal filter retained an unrelated deck")
		return
	await flow._press("Origin_base")
	if library.find_child("NewDeck",true,false) or not library.find_child("Choice_5",true,false):
		flow._fail("preset filter did not hide the blank slot")
		return
	await flow._press("Origin_mod")
	if library._entries.is_empty() or library._entries[0].addon.is_empty():
		flow._fail("mod deck is missing its manifest name")
		return
	var mod_tile := library.find_child("Choice_"+str(library._entries[0].index),true,false)
	if not mod_tile or not mod_tile.get_node("SourceBadge").text.contains(library._entries[0].addon):
		flow._fail("missing mod source badge")
		return
	await flow._press("Origin_all")
	var chosen: String = library._all[5].id
	await flow._press("NewDeck")
	if flow.failed: return
	var editor: Control = flow.app.current
	if editor.find_child("SourcesBack",true,false):
		flow._fail("the editor opened a source dialog automatically")
		return
	if clients:
		var folder := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
		preload("catalog_art_check.gd").prepare(editor,folder,10)
	await flow._page("workshop")
	if flow.failed: return
	if not editor.draft.main.is_empty():
		flow._fail("plus did not open a blank draft")
		return
	await flow._press("Back")
	if clients:
		await _check_sources(flow,flow.app.current)
		if flow.failed: return
	await flow._press("Choice_5")
	await flow._press("EditDeck")
	await flow._page("workshop")
	if flow.failed: return
	if flow.app.current.draft.id!=chosen:
		flow._fail("wrong deck opened after filtering")
		return
	await flow._press("Recipes")
	await flow._page("workshop","01e-recipes")
	await flow._press("CloseRecipes")
	if "01e-clients" in flow.shot_names:
		await preload("client_recipe_check.gd").sample(flow,flow.app.current)
	if flow.failed: return
	await flow._press("Back")
	await _wait_for_decks(flow)
	await flow._page("draft")
	if flow.failed: return
	if flow.app.current._choice!=chosen or flow.get_viewport().gui_get_focus_owner().name!="Choice_5":
		flow._fail("returning from editor lost the selected deck")
		return
	await flow._press("ConfirmDeck")
	await flow._page("home")
	if flow.failed: return
	if "35-lineup" in flow.shot_names:
		await preload("free_duel_check.gd").preview(flow)
		if flow.failed: return
	print("GAME FLOW OK / deck library / search + create + edit + equip")
	flow.get_tree().quit(0)

static func _wait_for_decks(flow: Node) -> void:
	for i in 950:
		if not flow.app.current._loading and not flow.app.current._sheet: break
		await flow.get_tree().process_frame
	await flow._settle()

static func manage_from_editor(flow: Node) -> void:
	await flow._press("Back")
	if flow.failed: return
	await _wait_for_decks(flow)
	await flow._press("ManageSources")

static func return_to_editor(flow: Node) -> void:
	if flow.failed: return
	await _wait_for_decks(flow)
	await flow._press("EditDeck")
	await flow._page("workshop")

static func _check_sources(flow: Node, library: Control) -> void:
	var folder := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
	await flow._press("ManageSources")
	if flow.failed: return
	library._sheet.set_directory(folder.path_join("Games/MDPro3"),0)
	library._sheet.set_directory(folder,1)
	library._sheet.set_directory(folder.path_join("Games/YGOPro2"),2)
	await flow._settle()
	await flow._press("SourceApply")
	await _wait_for_decks(flow)
	if flow.failed: return
	await preload("catalog_art_check.gd").wait_ready(flow,library.get_node("LocalArtStream"))
	await flow._page("draft","01e-library")
	var original: String = library._choice
	await flow._press("BrowseLibrary")
	if flow.failed: return
	if library._sheet.find_child("LocalAdd",true,false) or library._sheet._total<13:
		flow._fail("loadout card browser exposed draft controls or missed cards")
		return
	await flow._press("LocalMonster")
	await flow._press("LocalInspect")
	await flow._press("CloseCardZoom")
	await flow._press("CloseLocal")
	if flow.failed: return
	if library._choice!=original or not library.get_node("%BrowseLibrary").has_focus():
		flow._fail("browsing cards changed selection or lost focus")
		return
	var counts := {"mdpro":1,"ygopro":7,"ygopro2":1}
	var selected := ""
	for key: String in counts:
		await flow._press("Origin_"+key)
		if library._entries.size()!=counts[key]:
			flow._fail("missing client decks for "+key)
			return
		var first: Dictionary = library._entries[0]
		var tile := library.find_child("Choice_"+str(first.index),true,false)
		if not tile or first.source!=key or first.bot or tile.get_node("SourceBadge").text!=library.words["workshop.local_"+key]:
			flow._fail("regular client deck or source badge lost")
			return
		selected = first.id
	await flow._press("ConfirmDeck")
	await flow._page("workshop")
	if flow.failed: return
	if flow.app.current.draft.id!=selected or flow.app.current.draft.main.size()!=44:
		flow._fail("wrong client deck opened")
		return
	await flow._press("Back")
	await _wait_for_decks(flow)
	if flow.app.current._choice!=selected:
		flow._fail("client selection lost when returning from editor")
		return
	await flow._press("Origin_base")
	print("LIBRARY OK / mod + 3 desktop sources + independent draft")

static func _installed(flow: Node) -> void:
	if OS.get_environment("EGOPRO_CDB_SAMPLE")!="all":
		flow._fail("01e-library-live requires EGOPRO_CDB_SAMPLE=all")
		return
	await flow._press("ManageSources")
	await flow._press("SourceApply")
	if flow.failed: return
	await _wait_for_decks(flow)
	var ids: Array = flow.app.current._all.map(func(item: Dictionary): return item.id)
	await flow._press("Back")
	await flow._press("Reload")
	await flow._press("Loadout")
	if flow.failed: return
	await _wait_for_decks(flow)
	if ids!=flow.app.current._all.map(func(item: Dictionary): return item.id):
		flow._fail("saved sources did not restore the full catalog")
		return
	for key in ["mdpro","ygopro","ygopro2"]:
		await flow._press("Origin_"+key)
		if flow.failed: return
		var rows: Array = flow.app.current._entries
		var bots := rows.filter(func(row: Dictionary): return row.get("bot",false)).size()
		var usable := rows.filter(func(row: Dictionary): return row.get("issue","invalid")=="" and row.main_count>=40)
		var missing := rows.filter(func(row: Dictionary): return row.get("issue")=="missing").size()
		var invalid := rows.filter(func(row: Dictionary): return row.get("issue")=="invalid").size()
		print("LIBRARY LIVE / %s / regular=%d bots=%d full=%d missing=%d invalid=%d" % [key,rows.size()-bots,bots,usable.size(),missing,invalid])
		if usable.is_empty() or bots==0:
			flow._fail("no usable installed deck for "+key)
			return
		var selected: Dictionary = usable[0]
		flow.app.current.get_node("%DeckGrid").focus_entry(rows.find(selected))
		await flow._settle()
		await flow._press("Choice_"+str(selected.index))
		await flow._press("ConfirmDeck")
		await flow._page("workshop")
		if flow.failed: return
		if flow.app.current.draft.id!=selected.id:
			flow._fail("mismatched installed deck")
			return
		await flow._press("Back")
		await _wait_for_decks(flow)
		var library: Control = flow.app.current
		var button := library.find_child("Choice_"+str(selected.index),true,false)
		if not button or not button.has_focus() or library._choice!=selected.id:
			var grid := library.get_node("%DeckGrid") as ScrollContainer
			flow._fail("lost client focus / selected=%s tile=%s offset=%d" % [library._choice==selected.id,button!=null,grid.scroll_vertical])
			return
	print("GAME FLOW OK / installed deck library / count=",ids.size())
	flow.get_tree().quit(0)
