extends RefCounted

const TALKS := [
	["tushan_qingzhi.serious","tushan_ruotao.surprised","tushan_feiying.normal","tushan_qingzhi.sad"],
	["tushan_feiying.smile","tushan_ruotao.smile","tushan_qingzhi.normal","tushan_feiying.shy"],
	["tushan_ruotao.smile","tushan_feiying.serious","tushan_qingzhi.normal","tushan_ruotao.proud"],
	["ryugu_aori.proud","ryugu_aoya.normal","ryugu_aone.smile","ryugu_aori.smile"],
	["ryugu_aone.serious","ryugu_aori.normal","ryugu_aoya.annoyed","ryugu_aone.shy"],
	["ryugu_aoya.serious","ryugu_aone.smirk","ryugu_aori.normal","ryugu_aoya.shy"]
]
const SHOTS := {
	"tushan_qingzhi.serious":"03-cast","ryugu_aori.smile":"03-ryugu","hayate.serious":"03-hayate",
	"shiori.serious":"03-expression","shiori.smile":"03-smile",
	"hayate.proud":"03-proud","shiori.surprised":"03-surprised","tushan_qingzhi.sad":"03-sad",
	"tushan_feiying.shy":"03-shy","ryugu_aoya.annoyed":"03-annoyed"
}

static func run(test: Node, full: bool) -> void:
	if full:
		for slot in TALKS.size():
			for key in ["Swap","ClearCast","Resident_%d" % slot,"ConfirmCast","Greet"]:
				await test._press(key)
			var room := "card_shop" if slot < 2 else ("shop" if slot == 2 else "")
			await _sequence(test,TALKS[slot],room)
			if test.failed: return
			await test._press("Back")
	for key in ["New","Skip","Continue"]:
		await test._press(key)
	if full and "03-pair" in test.shot_names:
		await preload("dialogue_check.gd").run(test)
		if test.failed: return
	for key in ["Skip","Choice_1","ConfirmDeck"]:
		await test._press(key)
	await _sequence(test,["hayate.proud","shiori.serious","shiori.smile"],"card_shop")
	if test.failed: return
	if full:
		await test._press("Advance")
		await test._press("Visit_hayate")
		await _sequence(test,["hayate.happy","hayate.serious","hayate.sad"])
		if test.failed: return
		await test._press("Back")
		await test._press("Visit_shiori")
		await _sequence(test,["shiori.surprised"])
		if test.failed: return
		print("CAST OK / 6 resident scenes + 2 rivals")
	print("EXPRESSION OK / arrival / shiori serious -> smile")
	print("GAME FLOW OK / dialogue expressions")
	test.get_tree().quit(0)

static func _sequence(test: Node, lines: Array, room := "") -> void:
	for index in lines.size():
		var line: String = lines[index]
		if index > 0:
			var last: String = lines[index-1]
			if line != last and line.get_slice(".",0) == last.get_slice(".",0):
				test.get_tree().process_frame.connect(_check_fade.bind(test,last),CONNECT_ONE_SHOT)
			await test._press("Advance")
		await test._page("dialogue",SHOTS.get(line,""))
		if test.failed: return
		var stage = test.app.current.find_child("Stage",true,false)
		var actor := stage.get_node_or_null("Actor") as TextureRect
		if not actor or not actor.is_visible_in_tree() or not actor.texture or actor.get_child_count() != 0 \
				or actor.texture.resource_path != _path(line):
			test._fail("unexpected portrait for " + line)
			return
		if not _correct_body(actor,line):
			test._fail("wrong base for " + line)
			return
		if stage._actor or (room and (not stage._background or not stage._background.resource_path.ends_with("/scenes/%s.png" % room))):
			test._fail("unexpected background for " + line)
			return

static func _check_fade(test: Node, last: String) -> void:
	var actor := test.app.current.find_child("Actor",true,false) as TextureRect
	if not actor or test.app.current.modulate.a < 1:
		test._fail("the scene blinked during an expression change")
		return
	var reduced: bool = test.get_tree().root.get_meta("reduce_motion",false)
	if actor.get_child_count() != (0 if reduced else 1) or (not reduced and (
			actor.get_child(0).texture.resource_path != _path(last) or not _correct_body(actor.get_child(0),last))):
		test._fail("missing previous face during transition from " + last)

static func _correct_body(actor: TextureRect, line: String) -> bool:
	if not _path(line).ends_with(".face.png"): return actor.material == null
	var mat := actor.material as ShaderMaterial
	var body := mat.get_shader_parameter("body") as Texture2D if mat else null
	return body != null and body.resource_path == _path(line.get_slice(".",0)+".normal")

static func _path(line: String) -> String:
	var id := line.get_slice(".",0)
	var face := line.get_slice(".",1)
	var pack := "mods/ryugu_sisters" if id.begins_with("ryugu_") else "starcity"
	var root := "res://generated/%s/art/" % pack
	if face == "normal" and id not in ["hayate","shiori"]: return root + "scenes/%s.png" % id
	if face not in ["normal","smile","serious"]: face += ".face"
	return root + "actors/%s/default/%s.png" % [id,face]
