extends RefCounted
## 对战和观战共用同一份出战目录。桥接视图只读，回调和显示名限于本页。
const Origins = preload("res://generated/egogui/decks/deck_origins.gd")
const Style = preload("res://generated/egogui/skin.gd")

var request: Callable
var cover: Callable
var authorize: Callable
var external := {}

func _init(fetch: Callable, artwork: Callable, confirm: Callable) -> void:
	request = fetch
	cover = artwork
	authorize = confirm

func populate(page: Control, model: Dictionary) -> bool:
	var words: Dictionary = model.text
	var result: Dictionary = request.call()
	if result.get("loading",false):
		var wait := Style.button(words["library.reading"]+"    ·    "+words["common.back"])
		wait.name = "Back"
		page.canvas.add_child(wait)
		wait.custom_minimum_size = Vector2(385,74)
		wait.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
		wait.pressed.connect(func(): page.intent.emit("back",{}))
		wait.grab_focus()
		while result.get("loading",false):
			await page.get_tree().create_timer(0.08).timeout
			if not is_instance_valid(page) or not page.is_visible_in_tree(): return false
			result = request.call()
		page.canvas.remove_child(wait)
		wait.queue_free()
	if result.get("decks",[]).is_empty():
		page.intent.emit("back",{})
		return false
	model.roster_issue = result.get("issue","")
	model.decks = present(result.decks,words)
	for deck: Dictionary in model.decks:
		if deck.external and not deck.has("issue"): external[deck.id] = true
	return true

func present(records: Array, words: Dictionary) -> Array:
	var choices := records.duplicate(true)
	for deck: Dictionary in choices:
		deck.origin = Origins.caption(deck,words)
		deck.tag = deck.origin
		deck.cover = cover
	return choices

func needs_approval(seats: PackedStringArray) -> bool:
	for id in seats:
		if external.has(id): return true
	return false
