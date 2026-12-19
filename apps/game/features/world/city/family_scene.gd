extends Control

## 入座成功后的见面和相册回看共用同一段点读。这里只处理台词和画面。
signal finished
const ReadingBar := preload("../../story/dialogue/reading_bar.gd")
const Card := preload("family_postcard.gd")
const Sketch := preload("family_sketch.gd")
const Room := preload("room_view.gd")
# 按台词段落排表情。相册重读与现场使用同一段表演，不依据当前心情重解释旧事。
const REACTIONS := {
	"link.scene.draw":["confident","serious","blush"],
	"link.scene.demo":["shy","surprised","happy"],
	"link.scene.listen":["serious","smile","smirk"],
	"link.scene.spectate":["shy","excited","smirk"],
	"link.scene.hearsay":["excited","normal","smile"],
	"link.scene.repaired":["shy","sad","smile"],
	"life.scene.art0":["shy","surprised","excited"],
	"life.scene.art1":["serious","normal","smile"],
	"life.scene.art2":["normal","excited","proud"],
	"life.scene.play0":["confident","surprised","smile"],
	"life.scene.play1":["smirk","shocked","annoyed"],
	"life.scene.play2":["serious","surprised","smile"],
	"life.scene.voice0":["flustered","happy","proud"],
	"life.scene.voice1":["serious","smile","blush"],
	"life.scene.voice2":["serious","shy","confident"]
}
var _bar := ReadingBar.new()
var _card: Control
var _daughter: TextureRect
var _portraits: Array[Texture2D] = []
var _lines: Array[String] = []
var _index := 0

func setup(model: Dictionary, topic := "", live := false) -> void:
	name = "FamilyScene"
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_STOP
	var f: Dictionary = model.family
	var scene: String = f.outcome
	if scene == "witnessed": scene = f.choice
	if scene in ["declined","ignored"]: scene = "hearsay"
	if scene == "repair": scene = "missed"
	var backdrop := TextureRect.new()
	backdrop.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	backdrop.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	add_child(backdrop)
	backdrop.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if topic:
		if live:
			var room: String = model.district.home.room
			var design: Dictionary = model.district.home.designs.get(room,{})
			backdrop.texture = Room.picture(room,design)
			Room.decorate(backdrop,design,model.district.next.is_empty())
		else:
			# 手记只保存做过的事，回看不猜测当时身处哪个房间。
			var album := ColorRect.new()
			album.color = preload("res://generated/egogui/palette.gd").deep()
			add_child(album)
			album.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	elif scene in ["hearsay","missed"]:
		var decor: Dictionary = model.district.home.designs.get("lounge",{})
		backdrop.texture = Room.picture("lounge",decor)
		Room.decorate(backdrop,decor)
	else:
		for place: Dictionary in model.district.places:
			if place.id == "shop":
				backdrop.texture = load(place.background)
				break
	backdrop.modulate = Color(.63,.67,.73)
	if topic or scene != "missed":
		_daughter = TextureRect.new()
		_daughter.name = "Daughter"
		_daughter.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		_daughter.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		_daughter.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(_daughter)
	var key := "link.scene."+scene
	if topic:
		var sketch := Sketch.new()
		sketch.setup(topic,f.life.week,false)
		_card = sketch
		key = "life.scene."+topic+str(Sketch.edition(f.life.week))
	else:
		var card := Card.new()
		card.choice = f.choice
		card.together = f.outcome in ["witnessed","spectate","repaired"]
		_card = card
	add_child(_card)
	if _daughter:
		var looks: Dictionary = f.get("portraits",{})
		for reaction in REACTIONS.get(key,["normal","normal","normal"]):
			_portraits.append(load(looks.get(reaction,f.portrait)))
		_daughter.texture = _portraits.front()
	for i in range(1,4):
		_lines.append(str(model.text[key+".line"+str(i)]).format(f))
	add_child(_bar)
	_bar.setup(f.name,model.text["dialogue.advance"],false)
	_bar.body.text = _lines.front()
	_bar.advance.pressed.connect(_read)
	_bar.advance.grab_focus.call_deferred()
	resized.connect(_arrange)
	_arrange()
	if not get_tree().root.get_meta("reduce_motion",false):
		var tween := create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		tween.tween_property(_card,"modulate:a",1.0,.22).from(0.0)
		tween.tween_property(_card,"rotation",0.0,.32).from(.08)

func _arrange() -> void:
	var height := minf(588,size.y*.6)
	var center := size.x*.5
	if _daughter:
		var span := minf(size.x*.82,size.y*1.38)
		var portrait_height := maxf(size.y*.94,span*.75)
		_daughter.size = Vector2(portrait_height*_daughter.texture.get_size().aspect(),portrait_height)
		_daughter.position = Vector2(center-span*.52,size.y*.088)
		height = span*.37
		center += span*.246
	_card.size = Vector2(height*1.375,height)
	_card.pivot_offset = _card.size*.5
	_card.position = Vector2(center,size.y*.34)-_card.pivot_offset

func _read() -> void:
	_index += 1
	if _index >= _lines.size():
		finished.emit()
		return
	if _card is Sketch: _card.illustrate(_index)
	if _daughter:
		var previous := _daughter.texture
		_daughter.texture = _portraits[_index]
		preload("../../story/dialogue/portrait_blend.gd").show(_daughter,previous)
	_bar.body.text = _lines[_index]
