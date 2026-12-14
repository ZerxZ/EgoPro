extends RefCounted
## 协议中的操作编号始终原样回传。投影位置只影响哪里可以点。
const Grid := preload("res://features/duel/match/geometry.gd")
var question := {}
var places := {}
var picked: Array[int] = []
var submitted := false
var _items := {}
var _copies := {}

func load_prompt(prompt: Dictionary) -> void:
	question = prompt
	places.clear()
	_items.clear()
	_copies.clear()
	picked.clear()
	submitted = false
	for choice in prompt.get("choices",[]):
		_items[choice.id] = choice
		if choice.zone.is_empty() or choice.side.is_empty(): continue
		var code: int = choice.get("card",{}).get("id",0)
		if not _copies.has(code): _copies[code] = {}
		_copies[code][[choice.side,choice.zone,choice.slot]] = true
		var cell := Grid.key(choice.side,choice.zone,choice.slot)
		if not places.has(cell): places[cell] = []
		places[cell].append(choice)

func ordered() -> Dictionary:
	var orders := {}
	for cell in places:
		for choice in places[cell]:
			if counters():
				orders[cell] = "%d/%d" % [picked.count(choice.id), choice.value]
			elif choice.id in picked:
				orders[cell] = picked.find(choice.id)+1
	return orders

func counters() -> bool:
	return question.get("type","") == "select_counter"

func multiple() -> bool:
	return question.get("multi",false) and (question.max > 1 or question.min == 0 or
		question.type in ["sort_card","sort_chain","select_counter","select_sum"])

func toggle(index: int) -> void:
	if submitted or not _items.has(index): return
	if counters():
		if picked.size() < question.max and picked.count(index) < _items[index].value:
			picked.append(index)
	elif index in picked:
		picked.erase(index)
	elif picked.size() < question.max:
		picked.append(index)

func fill_counters() -> void:
	if not counters() or submitted: return
	for choice in question.choices:
		var amount := mini(choice.value - picked.count(choice.id),question.max - picked.size())
		for i in amount: picked.append(choice.id)
		if picked.size() == question.max: break

func tribute_weight() -> int:
	var total := 0
	for id in picked: total += int(_items[id].value)
	return total

func material_range() -> Vector2i:
	var bounds := Vector2i(question.sum.fixed_min,question.sum.fixed_max)
	for id in picked:
		var value: int = _items[id].value
		var alt: int = _items[id].alternative
		bounds.x += mini(value,alt) if alt > 0 else value
		bounds.y += maxi(value,alt)
	return bounds

func valid_count() -> bool:
	if not multiple() or picked.size() > question.max: return false
	if question.type == "select_tribute": return tribute_weight() >= question.min
	if picked.size() < question.min: return false
	if question.type == "select_sum" and question.get("sum",{}):
		# 双数值的区间只用于排除明显不足或超出的选择，精确组合交由后端复验。
		var bounds := material_range()
		return bounds.y >= question.sum.target and (not question.sum.exact or bounds.x <= question.sum.target)
	return true

func caption(choice: Dictionary, words: Dictionary, with_card: bool) -> String:
	var name: String = choice.card.get("name","")
	var label: String = choice.label
	if choice.kind == "sort_item":
		label = words["duel.sort_slot"].format({"slot":choice.id+1})
	if choice.kind == "tribute_card":
		label = words["duel.tribute_value"].format({"value":choice.value})
	if choice.kind == "sum_card":
		label += "  " + str(choice.value)
		if choice.alternative > 0: label += " / " + str(choice.alternative)
	if choice.kind == "counter_source":
		label = words["duel.counter_card"].format({"n":picked.count(choice.id),"max":choice.value})
	if choice.kind in ["zone","place","disfield"] or (label.is_empty() and not choice.zone.is_empty()):
		label = _location(choice,words)
	elif with_card and choice.zone and choice.kind != "sort_item" and (
		name.is_empty() or _copies.get(choice.card.get("id",0),{}).size() > 1):
		label += "  " + _location(choice,words)
	if label.is_empty(): label = words["play.card"]+" "+str(choice.id+1)
	if with_card and name and not label.contains(name): label += "\n" + name
	if choice.id in picked and not counters(): label = "%d   %s" % [picked.find(choice.id)+1,label]
	return label

func _location(choice: Dictionary, words: Dictionary) -> String:
	return words["zone.place"].format({
		"side":words["duel.you" if choice.side == "A" else "duel.enemy"],
		"zone":words.get("zone."+choice.zone,choice.zone),"pos":choice.slot+1})

func drop_choices(options: Array, target: String, setting: bool) -> Array:
	if target.begins_with("B:MonsterZone") or (target.begins_with("EM") and options.any(func(c): return c.kind == "attack")):
		return options.filter(func(c): return c.kind == "attack")
	if target.begins_with("A:SpellZone"):
		var activations := options.filter(func(c): return c.kind == "activate" and (c.card.get("frame") in ["spell","trap"] or c.card.get("pendulum",false)))
		if not setting and activations: return activations
		return options.filter(func(c): return c.kind == "set_spell")
	if target.begins_with("A:MonsterZone") or target.begins_with("EM"):
		if setting: return options.filter(func(c): return c.kind == "set_monster")
		return options.filter(func(c): return c.kind in ["summon","spsummon"])
	return []
