extends ColorRect

const Practice = preload("res://features/decks/practice/practice.tscn")
const Exchange = preload("res://features/decks/workshop/ydk_exchange.gd")
const Recipes = preload("res://features/decks/workshop/recipe_dialog.gd")
var _page: Control
var _layout: Control
var _return_to: Control
var _edit: Callable
var _practice: Control
var _style_changed := false

func setup(page: Control, edit: Callable, tool: String) -> void:
	_page = page
	_edit = edit
	_layout = page.get_node("%Layout")
	_return_to = get_viewport().gui_get_focus_owner()
	_layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	color = Color("030e1bd9")
	if tool == "draw":
		_draw_hand()
	elif tool in ["recipes","save"]:
		var recipes := Recipes.new()
		add_child(recipes)
		recipes.dismissed.connect(_close)
		recipes.applied.connect(_imported)
		recipes.edited.connect(page.apply_draft)
		recipes.setup(page.words,edit,page.draft,tool=="save",page.cards)
	else:
		var dialog := Exchange.new()
		add_child(dialog)
		dialog.dismissed.connect(_close)
		dialog.applied.connect(_imported)
		dialog.setup(page.words,edit,page.draft.revision)

func _imported(draft: Dictionary) -> void:
	if draft.id != _page.draft.id: _page._select_first(draft)
	_page.apply_draft(draft)
	_close()

func _draw_hand() -> void:
	var result: Dictionary = _edit.call(_page.draft.revision,"draw",0,"","")
	if result.has("error"):
		_close()
		return
	if is_instance_valid(_practice):
		remove_child(_practice)
		_practice.queue_free()
	_practice = Practice.instantiate()
	_practice.name = "Trial"
	add_child(_practice)
	_practice.intent.connect(_practice_intent)
	var text: Dictionary = _page.words.duplicate()
	text["practice.back"] = text["workshop.return"]
	_practice.setup({"text":text, "deck":_page.draft.name, "hand":_cards(result.hand),
		"main":_cards(_page.draft.main), "extra":_cards(_page.draft.extra)})

func _cards(codes: PackedInt32Array) -> Array:
	var result := []
	for code in codes: result.append(_page.cards[code])
	return result

func _practice_intent(action: String, data: Dictionary) -> void:
	match action:
		"practice": _draw_hand()
		"back": _close()
		"display":
			_style_changed = true
			_page.intent.emit(action,data)

func close_modal() -> bool:
	if is_instance_valid(_practice) and _practice.close_modal(): return true
	_close()
	return true

func _close() -> void:
	if is_queued_for_deletion(): return
	# 试手可多次换框或重抽。返回时一次性刷新原有卡面，保留草稿、焦点和滚动位置。
	if _style_changed: _page.card_style_changed.emit()
	hide()
	queue_free()
	_layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	if is_instance_valid(_return_to) and _return_to.is_visible_in_tree():
		_return_to.grab_focus.call_deferred()
