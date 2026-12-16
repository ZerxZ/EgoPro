extends Control

const Palette := preload("res://generated/egogui/palette.gd")

const Skylight := preload("res://generated/egogui/skin.gd")

@export var font: Font
var current: Control
var screen := ""
var revision := -1
var _return_focus := {}
var _shop_return := {}
var _shop_view := {}
var _notice_id := 0
var _on_intent: Callable

func _ready() -> void:
	preload("res://generated/egogui/cards/badge_atlas.gd").install(get_tree().root)
	theme = Theme.new()
	theme.default_font = preload("res://bootstrap/typefaces.gd").install(get_tree().root,font)
	theme.set_font("font","Button",get_tree().root.get_meta("card_emphasis"))
	var style := Skylight.panel(Color("8e2636f8"))
	style.set_content_margin_all(16)
	$Notice.add_theme_stylebox_override("normal", style)
	resized.connect(_safe_area)
	if OS.has_feature("mobile"):
		# 横屏翻转和系统手势栏变化不一定会改变窗口尺寸。
		var insets := Timer.new()
		insets.wait_time = 0.5
		insets.timeout.connect(_safe_area)
		add_child(insets)
		insets.start()
	_safe_area()
	$BackendBridge.Changed.connect(_navigate)
	$BackendBridge.Rejected.connect(_notice)
	get_tree().root.set_meta("save_art_window",$BackendBridge.SaveArtWindow)
	$BackendBridge.Boot()

func _safe_area() -> void:
	var safe := Rect2(Vector2.ZERO, size)
	if OS.has_feature("mobile"):
		var physical := Rect2(DisplayServer.get_display_safe_area())
		if physical.has_area():
			var bounds := safe.intersection(get_viewport().get_screen_transform().affine_inverse() * physical)
			if bounds.has_area(): safe = bounds
	if $Pages.get_rect().is_equal_approx(safe): return
	$Pages.position = safe.position
	$Pages.size = safe.size

func _navigate(model: Dictionary) -> void:
	if model.has("display"):
		for key in model.display:
			get_tree().root.set_meta(key,model.display[key])
		if model.display.has("sound_effects"): GameSfx.set_enabled(model.display.sound_effects)
		Palette.configure(get_tree().root)
	if model.has("refresh"):
		if model.screen == screen and model.revision == revision + 1 and current.has_method("refresh"):
			current.intent.disconnect(_on_intent)
			revision = model.revision
			_connect_intent()
			$Notice.hide()
			current.refresh(model)
		return
	var focus := get_viewport().gui_get_focus_owner()
	if screen == "dialogue" and model.screen == "dialogue":
		current.carry_portrait(model)
	if screen=="booster": _shop_view = current.catalog_state()
	if model.screen=="booster":
		model["catalog_state"] = _shop_view
		model["from_draft"] = not _shop_return.is_empty() or screen=="workshop"
	elif model.screen not in ["retail","reveal","singles"]:
		_shop_view = {}
	if screen == model.screen and screen=="retail":
		model["catalog_state"] = current.catalog_state()
	if screen == "workshop" and model.screen in ["booster","retail","singles"]:
		_shop_return = current.shop_bookmark()
	elif model.screen not in ["booster","retail","reveal","singles"]:
		if model.screen == "workshop" and not _shop_return.is_empty():
			model["shop_return"] = _shop_return
		_shop_return = {}
	if current:
		if focus and current.is_ancestor_of(focus):
			_return_focus[screen] = focus.name
		current.hide()
		current.queue_free()
	var previous := screen
	screen = model.screen
	revision = model.revision
	$Notice.hide()
	$Backdrop.show_scene(model.background, screen)
	current = preload("res://bootstrap/routes.gd").instantiate(screen,model.get("free",false))
	$Pages.add_child(current)
	_connect_intent()
	if screen == "workshop":
		var version := revision
		var edit := func(draft: int, action: String, code: int, zone: String, text: String):
			return $BackendBridge.EditDraft(version,draft,action,code,zone,text)
		current.bind_editor(edit,func(keys: PackedInt32Array): return $BackendBridge.ReadWorkshopArt(version,keys))
		current.tools_requested.connect(_open_workshop_tool.bind(current,edit))
	if screen == "arena":
		var ticket := revision
		var pictures := preload("res://features/duel/local_match_art.gd").new()
		current.add_child(pictures)
		pictures.poll = func(keys: PackedInt32Array): return $BackendBridge.ReadWatchArt(ticket,keys)
		var cover := func(code: int): return pictures.frame($BackendBridge.ReadWatchCover(ticket,code))
		current.bind_catalog(
			func(): return $BackendBridge.FreeCatalog(ticket),cover,
			func(lineup: PackedStringArray, open: bool, action: String, index: int):
				return $BackendBridge.ConfirmWatch(ticket,lineup,open,action,index))
		current.bind_ygopro2(func(action: String, path: String):
			if action!="poll": pictures.reset()
			return $BackendBridge.WatchCatalog(ticket,action,path))
		current.bind_feed(
			func(people: PackedStringArray, decks: PackedStringArray, open: bool, path: String): return $BackendBridge.Watch(ticket,people,decks,open,path),
			func(): return pictures.frame($BackendBridge.ReadWatchFrame(ticket)),
			func(): return $BackendBridge.WatchStatus(ticket),
			func():
				var seats: Array = $BackendBridge.ReadScout(ticket)
				for seat: Dictionary in seats: pictures.frame(seat)
				return seats)
	var art: Node
	if model.get("client_sources",false) or model.get("loading_cards",false) or model.get("local_art",false) or screen in ["duel","replay"]:
		var page := revision
		art = preload("res://features/duel/local_match_art.gd").new()
		current.add_child(art)
		art.poll = func(keys: PackedInt32Array): return $BackendBridge.ReadWorkshopArt(page,keys)
		if model.get("local_art",false): art.frame(model)
		if model.get("client_sources",false):
			var request := func(action: String, index: int, zone: String, value: String):
				var result: Dictionary = $BackendBridge.ReadLibrary(page,action,index,zone,value)
				if result.has("decks"): art.reset()
				if result.has("decks") or result.has("cards") or result.has("external"):
					art.frame(result)
				return result
			current.bind_library(request,func(code: int): return art.frame($BackendBridge.ReadLibraryCover(page,code)))
		elif model.get("loading_cards",false):
			_restore_story_cards(page,art)
	if screen == "duel":
		var epoch := revision
		var free: bool = model.get("free_duel",false)
		if free:
			current.bind_catalog(
				func(): return $BackendBridge.FreeCatalog(epoch),
				func(code: int): return art.frame($BackendBridge.ReadLibraryCover(epoch,code)),
				func(lineup: PackedStringArray, mode: int, action: String, index: int):
					return $BackendBridge.ConfirmFreePlay(epoch,lineup,mode,action,index))
		current.bind_match(
			func(decks: PackedStringArray, mode: int):
				if free: return $BackendBridge.StartFreePlay(epoch,decks,mode)
				if decks.size()==4: $BackendBridge.PlayTag(epoch,decks,mode)
				else: $BackendBridge.Play(epoch,decks[0],decks[1])
				return true,
			func():
				var state: Dictionary = $BackendBridge.ReadSeat(epoch)
				return art.frame(state) if art else state,
			func(session: String, prompt: int, choices: PackedInt32Array):
				return $BackendBridge.Respond(epoch,session,prompt,choices),
			func(): $BackendBridge.LeaveSeat(epoch),
			func(): return art.frame($BackendBridge.ReadPartner(epoch)),
			func(session: String, prompt: int, choices: PackedInt32Array):
				return $BackendBridge.PreviewMaterials(epoch,session,prompt,choices),
			func():
				var failure: Dictionary = $BackendBridge.ReadSeatFault(epoch)
				return art.frame(failure) if art else failure)
	if screen=="replay":
		var version := revision
		current.bind_replay(func(index:int): return art.frame($BackendBridge.ReadReplay(version,index)))
	if screen in ["duel","arena","replay"]:
		var root := get_tree().root
		model["sleeve"] = root.get_meta("sleeves")[root.get_meta("sleeve_id")]
	current.setup(model)
	if previous != "" and previous != screen and screen not in ["dialogue","reveal","practice"]:
		GameSfx.play(self, &"page")
	if _return_focus.has(screen) and previous != "dialogue" and screen not in ["registration","draft"]:
		var old := current.find_child(_return_focus[screen], true, false) as BaseButton
		if old and not model.get("auto_challenge",false):
			_restore_button.call_deferred(old)
	# 同一段对白由舞台局部叠化。整页再次淡入会让背景与文字闪暗。
	if (previous == "dialogue" and screen == previous) or get_tree().root.get_meta("reduce_motion",false): return
	var tween := current.create_tween()
	current.modulate.a = 0.48
	tween.tween_property(current, "modulate:a", 1.0, 0.14)

func _restore_story_cards(page: int, art: Node) -> void:
	while is_inside_tree() and revision==page:
		await get_tree().create_timer(0.1).timeout
		if not is_inside_tree() or revision!=page or not is_instance_valid(art): return
		var state: Dictionary = $BackendBridge.ReadStoryCatalog(page)
		if state.get("loading_cards",false): continue
		if not state.is_empty(): current.refresh_story_cards(art.frame(state))
		return

func _restore_button(button: BaseButton) -> void:
	if not is_instance_valid(button) or button.disabled or not button.is_visible_in_tree(): return
	if button.get_focus_mode_with_override()!=Control.FOCUS_NONE: button.grab_focus()

func _connect_intent() -> void:
	_on_intent = _dispatch.bind(revision, current)
	current.intent.connect(_on_intent)

func _open_workshop_tool(tool: String, source: Control, edit: Callable) -> void:
	if source != current or source.canvas.has_node("WorkshopTools"): return
	if tool == "duel":
		source.intent.emit("duel",{})
		return
	var dialog := preload("res://features/decks/workshop/workshop_tools.gd").new()
	dialog.name = "WorkshopTools"
	source.canvas.add_child(dialog)
	dialog.setup(source,edit,tool)

func _dispatch(action: String, data: Dictionary, expected: int, source: Control) -> void:
	if expected == revision and source == current:
		$BackendBridge.Dispatch(expected, action, data)

func _notice(reason: String) -> void:
	GameSfx.play(self, &"error")
	_notice_id += 1
	var id := _notice_id
	$Notice.text = reason
	$Notice.show()
	await get_tree().create_timer(3.0).timeout
	if is_instance_valid(current) and _notice_id == id:
		$Notice.hide()

func _unhandled_input(event: InputEvent) -> void:
	if not event.is_action_pressed("ui_cancel") or screen in ["", "title"]:
		return
	if current and current.has_method("close_modal") and current.close_modal():
		get_viewport().set_input_as_handled()
		return
	if get_viewport().gui_get_focus_owner() is LineEdit or get_viewport().gui_get_focus_owner() is TextEdit:
		return
	get_viewport().set_input_as_handled()
	_dispatch("back", {}, revision, current)
