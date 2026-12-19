extends RefCounted

const Transfer := preload("control_shift.gd")

var words: Dictionary
var entries: Array[Dictionary] = []
var new_effect := ""

func record(caption: String, kind := "phase", team := "", card := {}) -> void:
	_append({"caption":caption,"kind":kind,"team":team,"card":card})

func _append(event: Dictionary) -> void:
	entries.append(event)
	if entries.size()>180: entries.pop_front()

func phase(frame: Dictionary) -> String:
	return words.get("arena.phase."+frame.phase,words["duel.wait_turn"])

# 演出、即时查卡和战报共用收件时的身份，不能从结算后的同一格反查。
func event(cue: Dictionary, turn: int) -> Dictionary:
	var caption := describe(cue)
	var card: Dictionary = cue.card
	if cue.kind=="activate" and cue.get("speech",{}): caption += "\n"+_quote(cue.speech)
	if cue.index>=0 and cue.kind in ["activate","resolve","negated","disabled"]:
		card = card.duplicate()
		card["recorded_effect"] = cue.index
		card["recorded_turn"] = turn
	return {"caption":caption,"kind":cue.kind,"team":cue.side,"card":card,
		"link":cue.link,"resolving":cue.resolving,"zone":cue.zone,"destination":cue.destination,
		"destination_side":cue.destination_side,"amount":cue.amount,"defender":cue.get("defender",""),
		"direct":cue.kind in ["attack","strike"] and cue.target_slot<0,
		"pendulum":cue.get("pendulum",false)}

func track(frame: Dictionary, old: Dictionary) -> void:
	new_effect = ""
	if frame.turn and (frame.turn != old.get("turn") or frame.phase != old.get("phase")):
		var team: String = words["duel.you" if frame.team == "A" else "duel.enemy"]
		var turn: String = words["duel.turn"].format({"n":frame.turn})
		var title: String = turn+"   "+words["duel.event"].format({"side":team,"phase":phase(frame)})
		if frame.has("draw_line"):
			new_effect = _quote(frame.draw_line)
			title += "\n"+new_effect
		record(title,"phase",frame.team)
	for cue in frame.cues:
		if cue.kind=="activate": new_effect = describe(cue)
		_append(event(cue,frame.turn))
	for team in ["a","b"]:
		if not old.has(team): continue
		var now: Dictionary = frame[team]
		var before: Dictionary = old[team]
		var side: String = words["duel.you" if team=="a" else "duel.enemy"]
		if now.lp != before.lp and not frame.cues.any(func(c): return c.side==team.to_upper() and c.amount>0):
			record(words["duel.vital"].format({"side":side,"old":before.lp,"now":now.lp}),"lp",team.to_upper())
		for row in ["MonsterZone","SpellZone"]:
			for entry in now[row]:
				if entry.hidden or entry.card.is_empty(): continue
				if Transfer.arrived(frame,team.to_upper(),row,entry): continue
				if before[row].any(func(c): return c.slot==entry.slot and not c.hidden and c.card.get("id")==entry.card.id): continue
				record(words["duel.record"].format({"action":side+"  "+words["zone."+row],"card":entry.card.name}),
					"card",team.to_upper(),entry.card)

func _quote(speech: Dictionary) -> String:
	return speech.name+"「"+speech.text+"」"

func describe(cue: Dictionary) -> String:
	var side: String = words["duel.you" if cue.side=="A" else "duel.enemy"]
	var link: String = words["duel.cue.link"].format({"n":cue.link})+"   " if cue.link else ""
	if cue.resolving>0 and cue.resolving!=cue.link:
		link = words["duel.cue.link"].format({"n":cue.resolving})+" → "+link
	if cue.kind=="activate":
		var title: String = cue.card.get("name",words["inspect.hidden"])
		if cue.index<0:
			return link+words["duel.activated_card"].format({"side":side,"card":title})
		return link+words["duel.p_activated" if cue.pendulum else "duel.activated"].format({
			"side":side,"card":title,"n":cue.index+1})
	var action: String = words["duel.cue."+cue.kind]
	if cue.kind=="control":
		var receiver: String = words["duel.you" if cue.destination_side=="A" else "duel.enemy"]
		var name: String = cue.card.name if cue.card else words["inspect.hidden"]
		return link+name+"   "+action+"   "+_place(side,cue.zone,cue.slot)+" → "+_place(receiver,cue.destination,cue.target_slot)
	if cue.amount:
		var delta: int = cue.amount if cue.kind=="recover" else -cue.amount
		return link+side+"   "+action+"   LP  %+d" % delta
	var subject := side
	if not cue.card.is_empty():
		subject += "  "+cue.card.name
		if cue.index>=0 and cue.kind in ["resolve","negated","disabled"]:
			subject += "  "+(words["duel.choice_pendulum"] if cue.pendulum else words["duel.choice_effect"].format({"n":cue.index+1}))
	elif cue.zone:
		subject = _place(side,cue.zone,cue.slot)
	var dest := ""
	if cue.destination:
		var owner := ""
		if cue.destination_side and cue.destination_side!=cue.side:
			owner = words["duel.you" if cue.destination_side=="A" else "duel.enemy"]
		dest = "  →  "+owner+words.get("zone."+cue.destination,cue.destination)
	if cue.kind in ["attack","strike"] and cue.target_slot<0:
		action = words["duel.cue.direct" if cue.kind=="attack" else "duel.cue.direct_hit"]
	if cue.kind in ["attack","strike"] and cue.target_slot>=0:
		dest = "  →  "+(cue.defender if cue.defender else words["inspect.hidden"])
	return link+subject+"   "+action+dest

func _place(side: String, zone: String, slot: int) -> String:
	return words["zone.place"].format({"side":side,"zone":words.get("zone."+zone,zone),"pos":slot+1})
