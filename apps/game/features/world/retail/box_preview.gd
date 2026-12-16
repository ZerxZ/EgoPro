extends HBoxContainer
## 牌盒从本款实际卡表取图，点开后仍查看完整配方。

const DeckTile := preload("res://generated/egogui/decks/deck_tile.tscn")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

func setup(words: Dictionary, item: Dictionary, store: Dictionary) -> Button:
	add_theme_constant_override("separation",24)
	var tile: Button = DeckTile.instantiate()
	tile.name = "Contents"
	tile.custom_minimum_size = Vector2(220,218)
	add_child(tile)
	var accent := Color.from_string(item.accent,Palette.glow())
	tile.setup(words["retail.contents"],_covers(store,item.art),accent)
	tile.accessibility_name = words["retail.contents"] + "  " + item.name
	tile.tooltip_text = tile.accessibility_name
	var info := Skylight.column(self,9)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var title := Skylight.label(item.name,29,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(title)
	var tag := Skylight.label(item.tag,21,accent.lightened(0.43))
	tag.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(tag)
	var description := Skylight.label(item.description,20,Skylight.FOG)
	description.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	description.max_lines_visible = 4
	description.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(description)
	info.add_child(Skylight.label(words["retail.recipe"].format(item),22,Palette.gold()))
	return tile

func _covers(store: Dictionary, cover: String) -> Array:
	var cards := []
	for zone in ["extra","main"]:
		for entry in store[zone]:
			if entry.card.get("art","") == cover:
				cards.push_front(entry.card)
			elif cards.size() < 3:
				cards.append(entry.card)
	return cards.slice(0,3)
