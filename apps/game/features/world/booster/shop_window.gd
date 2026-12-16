extends Control
## 三个独立挂牌位。顾客只对目前选中的实物报价。

signal browse(mode: String)
signal request(verb: String)
signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Stand := preload("display_stand.gd")
const Style := preload("counter_style.gd")
const PortraitLayer := preload("res://generated/egogui/portrait_layer.gd")
const Guest := preload("res://generated/starcity/art/scenes/harbor_collector.png")
const Smile := preload("res://generated/starcity/art/actors/harbor_collector/default/smile.png")
const Serious := preload("res://generated/starcity/art/actors/harbor_collector/default/serious.png")
const Faces := "res://generated/starcity/art/actors/harbor_collector/default/"

var slot := 1
var _words: Dictionary
var _store: Dictionary
var _items: Dictionary
var _rack: VBoxContainer
var _stands: Array[Stand] = []
var _guest := TextureRect.new()
var _bubble := PanelContainer.new()
var _voice: Label
var _budget: Label
var _totals: Label
var _bar := PanelContainer.new()
var _info: VBoxContainer
var _title: Label
var _hint: Label
var _listing: HBoxContainer
var _prices: HBoxContainer
var _tiers: Dictionary
var _checkout: Button
var _empty: HBoxContainer
var _add: Button
var _controls: BoxContainer

func setup(words: Dictionary) -> void:
	_words = words
	_guest.texture = Guest
	_guest.mouse_filter = MOUSE_FILTER_IGNORE
	_guest.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	add_child(_guest)
	_setup_rack()
	_setup_visitor()
	_setup_counter()
	resized.connect(_arrange)

func _setup_rack() -> void:
	_rack = Skylight.column(self,14)
	var label := PanelContainer.new()
	var panel := Style.glass()
	panel.border_width_left = 6
	panel.border_color = Palette.gold()
	label.add_theme_stylebox_override("panel",panel)
	_rack.add_child(label)
	var summary := Skylight.row(Skylight.pad(label,18,8),16)
	summary.add_child(Skylight.label(_words["counter.rack"],26,Color.WHITE))
	_totals = Skylight.label("",20,Palette.glow())
	_totals.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_totals.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_totals)
	summary.add_child(_totals)
	var row := Skylight.row(_rack,18)
	Skylight.fill(row,true)
	for index in range(1,4):
		var stand := Stand.new()
		row.add_child(stand)
		stand.setup(index,_words)
		stand.pressed.connect(_pick.bind(index))
		_stands.append(stand)

func _setup_visitor() -> void:
	add_child(_bubble)
	var panel := Skylight.sheet()
	panel.corner_radius_top_right = 24
	panel.corner_radius_bottom_left = 24
	panel.border_color = Palette.gold()
	_bubble.add_theme_stylebox_override("panel",panel)
	var lines := Skylight.column(Skylight.pad(_bubble,22,14),8)
	var top := Skylight.row(lines,12)
	var role := Skylight.label(_words["counter.guest"],20,Palette.accent())
	Skylight.fill(role)
	top.add_child(role)
	_budget = Skylight.label("",21,Palette.ink())
	top.add_child(_budget)
	_voice = Skylight.label("",25,Palette.ink())
	_voice.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	lines.add_child(_voice)

func _setup_counter() -> void:
	add_child(_bar)
	var panel := Style.glass(0.98)
	panel.border_width_top = 3
	_bar.add_theme_stylebox_override("panel",panel)
	_controls = BoxContainer.new()
	Skylight.pad(_bar,24,17).add_child(_controls)
	_controls.add_theme_constant_override("separation",18)
	_info = Skylight.column(_controls,4)
	Skylight.fill(_info)
	_info.alignment = BoxContainer.ALIGNMENT_CENTER
	_title = Skylight.label("",26,Color.WHITE)
	_hint = Skylight.label("",20,Palette.glow())
	for line in [_title,_hint]:
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_info.add_child(line)
	_empty = Skylight.row(_controls,16)
	_add = Style.button(_empty,"DisplayAdd",_words["counter.add"],func(): browse.emit("list"))
	var buy := Style.button(_empty,"DisplayBuy",_words["counter.source"],func(): browse.emit("buy"))
	Style.paint(buy,false,true)
	for btn: Button in [_add,buy]:
		btn.custom_minimum_size.x = 202
		btn.size_flags_vertical = SIZE_SHRINK_CENTER
	_prices = Skylight.row(_controls,8)
	for tier in ["low","market","premium"]:
		var btn := Style.button(_prices,"Display"+tier.capitalize(),"",request.emit.bind(tier))
		btn.custom_minimum_size.x = 135
		btn.size_flags_vertical = SIZE_SHRINK_CENTER
		Skylight.fill(btn)
		_tiers[tier] = btn
	_listing = Skylight.row(_controls,12)
	Style.button(_listing,"DisplayInspect",_words["singles.enlarge"],_inspect)
	Style.button(_listing,"DisplayRemove",_words["counter.unlist"],request.emit.bind("unlist"))
	_checkout = Style.button(_listing,"DisplayCheckout","",request.emit.bind("checkout"))
	_checkout.custom_minimum_size.x = 204
	Style.paint(_checkout,false,true)
	for btn: Button in _listing.get_children():
		btn.size_flags_vertical = SIZE_SHRINK_CENTER
		Skylight.fill(btn)

func present(store: Dictionary, initial := false, sold := false) -> void:
	_store = store
	_items = {}
	for item: Dictionary in store.shelf.slots: _items[int(item.slot)] = item
	if initial and not _items.is_empty(): slot = int(store.shelf.slots[0].slot)
	_totals.text = _words["counter.totals"].format(store.shelf)
	var current: Dictionary = _items.get(slot,{})
	for index in range(1,4):
		var listing: Dictionary = _items.get(index,{})
		_stands[index-1].present(_words,listing,store.cards.get(listing.get("code",0),{}),index==slot)
	var busy := not current.is_empty()
	_empty.visible = not busy
	_prices.visible = busy
	_listing.visible = busy
	_budget.visible = busy and not current.served
	var voice := "welcome" if _items.is_empty() else "empty"
	if busy:
		_title.text = store.cards[current.code].name
		_hint.text = _words["counter.limit"].format(current)
		for tier: String in _tiers:
			var btn: Button = _tiers[tier]
			btn.text = _words["counter."+tier].format(current)
			Style.paint(btn,tier==current.tier)
		_budget.text = _words["counter.budget"].format(current)
		var status := "collect"
		voice = "agree"
		if current.served:
			voice = "next"
			status = "served"
		elif current.price > current.budget:
			voice = "haggle"
			status = "over"
		elif not current.can_sell: status = "closed"
		_checkout.text = _words["counter."+status].format(current)
		_checkout.disabled = not current.can_sell
	else:
		var spare: bool = store.rows.any(func(item): return item.mode=="sell" and item.available>0)
		_title.text = _words["counter.intro"]
		_hint.text = _words["counter.help" if spare else "counter.need"]
		_add.visible = spare
	if sold: voice = "sold"
	_react(voice,current.get("tier",""))
	_voice.text = _words["counter."+voice]
	_arrange()

func _react(voice: String, tier: String) -> void:
	var face := ""
	match voice:
		"agree": face = "surprised" if tier == "low" else "happy"
		"next": face = "proud"
		"empty": face = "shy"
	if face:
		PortraitLayer.show_on(_guest,load(Faces+face+".face.png"),Guest)
	else:
		PortraitLayer.show_on(_guest,Smile if voice == "sold" else Serious if voice == "haggle" else Guest)

func _inspect() -> void:
	inspect.emit(_store.cards[_items[slot].code])

func _pick(index: int) -> void:
	slot = index
	if not _items.has(index): browse.emit("list")
	else: present(_store)

func focus_slot() -> void:
	_stands[slot-1].grab_focus()

func _arrange() -> void:
	if not _controls or size.x < 10: return
	var tall := size.y > size.x*0.94
	_controls.vertical = tall
	_bar.size = Vector2(size.x,264 if tall and _listing.visible else 184 if tall else 116)
	_bar.position = Vector2(0,size.y-_bar.size.y)
	var floor_y := _bar.position.y-20
	var rack_width := minf(size.x*(1 if tall else 0.59),960)
	var rack_height := minf(492,rack_width*0.58)
	_rack.size = Vector2(rack_width,rack_height)
	_rack.position = Vector2(0,floor_y-rack_height)
	var height := minf(1090,(_rack.position.y if tall else floor_y)*(1.70 if tall else 1.66))
	_guest.size = Vector2(height*832/1216,height)
	var center := size.x*(0.68 if tall else 0.807)
	_guest.position = Vector2(center-_guest.size.x*0.5,-18)
	_bubble.size = Vector2(size.x*0.46 if tall else minf(size.x-rack_width-32,548),118)
	_bubble.position = Vector2(0,_rack.position.y-162) if tall else Vector2(size.x-_bubble.size.x,floor_y-_bubble.size.y)
