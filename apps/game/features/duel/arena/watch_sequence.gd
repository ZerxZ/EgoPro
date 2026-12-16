extends RefCounted
## 观战只推进播放时钟。先播公开事件，再交付改变后的场面和同一帧的明牌。
const Resolution := preload("../match/resolution.gd")
const CueSound := preload("../match/cue_sound.gd")
var show := Resolution.new()
var arrival := preload("../match/entrance.gd").new()
var _log := preload("../match/journal.gd").new()
var _table: Control
var _pending := {}
var _last_public := {}
var _revealed := {}
var _delay := 0.0
var _step := false
var _still := ""

func setup(table: Control, field: Control, words: Dictionary) -> void:
	_table = table
	_log.words = words.duplicate()
	_log.words["duel.you"] = words["arena.team_a"]
	_log.words["duel.enemy"] = words["arena.team_b"]
	table.add_child(arrival)
	arrival.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	arrival.manual_clock = true
	table.add_child(show)
	show.setup(field,table,_log)
	show.cue_started.connect(func(): _table.review(show.history()))
	show.strip.use_host_controls()
	show.strip.inspect.connect(table._read_card)

func labels() -> Dictionary:
	return _log.words

func reset() -> void:
	GameSfx.clear(_table)
	arrival.finish()
	arrival.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	show.reset()
	_log.entries.clear()
	_last_public = {}
	_revealed = {}
	show.mouse_filter = Control.MOUSE_FILTER_STOP
	_pending = {}
	_delay = 0.0
	_still = ""
	_step = false

func pause(enabled: bool) -> void:
	_step = false
	if enabled:
		GameSfx.clear(_table)
		GameSfx.clear(arrival)
	arrival.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED if enabled else Control.MOUSE_BEHAVIOR_INHERITED
	show.mouse_filter = Control.MOUSE_FILTER_IGNORE if enabled else Control.MOUSE_FILTER_STOP
	if not enabled: show.resume()
	elif show.visible and not show.paused: show.toggle_pause()

func next() -> void:
	if arrival.visible:
		arrival.finish()
		_delay = 0.0
		return
	if show.visible:
		show.step_once()
		if show.visible: return
	_table.stop_speaking()
	_step = true
	_delay = 0.0

func caption() -> String:
	return _still if _delay>0.0 else ""

func advance(delta: float, rate: int, paused: bool) -> bool:
	if arrival.visible:
		if not paused: arrival.advance(delta*rate)
		return false
	if show.visible:
		show.advance(delta,rate)
		if show.visible: return false
	if _revealed:
		_record(_revealed)
		_revealed = {}
	if _pending:
		_commit(_pending,rate)
		_pending = {}
		# 单步落在后果发生后的桌面，不能在同一帧再读下一条，尤其不能跳到结算。
		_step = false
		return false
	if paused and not _step: return false
	_delay -= delta*rate
	if _table.speaking(delta*rate): return false
	return _step or _delay<=0.0

func receive(frame: Dictionary, rate: int, paused: bool) -> void:
	var cues: Array = frame.cues
	_still = ""
	var reduced: bool = _table.get_tree().root.get_meta("reduce_motion",false)
	# 发动时可能刚从手牌或盖放状态翻开，先把这次公开的位置和卡面放回桌面。
	var reveal: bool = not cues.is_empty() and cues.front().kind=="activate" and \
		cues.all(func(c): return c.kind in ["activate","target"])
	if not cues or reduced or not _table.has_frame():
		_commit(frame,rate)
		if reduced and cues:
			if not paused: CueSound.summary(_table,cues)
			_still = _log.describe(cues.back())
			_delay = 1.45
	else:
		if reveal:
			# 发动卡已翻开，但后续对象要等对应演出开始才可进入战报。
			_revealed = frame
			_commit(frame,rate)
		else:
			_pending = frame
		_table.clear_banner()
		_table.voice_cue(frame)
		show.resume()
		show.play(cues,frame.turn)
		if paused: show.toggle_pause()
	_step = false

func _record(frame: Dictionary) -> void:
	var visible := {"turn":frame.turn,"phase":frame.phase,"team":frame.team,"cues":frame.cues}
	for team in ["a","b"]:
		var side: Dictionary = frame[team]
		visible[team] = {"lp":side.lp,"MonsterZone":side.monsters,"SpellZone":side.spells}
	_log.track(visible,_last_public)
	_last_public = visible
	_table.review(_log.entries)

func _commit(frame: Dictionary, rate: int) -> void:
	if not _revealed: _record(frame)
	_delay = _hold(frame,_table._frame)
	var new_turn: bool = frame.turn>0 and frame.turn!=_table._frame.get("turn",0)
	# 标准和快速播放留出登场时间。4×、逐步及有独立演出的控制权转移只保留落场反馈。
	var enter: bool = rate<4 and not _step and not frame.cues and frame.turn==_table._frame.get("turn")
	var revealed: bool = _table.present(frame,rate==1 and not _step,arrival if enter else null)
	# 抽卡阶段以公开广播为准。明牌重载、换席手牌变化均不能泄露额外信息。
	if not _step and rate<4 and not frame.cues:
		if revealed:
			if not arrival.visible: GameSfx.play(_table,&"summon")
		elif frame.voices and frame.voices.front().kind=="draw":
			GameSfx.play(_table,&"draw")
		elif new_turn:
			GameSfx.play(_table,&"turn")
	if arrival.visible: _delay = 0.12
	show.strip.sync(frame.open_chain_id)
	if not frame.cues and not _step: _table.speak(frame.voices)
	if _step: _delay = 0.0

func _hold(frame: Dictionary, old: Dictionary) -> float:
	if frame.turn!=old.get("turn"): return 0.95
	if frame.cues: return 0.10
	if frame.phase!=old.phase: return 0.44
	# 只为新亮出的卡面留阅读时间。卡片去向与原因始终来自协议。
	for team in ["a","b"]:
		for row in ["monsters","spells"]:
			for cell: Dictionary in frame[team][row]:
				if cell.hidden: continue
				if not old[team][row].any(func(c): return c.slot==cell.slot and not c.hidden and c.card.get("id")==cell.card.get("id")):
					return 0.78
	return 0.12
