extends VBoxContainer
## 同一次逛店只传递搜索词、库存筛选和页码。翻页不改变正在查看的商品。

signal picked(id: String)

const ShelfItem := preload("shelf_item.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const PAGE_SIZE := 3
const GAP := 12

var chosen: Dictionary
var _store: Dictionary
var _words: Dictionary
var _bar := preload("res://generated/egogui/catalog_filters.gd").new()
var _list: VBoxContainer
var _empty: PanelContainer
var _pager: HBoxContainer
var _previous: Button
var _page_number: Label
var _next: Button
var _matches: Array
var _page := 0
var _height := 634.0
var _locked := false


func setup(store: Dictionary, words: Dictionary, state: Dictionary) -> void:
	_store = store
	_words = words
	_locked = store.has("quote")
	add_theme_constant_override("separation",GAP)
	for item in store.products:
		if item.id == store.id:
			chosen = item
			break
	_filters(state)
	_list = Skylight.column(self,GAP)
	Skylight.fill(_list,true)
	_empty = PanelContainer.new()
	_empty.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),0.93),9))
	Skylight.fill(_empty,true)
	add_child(_empty)
	var message := Skylight.column(_empty,22)
	message.alignment = BoxContainer.ALIGNMENT_CENTER
	var caption := Skylight.label(_words["retail.no_matches"],24,Color.WHITE)
	caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	message.add_child(caption)
	var reset := _button(message,"RetailReset","reset")
	reset.size_flags_horizontal = SIZE_SHRINK_CENTER
	reset.pressed.connect(_bar.reset)
	_pager = Skylight.row(self,GAP)
	_previous = _button(_pager,"RetailPrev","previous")
	_previous.pressed.connect(_flip.bind(-1))
	_page_number = _badge("RetailPage")
	Skylight.fill(_page_number)
	_pager.add_child(_page_number)
	_next = _button(_pager,"RetailNext","next")
	_next.pressed.connect(_flip.bind(1))
	_filter(state.get("page",-1))
	if not _locked: _focus_selection.call_deferred()


func catalog_state() -> Dictionary:
	var result := _bar.state()
	result["page"] = _page
	return result


func _filters(state: Dictionary) -> void:
	add_child(_bar)
	_bar.setup("Retail",_words["retail.search"],_words["retail.all"],_words["retail.in_stock"],_words["retail.count"],state,_locked)
	_bar.changed.connect(_filter.bind(0))
	_bar.submitted.connect(func():
		if _list.get_child_count(): _list.get_child(0).grab_focus())


func _button(parent: Control, id: String, key: String) -> Button:
	var button := Skylight.button(_words["retail."+key])
	button.name = id
	button.disabled = _locked
	parent.add_child(button)
	return button


func _badge(id: String) -> Label:
	var label := Skylight.label("",20,Color.WHITE)
	label.name = id
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var bg := Skylight.panel(Palette.deep(),7)
	bg.content_margin_left = 10
	bg.content_margin_right = 10
	label.add_theme_stylebox_override("normal",bg)
	return label


func _filter(page: int) -> void:
	_matches = _bar.matching(_store.products,"quantity",["id","name","tag","description","keywords"])
	_empty.visible = _matches.is_empty()
	_list.visible = not _empty.visible
	_pager.visible = _matches.size() > PAGE_SIZE
	# 从故事构筑直接进入时展示指定款式，普通切换按上次页码定位。
	if page < 0: page = floori(float(_matches.find(chosen)) / PAGE_SIZE)
	_render(page)


func _flip(direction: int) -> void:
	_render(_page + direction)
	if (direction < 0 and _previous.disabled) or (direction > 0 and _next.disabled):
		_focus_selection()


func _render(page: int) -> void:
	var pages := maxi(1,ceili(float(_matches.size())/PAGE_SIZE))
	_page = clampi(page,0,pages-1)
	_previous.disabled = _locked or _page == 0
	_next.disabled = _locked or _page == pages-1
	_page_number.text = _words["retail.page"].format({"page":_page+1,"pages":pages})
	for old in _list.get_children():
		_list.remove_child(old)
		old.queue_free()
	for item in _matches.slice(_page*PAGE_SIZE,(_page+1)*PAGE_SIZE):
		var active: bool = item.id == _store.id
		var tile := ShelfItem.new()
		tile.setup(item,active,_words,_store.personal)
		_list.add_child(tile)
		if _locked:
			tile.disabled = true
			tile.add_theme_stylebox_override("disabled",tile.get_theme_stylebox("normal"))
			if not active: tile.modulate.a = 0.45
		else:
			tile.pressed.connect(picked.emit.bind(item.id))
	layout(_height)


func _focus_selection() -> void:
	if not is_visible_in_tree() or _locked: return
	var target: Control = _list.get_child(0) if _list.get_child_count() else _bar.stock
	for tile in _list.get_children():
		if tile.name == "SKU_"+_store.id:
			target = tile
			break
	# 仓库仍在前景时，延迟执行的目录初始化不得抢走弹窗焦点。
	if target.get_focus_mode_with_override() != Control.FOCUS_NONE:
		target.grab_focus()


func layout(height: float) -> void:
	_height = height
	var remaining := height - 62 - GAP * PAGE_SIZE
	if _pager.visible: remaining -= 62 + GAP
	for tile in _list.get_children(): tile.custom_minimum_size.y = floorf(remaining/PAGE_SIZE)
