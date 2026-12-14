extends PanelContainer

signal intent(action: String, payload: Dictionary)
const Skylight = preload("res://generated/egogui/skin.gd")

func setup(model: Dictionary) -> void:
	var words: Dictionary = model.text
	var paper := Skylight.panel(Color("102f4ef3"),18)
	paper.shadow_color = Color("06264244")
	paper.shadow_size = 14
	add_theme_stylebox_override("panel",paper)
	var box := Skylight.column(%Inset,16)
	var head := Skylight.row(box)
	var area := Skylight.label(words["city.caption"],22,Color("9ce5ff"))
	Skylight.fill(area)
	head.add_child(area)
	head.add_child(Skylight.label(words["city.day"].format(model),23, Skylight.SUN))
	var name_row := Skylight.row(box)
	var who := Skylight.label(model.name,35,Color.WHITE)
	Skylight.fill(who)
	who.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_row.add_child(who)
	name_row.add_child(Skylight.label("%d DP" % model.dp,26,Color.WHITE))
	var hero := preload("res://features/world/city/banner.gd").new()
	hero.texture = load(model.cover)
	hero.custom_minimum_size = Vector2(0,160)
	Skylight.fill(hero,true)
	box.add_child(hero)
	box.add_child(Skylight.label(model.deck,24,Color("e0f6ff")))
	var practice := Skylight.button(words["city.practice"], true)
	practice.name = "Practice"
	practice.pressed.connect(func(): intent.emit("practice",{}))
	box.add_child(practice)
	box.add_child(Skylight.label(words["city.rivals"],20,Color("89defc")))
	for r: Dictionary in model.rivals:
		box.add_child(Skylight.label("%s    /    %s" % [r.name,r.deck],21,Color.WHITE))
