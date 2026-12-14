extends RefCounted

var words: Dictionary
var entries: Array[Dictionary] = []
var new_effect := ""

func record(caption: String, kind := "phase", team := "", card := {}) -> void:
	entries.append({"caption":caption,"kind":kind,"team":team,"card":card})
	if entries.size()>180: entries.pop_front()

func phase(frame: Dictionary) -> String:
	return words.get("arena.phase."+frame.phase,words["duel.wait_turn"])

func track(frame: Dictionary, old: Dictionary) -> void:
	new_effect = ""
	if frame.turn and (frame.turn != old.get("turn") or frame.phase != old.get("phase")):
		var team: String = words["duel.you" if frame.team == "A" else "duel.enemy"]
		var turn: String = words["duel.turn"].format({"n":frame.turn})
		record(turn+"   "+words["duel.event"].format({"side":team,"phase":phase(frame)}),"phase",frame.team)
	var earlier: Dictionary = old.get("activated",{}) if old.get("turn")==frame.turn else {}
	for note in frame.activation_notes:
		if note.index in earlier.get(note.key,[]): continue
		var owner: String = words["duel.you" if note.team=="A" else "duel.enemy"]
		new_effect = words["duel.p_activated" if note.pendulum else "duel.activated"].format({"side":owner,"card":note.card,"n":note.index+1})
		record(new_effect,"effect",note.team)
	for team in ["a","b"]:
		if not old.has(team): continue
		var now: Dictionary = frame[team]
		var before: Dictionary = old[team]
		var side: String = words["duel.you" if team=="a" else "duel.enemy"]
		if now.lp != before.lp:
			record(words["duel.vital"].format({"side":side,"old":before.lp,"now":now.lp}),"lp",team.to_upper())
		for row in ["MonsterZone","SpellZone"]:
			for entry in now[row]:
				if entry.hidden or entry.card.is_empty(): continue
				if before[row].any(func(c): return c.slot==entry.slot and not c.hidden and c.card==entry.card): continue
				record(words["duel.record"].format({"action":side+"  "+words["zone."+row],"card":entry.card.name}),
					"card",team.to_upper(),entry.card)
