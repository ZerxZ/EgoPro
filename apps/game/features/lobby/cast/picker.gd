extends Control

const Palette := preload("res://generated/egogui/palette.gd")

signal confirmed(ids: Array)
signal cancelled

const Skylight := preload("res://generated/egogui/skin.gd")
const Album := preload("res://features/lobby/album/album.tscn")
const ResidentButton := preload("res://features/lobby/cast/resident_button.gd")

var _words: Dictionary
var _names := {}
var _selected: Array[String] = []
var _tiles: Array[ResidentButton] = []
var _previous: Control
var _confirm: Button
var _hint: Label
var _total: Label
var _closing := false
var _album: Control
var _browse: Button


func setup(residents: Array, selected: Array, words: Dictionary) -> void:
	_words = words
	_previous = get_viewport().gui_get_focus_owner()
	var surface := Skylight.sheet()
	surface.set_content_margin_all(26)
	surface.border_width_top = 7
	surface.border_color = Palette.primary()
	$Sheet.add_theme_stylebox_override("panel", surface)
	var title := Skylight.label(_words["cast.heading"], 34, Palette.ink())
	Skylight.fill(title)
	%Header.add_child(title)
	_total = Skylight.label("", 23, Palette.accent())
	%Header.add_child(_total)
	_make_roster(residents)
	var prints := residents.filter(func(person): return person.has("keepsake"))
	if not prints.is_empty():
		_browse = Skylight.button(_words["cast.album"])
		_browse.name = "OpenAlbum"
		_browse.pressed.connect(_open_album.bind(prints))
		%Header.add_child(_browse)
	for id in selected:
		if _names.has(id) and not _selected.has(id) and _selected.size() < 3:
			_selected.append(id)
	_hint = Skylight.label("", 21, Palette.muted())
	Skylight.fill(_hint)
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	%Footer.add_child(_hint)
	var cancel := Skylight.button(_words["cast.cancel"])
	cancel.name = "CancelCast"
	cancel.pressed.connect(_close.bind(false))
	%Footer.add_child(cancel)
	_confirm = Skylight.button(_words["cast.confirm"], true)
	_confirm.name = "ConfirmCast"
	_confirm.custom_minimum_size = Vector2(176, 68)
	_confirm.pressed.connect(_close.bind(true))
	%Footer.add_child(_confirm)
	resized.connect(_adapt)
	_adapt()
	_refresh()
	var first: Control = cancel if _tiles.is_empty() else _tiles[0]
	first.grab_focus.call_deferred()


func _open_album(prints: Array) -> void:
	if _album: return
	$Sheet.hide()
	_album = Album.instantiate()
	add_child(_album)
	_album.dismissed.connect(_leave_album)
	_album.setup(prints, _words)


func _leave_album() -> void:
	_album.hide()
	_album.queue_free()
	_album = null
	$Sheet.show()
	_browse.grab_focus()


func _make_roster(residents: Array) -> void:
	var families := {}
	var labels := {}
	for person in residents:
		if _names.has(person.id):
			continue
		_names[person.id] = person.name
		var members: Array = families.get_or_add(person.family_id, [])
		if not labels.has(person.family_id) or person.family != person.family_id:
			labels[person.family_id] = person.family
		members.append(person.id)
		var button := ResidentButton.new()
		button.name = "Resident_%d" % _tiles.size()
		button.configure(person)
		button.pressed.connect(_toggle.bind(person.id))
		_tiles.append(button)
		%People.add_child(button)
	for family in families:
		if family.is_empty() or families[family].size() > 3:
			continue
		var group := Skylight.button(labels[family])
		group.name = "Family_%d" % %Groups.get_child_count()
		group.pressed.connect(_replace.bind(families[family]))
		%Groups.add_child(group)
	var clear := Skylight.button(_words["cast.clear"])
	clear.name = "ClearCast"
	clear.pressed.connect(_replace.bind([]))
	%Groups.add_child(clear)


func _adapt() -> void:
	if size.x < 1 or size.y < 1:
		return
	var compact := size.x < 1050
	var sheet := Vector2(minf(size.x - 56, 1220), minf(size.y - 60, 700))
	if compact:
		sheet = Vector2(size.x - 32, minf(size.y - 58, 1100))
	%People.columns = 2 if compact else 3
	$Sheet.size = sheet
	$Sheet.position = (size - sheet) * 0.5
	for tile in _tiles:
		tile.custom_minimum_size.y = 222 if compact else 178


func _replace(ids: Array) -> void:
	_selected.assign(ids)
	_refresh()


func _toggle(id: String) -> void:
	if _selected.has(id):
		_selected.erase(id)
	else:
		if _selected.size() == 3:
			_selected.pop_front()
		_selected.append(id)
	_refresh()


func _refresh() -> void:
	for button in _tiles:
		button.mark(_selected.find(button.member_id))
	_confirm.disabled = _selected.is_empty()
	_total.text = _words["cast.count"].format({"count": _selected.size()})
	var key := "cast.max" if _selected.size() == 3 else "cast.guide"
	_hint.text = _words["cast.empty" if _selected.is_empty() else key]
	_trap_focus()


func _trap_focus() -> void:
	var items := %Groups.get_children() + %People.get_children()
	if _browse: items.push_front(_browse)
	for control in %Footer.get_children():
		if control is Button and not control.disabled:
			items.append(control)
	for i in items.size():
		var button: Button = items[i]
		button.focus_previous = button.get_path_to(items[i - 1])
		button.focus_next = button.get_path_to(items[(i + 1) % items.size()])


func _input(event: InputEvent) -> void:
	if _closing or _album or not is_visible_in_tree():
		return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_close(false)
		return
	for action in ["ui_left", "ui_right", "ui_up", "ui_down"]:
		if not event.is_action_pressed(action):
			continue
		var current := get_viewport().gui_get_focus_owner()
		get_viewport().set_input_as_handled()
		if not current or not is_ancestor_of(current):
			%Footer.get_node("CancelCast").grab_focus()
			return
		var direction := ["ui_left", "ui_up", "ui_right", "ui_down"].find(action)
		var next := current.find_valid_focus_neighbor(direction)
		if next and is_ancestor_of(next):
			next.grab_focus()
		return


func _gui_input(event: InputEvent) -> void:
	if _album: return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if not $Sheet.get_rect().has_point(event.position):
			accept_event()
			_close(false)


func _close(save: bool) -> void:
	if _closing:
		return
	_closing = true
	hide()
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus()
	if save:
		confirmed.emit(_selected.duplicate())
	else:
		cancelled.emit()
