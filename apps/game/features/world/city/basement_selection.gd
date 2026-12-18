extends PanelContainer

signal order(action: String, item: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Product := preload("../retail/goods_product.gd")
const BOX := preload("res://generated/starcity/art/icons/package.svg")
const ACTIONS := {
	"buy":["buy","deliver"], "stored":["list","take"], "personal":["deposit"], "shelf":["recall"]
}

var _words: Dictionary

func _ready() -> void:
	custom_minimum_size.x = 456
	add_theme_stylebox_override("panel",Skylight.sheet())

func show_item(words: Dictionary, tab: String, item: Dictionary) -> void:
	_words = words
	for child in get_children():
		remove_child(child)
		child.queue_free()
	var body := Skylight.column(Skylight.pad(self,22,18),13)
	if item.is_empty():
		body.alignment = BoxContainer.ALIGNMENT_CENTER
		var mark := TextureRect.new()
		mark.texture = BOX
		mark.modulate = Palette.primary()
		mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		mark.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		mark.custom_minimum_size.y = 95
		body.add_child(mark)
		var heading := Skylight.label(_t("select"),24,Palette.muted())
		heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		body.add_child(heading)
		return
	var portrait := Product.thumbnail(item.art)
	portrait.custom_minimum_size.y = 130
	portrait.mouse_filter = MOUSE_FILTER_IGNORE
	Skylight.fill(portrait,true)
	body.add_child(portrait)
	var title := Skylight.label(item.name,26,Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	title.max_lines_visible = 2
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body.add_child(title)
	var row := Skylight.row(body,7)
	for source: String in ["personal","stored","shelf"]:
		_balance(row,source,item[source],tab == source)
	body.add_child(Skylight.label(_t("stack").format(item),20,Palette.muted()))
	var note := _hint(tab,item)
	if not note.is_empty():
		var label := Skylight.label(note,19,Palette.accent())
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		body.add_child(label)
	for verb: String in ACTIONS[tab]:
		var action := "warehouse_"+verb
		var button := Skylight.button(_t(verb),verb == ACTIONS[tab][0])
		button.name = "Warehouse_"+verb
		button.disabled = int(item.limits.get(action,0)) < 1
		button.pressed.connect(func(): order.emit(action,item))
		body.add_child(button)

func _balance(row: HBoxContainer, key: String, value: int, active: bool) -> void:
	var cell := PanelContainer.new()
	var bg := Palette.deep() if active else Palette.paper().lerp(Palette.primary(),.19)
	cell.add_theme_stylebox_override("panel",Skylight.panel(bg,8))
	Skylight.fill(cell)
	row.add_child(cell)
	var group := Skylight.column(Skylight.pad(cell,5,6),0)
	var label := Skylight.label(_t("tab_"+key),18,Palette.glow() if active else Palette.muted())
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	group.add_child(label)
	var number := Skylight.label(str(value),28,Color.WHITE if active else Palette.ink())
	number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	group.add_child(number)

func _hint(tab: String, item: Dictionary) -> String:
	if tab == "stored" and item.kind == "box" and item.reclaimable < item.stored:
		return _t("reclaim").format(item)
	if tab != "stored" and item.space == 0: return _t("full")
	if tab == "personal" and item.kind == "single" and int(item.limits.get("warehouse_deposit",0)) == 0:
		return _words["error.warehouse_draft"]
	if tab == "buy" and int(item.limits.get("warehouse_buy",0)) == 0:
		return _t("no_funds")
	if tab == "buy": return _t("price").format(item)
	if tab == "stored" and int(item.limits.get("warehouse_list",0)) == 0:
		return _t("shelf_full")
	return ""

func _t(key: String) -> String:
	return _words["basement."+key]
