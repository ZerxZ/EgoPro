extends RefCounted
## 仅消费确认过的公开事件。每局、每席、每类口上各有独立的轮换顺序，不向房间回传。
var _lines: Dictionary
var _cast: Array
var _cursor := {}
var _random := RandomNumberGenerator.new()
var _last_draw := -1

func setup(lines: Dictionary, people: Array) -> void:
	_lines = lines
	_cast = people
	_cursor.clear()
	_last_draw = -1

func line(seat: int, kind: String) -> Dictionary:
	if seat<0 or seat>=_cast.size() or kind not in ["draw","activate","chain"]: return {}
	var person: Dictionary = _cast[seat]
	var options: PackedStringArray = _lines.get(person.id,{}).get(kind,PackedStringArray())
	if options.is_empty(): return {}
	var track := str(seat)+":"+kind
	if not _cursor.has(track): _cursor[track] = _random.randi_range(0,options.size()-1)
	var index: int = _cursor[track]
	_cursor[track] = (index+1)%options.size()
	return {"name":person.name,"portrait":person.portrait,"text":options[index],"kind":kind}

# 对方也可以在我方回合发动。抽卡阶段按实际阶段去重，不从手牌数或抽牌消息推断。
func identify(frame: Dictionary) -> void:
	if _cast.is_empty(): return
	var tag := _cast.size()==4
	var mine: int = frame.get("local_seat",0) if tag else -1
	var other: int = frame.get("opponent_seat",2) if tag else 0
	var actor := other if frame.team=="B" else mine
	if actor>=0 and frame.phase=="Draw" and frame.turn>0 and frame.turn!=_last_draw:
		_last_draw = frame.turn
		var draw := line(actor,"draw")
		if draw: frame["draw_line"] = draw
	for cue in frame.cues:
		if cue.kind=="activate":
			cue["speech"] = line(other if cue.side=="B" else mine,"chain" if cue.link>1 else "activate")
