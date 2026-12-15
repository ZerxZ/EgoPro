extends RefCounted

const Scout := preload("../scout/scout.gd")
const HiddenHand := preload("../arena/hidden_hand.gd")
const Grid := preload("geometry.gd")
const SeatArt := preload("../arena/seat_art.gd")
enum Mode { INDEPENDENT, SHARE, CONTROL, GUARD }
var seats: Array
var _mode: int
var _play: Control
var _read: Callable
var _words: Dictionary
var _scout: Scout
var _backs: HiddenHand

func setup(play: Control, model: Dictionary, read: Callable) -> void:
	_play = play
	seats = model.tag_seats
	_mode = model.partner_mode
	_read = read
	_words = model.text
	play.get_node("Score").enable_tag()
	if _mode==Mode.INDEPENDENT:
		var hand := play.get_node("Hand")
		_backs = HiddenHand.new()
		_backs.sleeve = hand.sleeve
		_backs.mouse_filter = Control.MOUSE_FILTER_IGNORE
		hand.add_child(_backs)
		_backs.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	else:
		play.get_node("Toolbar").enable_partner(_open)

func name_of(index: int) -> String:
	return SeatArt.code(index,4)+"  "+seats[index].person.name

func identify(frame: Dictionary) -> bool:
	if _backs: _backs.present(frame.a.hand if frame.local_seat==1 else 0)
	if frame.turn<1: return false
	var mine := name_of(frame.local_seat)
	var other := name_of(frame.opponent_seat)
	# 非回合方也能连锁。询问交给谁和轮到谁行动分开显示。
	frame["turn_label"] = other if frame.team=="B" else mine
	var status := _status(frame)
	_play.get_node("Score").holders(mine,other,status)
	var previous: Dictionary = _play._frame
	if previous.get("turn",0)<1: return false
	# 两席使用相同卡组时同卡号也不能复用前一席的手牌节点、动作和查卡标记。
	var changed_hand: bool = frame.local_seat!=previous.local_seat
	if changed_hand:
		_play.reset_handoff()
		if frame.hand: _play.get_node("Info").inspect(frame.hand.front())
	var key := "local_seat" if frame.team=="A" else "opponent_seat"
	if frame[key]==previous[key]: return changed_hand
	var index: int = frame[key]
	frame["handoff"] = {
		"previous":SeatArt.code(previous[key],4),
		"portrait":seats[index].person.portrait,
		"status":_words["partner.return"] if index==0 else status if index==1 else ""
	}
	return changed_hand

func _status(frame: Dictionary) -> String:
	if frame.team!="A" and not frame.prompt: return ""
	if frame.local_seat==0: return _words["partner.self"]
	if _mode==Mode.CONTROL or frame.prompt: return _words["partner.control"]
	return _words["tag_prep.guard" if _mode==Mode.GUARD else "partner.ai"]

func review(frame: Dictionary, approve: Callable, takeover: Callable) -> bool:
	if not frame.reviewing or frame.invalid or frame.proposal.is_empty(): return false
	var items: Array[Dictionary] = []
	var places := {}
	var order := {}
	for index in frame.proposal:
		var at: int = frame.prompt.choices.find_custom(func(c): return c.id==index)
		if at<0: return false
		var choice: Dictionary = frame.prompt.choices[at]
		if not choice.card or choice.side!="A": return false
		items.append(choice)
		if choice.zone not in ["Hand","MonsterZone","SpellZone"]: continue
		var key := Grid.key("A",choice.zone,choice.slot)
		places[key] = [choice]
		order[key] = items.size()
	_play.get_node("Field").mark(places,order,true)
	_play.get_node("Hand").mark(places,order)
	var info := _play.get_node("Info")
	_show_review_status(frame,"partner.choose")
	_play.get_node("Overlays").guard(seats[1].person,items,frame,
		approve.bind(Array(frame.proposal)),_resume.bind(frame,takeover),info)
	return true

func _show_review_status(frame: Dictionary, key: String) -> void:
	_play.get_node("Score").holders(name_of(frame.local_seat),name_of(frame.opponent_seat),_words[key])

func _resume(frame: Dictionary, takeover: Callable) -> void:
	_show_review_status(frame,"partner.control")
	takeover.call()

func _open() -> void:
	if is_open() or _play.get_node("Overlays").visible or _play.get_node("Cover").visible: return
	if _play.get_node("Info").has_modal() or _play.resolving() or _play._after_motion.is_valid(): return
	var info: Dictionary = _read.call()
	if info.is_empty(): return
	_play.cancel_drag()
	info.label = "A2"
	info.name = seats[1].person.name
	_scout = Scout.new()
	_play.add_child(_scout)
	_scout.closed.connect(_closed)
	_scout.setup(_words,[info],1)

func _closed() -> void:
	_scout.queue_free()
	_scout = null

func is_open() -> bool:
	return is_instance_valid(_scout)

func close() -> bool:
	return is_open() and _scout.close_modal()
