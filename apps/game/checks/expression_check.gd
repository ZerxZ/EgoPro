extends RefCounted

const TALKS := [
	["tushan_qingzhi.serious","tushan_ruotao.surprised","tushan_feiying.normal","tushan_qingzhi.sad"],
	["tushan_feiying.smile","tushan_ruotao.smile","tushan_qingzhi.normal","tushan_feiying.shy"],
	["tushan_ruotao.smile","tushan_feiying.serious","tushan_qingzhi.normal","tushan_ruotao.proud"],
	["ryugu_aori.proud","ryugu_aoya.normal","ryugu_aori.brick_panic","ryugu_aone.smile","ryugu_aori.smile"],
	["ryugu_aone.serious","ryugu_aori.normal","ryugu_aoya.annoyed","ryugu_aone.yandere","ryugu_aone.shy"],
	["ryugu_aoya.serious","ryugu_aone.smirk","ryugu_aori.normal","ryugu_aoya.smirk",
		"ryugu_aoya.flustered","ryugu_aoya.stream_caught","ryugu_aoya.shy"]
]
const SHOTS := {
	"tushan_qingzhi.serious":"03-cast","ryugu_aori.smile":"03-ryugu","hayate.serious":"03-hayate",
	"shiori.serious":"03-expression","shiori.smile":"03-smile",
	"hayate.proud":"03-proud","shiori.surprised":"03-surprised","tushan_qingzhi.sad":"03-sad",
	"tushan_feiying.shy":"03-shy","ryugu_aoya.annoyed":"03-annoyed",
	"tushan_qingzhi.normal":"03-jade","tushan_feiying.normal":"03-crimson","tushan_ruotao.proud":"03-peach",
	"ryugu_aori.brick_panic":"03-panic","ryugu_aone.yandere":"03-tea","ryugu_aoya.stream_caught":"03-caught",
	"ryugu_aoya.smirk":"03-stream","ryugu_aoya.flustered":"03-stream-blush","ryugu_aoya.shy":"03-library"
}

static func run(test: Node, full: bool) -> void:
	if full:
		for slot in TALKS.size():
			for key in ["Swap","ClearCast","Resident_%d" % slot,"ConfirmCast","Greet"]:
				await test._press(key)
			var room := "card_shop" if slot < 2 or slot == 5 else ("shop" if slot == 2 else "")
			await _sequence(test,TALKS[slot],room)
			if test.failed: return
			await test._press("Advance")
			await test._page("home")
			if test.failed: return
	await test._press("New")
	await test._page("dialogue","01f-tushan")
	for key in ["Menu","Skip","Continue"]:
		await test._press(key)
	if full and "03-pair" in test.shot_names:
		await preload("dialogue_check.gd").run(test)
		if test.failed: return
	for key in ["Menu","Skip","Choice_1","ConfirmDeck"]:
		await test._press(key)
	await _sequence(test,["hayate.proud","shiori.serious","shiori.normal","hayate.smile","shiori.smile"],"card_shop",true)
	if test.failed: return
	if full:
		await test._press("Advance")
		for key in ["ExploreDistrict","Location_street","DistrictGo","Meet_hayate"]:
			await test._press(key)
		await _sequence(test,["hayate.happy","hayate.serious","hayate.sad"])
		if test.failed: return
		for key in ["Advance","Location_shop","DistrictGo","Meet_shiori"]:
			await test._press(key)
		await _sequence(test,["shiori.surprised","shiori.serious","shiori.smile"])
		if test.failed: return
		print("CAST OK / 6 resident scenes + 2 rivals")
	print("EXPRESSION OK / arrival / shiori serious -> smile")
	print("GAME FLOW OK / dialogue expressions")
	await test.finish_with_sfx()

static func _sequence(test: Node, lines: Array, room := "", pair := false) -> void:
	for index in lines.size():
		var line: String = lines[index]
		var replay := line in ["ryugu_aoya.smirk","ryugu_aoya.flustered","ryugu_aoya.stream_caught","ryugu_aoya.shy"]
		if index > 0:
			var last: String = lines[index-1]
			if not pair and not replay and line != last and line.get_slice(".",0) == last.get_slice(".",0):
				test.get_tree().process_frame.connect(_check_fade.bind(test,last),CONNECT_ONE_SHOT)
			await test._press("Advance")
		await test._page("dialogue",SHOTS.get(line,""))
		if test.failed: return
		var stage = test.app.current.find_child("Stage",true,false)
		if replay:
			var look := "default" if line.ends_with(".shy") else "stream"
			var place := "/scenes/card_shop.png" if look == "default" else "/scenes/ryugu_studio.webp"
			var member: Dictionary = stage._cast.members.get("ryugu_aoya",{})
			if stage._cast.members.size() != 1 or member.is_empty() or member.appearance != look \
					or not stage._background or not stage._background.resource_path.ends_with(place) \
					or member.texture.resource_path != _path(line,look) or member.texture.get_size() != Vector2(832,1216):
				test._fail("wrong appearance in stream replay: " + line)
				return
			continue
		if pair:
			var lead := line.get_slice(".",0)
			var member: Dictionary = stage._cast.members.get(lead,{})
			if stage._cast.members.size()!=2 or member.is_empty() or member.texture.resource_path!=_path(line) \
					or stage._cast.speaker!=lead or not stage._background.resource_path.ends_with("/scenes/%s.png" % room):
				test._fail("unexpected arrival cast for "+line)
				return
			continue
		var actor := stage.get_node_or_null("Actor") as TextureRect
		if not actor or not actor.is_visible_in_tree() or not actor.texture or actor.get_child_count() != 0 \
				or actor.texture.resource_path != _path(line):
			test._fail("unexpected portrait for " + line)
			return
		if actor.material or actor.texture.get_size() != Vector2(832,1216):
			test._fail("expected a standalone portrait for " + line)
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
			actor.get_child(0).texture.resource_path != _path(last) or actor.get_child(0).material)):
		test._fail("missing previous portrait during transition from " + last)

static func _path(line: String, look := "default") -> String:
	var id := line.get_slice(".",0)
	var face := line.get_slice(".",1)
	var pack := "mods/ryugu_sisters" if id.begins_with("ryugu_") else "starcity"
	var root := "res://generated/%s/art/" % pack
	if face == "normal" and id not in ["hayate","shiori"]: return root + "scenes/%s.webp" % id
	return root + "actors/%s/%s/%s.webp" % [id,look,face]
