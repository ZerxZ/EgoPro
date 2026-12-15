extends RefCounted
## 协议中的操作编号始终原样回传。投影位置只影响哪里可以点。
const Grid := preload("res://features/duel/match/geometry.gd")
var question := {}
var places := {}
var picked: Array[int] = []
var submitted := false
var confirm_single := false
var preview_materials: Callable
var materials := {}
var locked_totals := ""
var _session := ""
var _items := {}
var _copies := {}

func load_prompt(prompt: Dictionary, session := "") -> void:
	question = prompt
	_session = session
	materials = {}
	locked_totals = ""
	_items.clear()
	_copies.clear()
	picked.clear()
	submitted = false
	confirm_single = false
	for choice in prompt.get("choices",[]):
		_items[choice.id] = choice
		if choice.zone.is_empty() or choice.side.is_empty(): continue
		var code: int = choice.get("card",{}).get("id",0)
		if not _copies.has(code): _copies[code] = {}
		_copies[code][[choice.side,choice.zone,choice.slot]] = true
	_update_places()
	if prompt.get("sum",{}).get("locked",0)>0:
		locked_totals = material_totals(true)

func _update_places() -> void:
	places.clear()
	if question.get("sum",{}) and preview_materials.is_valid():
		materials = preview_materials.call(_session,question.id,PackedInt32Array(picked))
	for choice in question.get("choices",[]):
		if choice.zone.is_empty() or choice.side.is_empty() or not available(choice.id): continue
		var cell := Grid.key(choice.side,choice.zone,choice.slot)
		if not places.has(cell): places[cell] = []
		places[cell].append(choice)

func ordered() -> Dictionary:
	var orders := {}
	if submitted: return orders
	for cell in places:
		for choice in places[cell]:
			if choice.id not in picked: continue
			if choice.zone in ["Deck","Extra","Grave","Removed"]: continue
			if counters():
				orders[cell] = "%d/%d" % [picked.count(choice.id), choice.value]
			else:
				orders[cell] = picked.find(choice.id)+1
	return orders

func counters() -> bool:
	return question.get("type","") == "select_counter"

func attack_targeting() -> bool:
	return not submitted and question.get("type","")=="select_card" and question.get("purpose","")=="attack"

func multiple() -> bool:
	return question.get("multi",false) and (question.max > 1 or question.min == 0 or
		question.type in ["sort_card","sort_chain","select_counter","select_sum"])

func toggle(index: int) -> void:
	if submitted or not _items.has(index) or not available(index): return
	if counters():
		if picked.size() < question.max and picked.count(index) < _items[index].value:
			picked.append(index)
	elif index in picked:
		picked.erase(index)
	elif confirm_single:
		picked.assign([index])
	elif picked.size() < question.max:
		picked.append(index)
	if question.get("sum",{}): _update_places()

func available(index: int) -> bool:
	return not question.get("sum",{}) or index in picked or index in materials.get("selectable",[])

func undo() -> void:
	if submitted or picked.is_empty(): return
	picked.pop_back()
	if question.get("sum",{}): _update_places()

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

func material_totals(compact: bool) -> String:
	var totals: PackedInt32Array = materials.get("totals",PackedInt32Array())
	if totals.is_empty(): return "—"
	var labels := PackedStringArray()
	for value in totals: labels.append(str(value))
	var text := " / ".join(labels)
	if materials.truncated or compact and text.length()>16:
		if materials.ready and question.sum.exact: return str(question.sum.target)
		return labels[0]+" … "+labels[-1]
	return text

func valid_count() -> bool:
	if question.get("sum",{}): return materials.get("ready",false)
	if confirm_single: return picked.size() == 1
	if not multiple() or picked.size() > question.max: return false
	if question.type == "select_tribute": return tribute_weight() >= question.min
	if picked.size() < question.min: return false
	return true

func title(words: Dictionary) -> String:
	var key := "ask."+str(question.type)
	return words.get(key+"."+question.get("purpose",""),words.get(key,words["duel.choose"]))

func summary(words: Dictionary) -> String:
	var ask := question
	var values := {"n":picked.size(),"min":ask.min,"max":ask.max}
	match ask.type:
		"sort_card","sort_chain": return words["duel.sort_count"].format(values)
		"select_counter": return words["duel.counter_count"].format(values)
		"select_tribute":
			values.weight = tribute_weight()
			return words["duel.tribute_count"].format(values)
		"select_sum":
			if ask.get("sum",{}):
				values.total = material_totals(true)
				values.target = ask.sum.target
				var key := "duel.sum_exact" if ask.sum.exact else "duel.sum_min"
				return words[key].format(values)
	return words["duel.picked"].format(values)

func caption(choice: Dictionary, words: Dictionary, with_card: bool) -> String:
	var name: String = choice.card.get("name","")
	var label: String = choice.label
	if choice.get("effect_index",-1)>=0:
		var number := effect_label(choice,words)
		label = label+" · "+number if choice.kind in ["yes","activate"] else number
	if choice.kind == "sort_item":
		label = words["duel.sort_slot"].format({"slot":choice.id+1})
	if choice.kind == "tribute_card":
		label = words["duel.tribute_value"].format({"value":choice.value})
	if choice.kind == "sum_card":
		label += "  " + str(choice.value)
		if choice.alternative > 0 and choice.alternative != choice.value: label += " / " + str(choice.alternative)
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

func effect_label(choice: Dictionary, words: Dictionary) -> String:
	var index: int = choice.effect_index
	if index==choice.card.get("pendulum_index",-1): return words["duel.choice_pendulum"]
	return words["duel.choice_effect"].format({"n":index+1})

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
