extends "virtual_card_grid.gd"

signal created(slot: Button)

const Slot = preload("slot.gd")
var _selected := 0
var _counts := {}
var _favorites := PackedInt32Array()

func _create(card: Dictionary) -> Button:
	var tile := Slot.new()
	tile.setup(card,"pool","Pool_"+str(card.id))
	add_child(tile)
	created.emit(tile)
	return tile

func _bind(button: Button, card: Dictionary) -> void:
	var tile := button as Slot
	if not tile.visible or not is_same(tile.data,card):
		tile.name = "Pool_"+str(card.id)
		tile.show_card(card)
	tile.list_mode(_list_mode)
	_mark(tile)

func card(id: int) -> Dictionary:
	var tile := _cells.get(id) as Slot
	return tile.data if tile and visible else {}

func refresh_limits() -> void:
	for tile: Slot in _cells.values(): tile.refresh_limit()

func mark(code: int, counts: Dictionary, favorites: PackedInt32Array) -> void:
	_selected = code
	_counts = counts
	_favorites = favorites
	for tile: Slot in _cells.values(): _mark(tile)

func _mark(tile: Slot) -> void:
	var id: int = tile.data.id
	tile.mark(id==_selected,_counts.get(id,0),_favorites.has(id))
