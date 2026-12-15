extends RefCounted
## 只在相邻询问之间携带玩家点中的场格，绝不靠卡名、卡号或候选顺序代选。
const Grid := preload("geometry.gd")
var source := ""
var _target := ""
var _session := ""
var _next_ticket := 0
var _seat := -1
var _turn := -1

func clear() -> void:
	source = ""
	_target = ""
	_session = ""
	_next_ticket = 0
	_seat = -1
	_turn = -1

func begin(frame: Dictionary, choice: Dictionary, target: String) -> void:
	clear()
	if frame.prompt.get("type","")!="select_battle_cmd" or choice.side!="A" or choice.zone!="MonsterZone": return
	if choice.slot<0 or choice.slot>6: return
	source = Grid.key(choice.side,choice.zone,choice.slot)
	_session = frame.session
	_next_ticket = frame.prompt.id+1
	_seat = frame.local_seat
	_turn = frame.turn
	_target = target

func offer(frame: Dictionary) -> String:
	if not source: return ""
	if frame.session!=_session or frame.local_seat!=_seat or frame.turn!=_turn or frame.invalid or frame.cues:
		clear()
		return ""
	var ask: Dictionary = frame.prompt
	if not ask: return ""
	if ask.id==_next_ticket and ask.get("purpose","")=="attack" and ask.type=="select_card":
		var target := _target
		_target = ""
		_next_ticket = 0
		return target
	# 是否直攻由玩家决定。之后仍可提示攻击者，但必须重新手选目标。
	if ask.id==_next_ticket and ask.get("purpose","")=="direct_attack":
		_next_ticket += 1
		_target = ""
	else: clear()
	return ""
