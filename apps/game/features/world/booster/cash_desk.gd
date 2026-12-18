extends PanelContainer
## 顾客与正被询价的卡并排展示。报价、预算和收款资格来自同一张挂牌。

signal request(verb: String)
signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Interior := preload("res://generated/starcity/art/scenes/card_shop.png")

var guest := TextureRect.new()
var _words: Dictionary
var _portraits: Dictionary
var _picture := Control.new()
var _front := Face.new()
var _card := {}
var _dialogue: Label
var _guest_name: Label
var _budget: Label
var _name: Label
var _hint: Label
var _prices: HBoxContainer
var _trade: HBoxContainer
var _tiers := {}
var _checkout: Button
var _motion: Tween

func setup(words: Dictionary, portraits: Dictionary) -> void:
	_words = words
	_portraits = portraits
	Skylight.fill(self)
	Skylight.fill(self,true)
	add_theme_stylebox_override("panel",Style.glass(0.98))
	var body := Skylight.column(Skylight.pad(self,16,16),12)
	_stage(body)
	var bubble := PanelContainer.new()
	bubble.add_theme_stylebox_override("panel",Skylight.sheet())
	body.add_child(bubble)
	var text := Skylight.column(Skylight.pad(bubble,18,10),4)
	var line := Skylight.row(text,6)
	_guest_name = Skylight.label("",20,Palette.accent())
	Skylight.fill(_guest_name)
	line.add_child(_guest_name)
	_budget = Skylight.label("",21,Palette.ink())
	line.add_child(_budget)
	_dialogue = Skylight.label("",24,Palette.ink())
	_dialogue.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.add_child(_dialogue)
	_name = Skylight.label("",26,Color.WHITE)
	_hint = Skylight.label("",19,Palette.glow())
	for label in [_name,_hint]:
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		body.add_child(label)
	_prices = Skylight.row(body,8)
	for tier in ["low","market","premium"]:
		var button := Style.button(_prices,"Display"+tier.capitalize(),"",request.emit.bind(tier))
		_tiers[tier] = button
		button.clip_text = true
		Skylight.fill(button)
	_trade = Skylight.row(body,12)
	Style.button(_trade,"DisplayInspect",words["singles.enlarge"],func(): inspect.emit(_card))
	Style.button(_trade,"DisplayRemove",words["counter.unlist"],request.emit.bind("unlist"))
	_checkout = Style.button(_trade,"DisplayCheckout","",request.emit.bind("checkout"))
	Skylight.fill(_checkout)
	Style.paint(_checkout,false,true)

func _stage(body: VBoxContainer) -> void:
	body.add_child(_picture)
	Skylight.fill(_picture,true)
	_picture.clip_contents = true
	_picture.custom_minimum_size.y = 210
	var backdrop := TextureRect.new()
	backdrop.texture = Interior
	backdrop.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	backdrop.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	backdrop.modulate = Color("acbfda")
	if _portraits.remote:
		backdrop.texture = preload("res://generated/starcity/art/scenes/harbor.png")
		backdrop.modulate = Color("91abce")
	_picture.add_child(backdrop)
	backdrop.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	guest.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_picture.add_child(guest)
	_front.style_override = Face.showcase_style(get_tree().root)
	_front.feature(not get_tree().root.get_meta("reduce_motion",false))
	_picture.add_child(_front)
	_picture.resized.connect(_fit)

func place_receipt(note: Label) -> void:
	if note.get_parent() != _picture: note.reparent(_picture,false)
	note.set_anchors_preset(PRESET_CENTER_BOTTOM)
	note.size.x = minf(_picture.size.x-20,note.size.x)
	note.position = Vector2((_picture.size.x-note.size.x)*0.5,_picture.size.y-note.size.y-10)

func _fit() -> void:
	var area := _picture.size
	var h := minf(area.x*0.68,area.y*0.89)
	_front.size = Vector2(h/1.4,h)
	_front.pivot_offset = _front.size*0.5
	_front.position = Vector2(area.x*0.255,area.y*0.5)-_front.pivot_offset
	var actor_height := minf(area.y*1.86,area.x*1.42)
	guest.size = Vector2(actor_height*832/1216,actor_height)
	guest.position = Vector2(area.x*(0.745 if _front.visible else 0.50)-guest.size.x*0.5,4)

func present(listing: Dictionary, source: String, sold: bool) -> void:
	var busy := not listing.is_empty()
	_front.visible = busy
	_prices.visible = busy
	_trade.visible = busy
	_budget.visible = busy and not listing.served
	var voice := "welcome"
	if busy:
		var changed: bool = _card.get("id",0) != listing.code
		_card = listing.card
		if changed:
			_front.setup(_card)
			if not get_tree().root.get_meta("reduce_motion",false):
				if _motion: _motion.kill()
				_front.scale = Vector2.ONE*0.90
				_motion = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
				_motion.tween_property(_front,"scale",Vector2.ONE,0.19)
		_name.text = _card.name
		_hint.text = _words["counter.limit"].format(listing)
		_budget.text = _words["counter.budget"].format(listing)
		for tier: String in _tiers:
			var button: Button = _tiers[tier]
			button.text = _words["counter."+tier].format(listing)
			button.tooltip_text = button.text
			Style.paint(button,tier==listing.tier)
		var status := "collect"
		voice = "agree"
		if listing.served:
			voice = "next"
			status = "served"
		elif listing.price > listing.budget:
			voice = "haggle"
			status = "over"
		elif not listing.can_sell: status = "closed"
		_checkout.text = _words["counter."+status].format(listing)
		_checkout.disabled = not listing.can_sell
	else:
		_card = {}
		_name.text = _words["singles.empty" if source.is_empty() else "counter.intro"]
		_hint.text = _words["single_catalog.reset" if source.is_empty() else "counter.need" if source=="buy" else "counter.help"]
		if source=="list": voice = "empty"
	if sold: voice = "sold"
	_dialogue.text = _words["counter."+voice]
	var faces := {"agree":"surprised" if listing.get("tier")=="low" else "happy",
			"next":"proud","empty":"shy","sold":"smile","haggle":"serious"}
	var person: Dictionary = listing.get("guest",{})
	_guest_name.text = person.get("buyer",_words["counter.remote" if _portraits.remote else "counter.guest"])
	var picture: String = person.get("portrait",_portraits[faces.get(voice,"normal")])
	guest.texture = load(picture) if not picture.is_empty() else null
	_fit()

func thank(person: Dictionary) -> void:
	_guest_name.text = person.buyer
	_dialogue.text = person.message
	_budget.hide()
	guest.texture = load(person.portrait) if person.portrait else null
