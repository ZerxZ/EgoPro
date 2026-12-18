extends PanelContainer

const Palette := preload("res://generated/egogui/palette.gd")

signal intent(action: String, payload: Dictionary)
const Skylight = preload("res://generated/egogui/skin.gd")

var _hero := preload("res://features/world/city/banner.gd").new()
var _deck := Skylight.label("",24,Color("e0f6ff"))

func refresh_story_cards(model: Dictionary) -> void:
	_hero.texture = load(model.cover)
	_hero.queue_redraw()
	if model.has("cover_card") and model.cover_card.has("read_art"):
		preload("res://features/world/story_cover.gd").new().attach(_hero,model.cover_card)
	_deck.text = model.deck
	_deck.tooltip_text = model.deck

func setup(model: Dictionary) -> void:
	var words: Dictionary = model.text
	var paper := Skylight.panel(Color(Palette.deep(),0.96),18)
	paper.shadow_color = Color("06264244")
	paper.shadow_size = 14
	add_theme_stylebox_override("panel",paper)
	var box := Skylight.column(%Inset,16)
	var head := Skylight.row(box)
	var area := Skylight.label(words["city.caption"],22,Palette.glow())
	Skylight.fill(area)
	head.add_child(area)
	head.add_child(Skylight.label(words["city.day"].format(model),23, Palette.gold()))
	var name_row := Skylight.row(box)
	var who := Skylight.label(model.name,35,Color.WHITE)
	Skylight.fill(who)
	who.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_row.add_child(who)
	name_row.add_child(Skylight.label("%d DP" % model.dp,26,Color.WHITE))
	_hero.custom_minimum_size = Vector2(0,160)
	Skylight.fill(_hero,true)
	box.add_child(_hero)
	_deck.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_deck.mouse_filter = MOUSE_FILTER_PASS
	box.add_child(_deck)
	refresh_story_cards(model)
	var actions := Skylight.row(box)
	var practice := Skylight.button(words["city.practice"], not model.has("challenge"))
	practice.name = "Practice"
	practice.pressed.connect(func(): intent.emit("practice",{}))
	Skylight.fill(practice)
	actions.add_child(practice)
	if model.has("challenge"):
		var challenge := Skylight.button(words["challenge.title"],true)
		challenge.name = "StreetChallenge"
		Skylight.line_icon(challenge,preload("res://generated/starcity/art/icons/swords.svg"),27)
		challenge.pressed.connect(func(): intent.emit("challenge",{}))
		Skylight.fill(challenge)
		actions.add_child(challenge)
	box.add_child(Skylight.label(words["city.rivals"],20,Palette.glow()))
	for r: Dictionary in model.rivals:
		box.add_child(Skylight.label("%s    /    %s" % [r.name,r.deck],21,Color.WHITE))
