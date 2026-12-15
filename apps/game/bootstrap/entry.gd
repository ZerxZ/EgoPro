extends Control

const Skylight := preload("res://generated/egogui/skin.gd")

@export var font: Font
var current: Control
var screen := ""
var revision := -1
var _return_focus := {}
var _notice_id := 0
var _on_intent: Callable

func _ready() -> void:
	preload("res://generated/egogui/cards/badge_atlas.gd").install(get_tree().root)
	theme = Theme.new()
	theme.default_font = preload("res://bootstrap/typefaces.gd").install(get_tree().root,font)
	var style := Skylight.panel(Color("8e2636f8"))
	style.set_content_margin_all(16)
	$Notice.add_theme_stylebox_override("normal", style)
	resized.connect(_safe_area)
	_safe_area()
	$BackendBridge.Changed.connect(_navigate)
	$BackendBridge.Rejected.connect(_notice)
	$BackendBridge.Boot()

func _safe_area() -> void:
	var safe := Rect2(Vector2.ZERO, size)
	if OS.has_feature("mobile"):
		var physical := Rect2(DisplayServer.get_display_safe_area())
		if physical.has_area():
			safe = safe.intersection(get_viewport().get_screen_transform().affine_inverse() * physical)
	$Pages.position = safe.position
	$Pages.size = safe.size

func _navigate(model: Dictionary) -> void:
	if model.has("display"):
		for key in model.display:
			get_tree().root.set_meta(key,model.display[key])
	if model.has("refresh"):
		if model.screen == screen and model.revision == revision + 1 and current.has_method("refresh"):
			current.intent.disconnect(_on_intent)
			revision = model.revision
			_connect_intent()
			$Notice.hide()
			current.refresh(model)
		return
	var focus := get_viewport().gui_get_focus_owner()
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
	current = preload("res://bootstrap/routes.gd").instantiate(screen)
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
		current.bind_feed(
			func(people: PackedStringArray, decks: PackedStringArray, open: bool): return $BackendBridge.Watch(ticket,people,decks,open),
			func(): return $BackendBridge.ReadWatchFrame(ticket),
			func(): return $BackendBridge.WatchStatus(ticket),
			func(): return $BackendBridge.ReadScout(ticket))
	if screen == "duel":
		var epoch := revision
		current.bind_match(
			func(decks: PackedStringArray, mode: int):
				if decks.size()==4: $BackendBridge.PlayTag(epoch,decks,mode)
				else: $BackendBridge.Play(epoch,decks[0],decks[1]),
			func(): return $BackendBridge.ReadSeat(epoch),
			func(session: String, prompt: int, choices: PackedInt32Array):
				return $BackendBridge.Respond(epoch,session,prompt,choices),
			func(): $BackendBridge.LeaveSeat(epoch),
			func(): return $BackendBridge.ReadPartner(epoch),
			func(session: String, prompt: int, choices: PackedInt32Array):
				return $BackendBridge.PreviewMaterials(epoch,session,prompt,choices),
			func(): return $BackendBridge.ReadSeatFault(epoch))
	if screen in ["duel","arena"]:
		var root := get_tree().root
		model["sleeve"] = root.get_meta("sleeves")[root.get_meta("sleeve_id")]
	current.setup(model)
	if _return_focus.has(screen) and previous != "dialogue" and screen != "registration":
		var old := current.find_child(_return_focus[screen], true, false) as BaseButton
		if old and not old.disabled and old.is_visible_in_tree():
			old.grab_focus.call_deferred()
	if get_tree().root.get_meta("reduce_motion",false): return
	var tween := current.create_tween()
	current.modulate.a = 0.48
	tween.tween_property(current, "modulate:a", 1.0, 0.14)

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
