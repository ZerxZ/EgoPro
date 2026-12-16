extends RefCounted
## 同名怪兽必须按场格命中。演练魔法只摆阵，攻击、取消与伤害均来自实际房间。

const ATTACKERS := [1,3,2]
var _targets := []
var _charged := false
var _warned := false
var _damage := []
var _strikes := 0
var _declared := false
var _returning := false
var _actor: Node
var _origin: Variant
var _defender: Node
var _defender_origin: Variant
var _field: Control
var _record := false


func play(flow: Node, table: Control, result: Dictionary) -> void:
	_field = table.get_node("Field")
	_record = "37-motion" in flow.shot_names
	var stage: Control = table._resolution
	var deadline := Time.get_ticks_msec()+56000
	var previous := {}
	var last := 0
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if result.has("error") or not is_instance_valid(table):
			flow._fail("battle room interrupted at ticket "+str(last))
			return
		var cue: Dictionary = stage.cue
		if _returning and cue.get("kind")!="strike":
			if not is_instance_valid(_actor) or not _origin.is_equal_approx(_pose(_actor)):
				flow._fail("attacker did not return after strike "+str(_strikes))
				return
			if not _record and (_field.battle_framed() or not _defender_reset()):
				flow._fail("camera or defender did not reset after strike "+str(_strikes))
				return
			_returning = false
		if table.get_node("Overlays").locked:
			if result.get("winner")!="TeamA" or result.a_lp!=8000 or result.b_lp!=0 or (
					_strikes!=3 or not _charged or _returning or _declared or _damage!=[2200,2200,3600]):
				flow._fail("battle ended without two targeted strikes and a direct hit: "+str(_damage))
			elif _record:
				await flow.get_tree().create_timer(.8).timeout
				if table.get_node("DuelMusic").playing:
					flow._fail("battle music continued after the result fade")
				table.set_meta("stop_recording",true)
				await RenderingServer.frame_post_draw
			return
		if table.resolving():
			if is_same(previous,cue): continue
			if cue.kind=="strike":
				if _record and not table.get_node("DuelMusic").playing:
					flow._fail("battle music did not start")
					return
				var closing: bool = cue.get("final_blow",false)
				if closing!=(_strikes==2):
					flow._fail("final blow must match only the third battle")
					return
				var t := preload("../features/duel/match/strike_clock.gd").motion(stage.progress,closing)
				if closing and not _warned and t>=.12:
					if preload("../features/duel/match/strike_clock.gd").alert(t)<.8:
						flow._fail("second warning missed the charge")
						return
					_warned = true
					await flow.capture_frame("37-alert")
				if closing and not _charged and t>=.185:
					if not stage._impact._bands.is_visible_in_tree() or t>.23 or not _displaced(_actor,_origin):
						flow._fail("missing final blow windup or side bands")
						return
					_charged = true
					await flow.capture_frame("37-charge")
				if t<.51: continue
			if cue.kind=="attack" and stage.progress<0.46: continue
			if cue.kind=="destroy" and stage.progress<.26: continue
			if cue.kind=="damage" and stage.progress<(.32 if _damage.size()==2 else .20): continue
			previous = cue
			await _event(flow,table,cue)
			continue
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.id<=last or q.id>60 or table._frame.invalid or not q.choices:
			flow._fail("stale or invalid battle ticket "+str(q.id)+" / "+q.type)
			return
		last = q.id
		if q.type=="select_battle_cmd":
			await _attack(flow,table)
		elif q.get("purpose","")=="attack":
			await _aim(flow,table,q)
		else:
			await _prepare(flow,table,q)
	if not flow.failed: flow._fail("battle timed out at ticket "+str(last))


func _prepare(flow: Node, table: Control, q: Dictionary) -> void:
	var choice: Dictionary = q.choices.front()
	if q.type=="select_idle_cmd":
		var kind := "to_end_phase" if table._frame.turn==1 else "activate"
		if table._frame.a.MonsterZone: kind = "to_battle_phase"
		var index: int = q.choices.find_custom(func(c): return c.kind==kind)
		if index<0:
			flow._fail("missing battle preparation action "+kind)
			return
		choice = q.choices[index]
	elif q.type=="select_turn_order": choice = q.choices.back()
	else:
		for option in q.choices:
			if option.kind in ["pass_chain","no","finish"]:
				choice = option
				break
	table._pick(choice)
	if choice.kind=="to_end_phase" and table.get_node("Overlays").visible: await flow._press("Accept")
	elif not table._decision.submitted and table._decision.valid_count(): table._submit()


func _attack(flow: Node, table: Control) -> void:
	if _strikes>=3 or _declared or table._frame.b.MonsterZone.size()!=2-_strikes:
		flow._fail("attack cancelled, repeated or removed the wrong number of defenders")
		return
	var ticket: int = table._decision.question.id
	# 前两次用 2D，最后一次切回默认的真实 3D 牌桌。
	for i in 2:
		if _field.spatial==(_strikes==2): break
		await flow._press("Angle")
		if flow.failed: return
	var key := "A:MonsterZone:"+str(ATTACKERS[_strikes])
	if _field.spatial!=(_strikes==2) or table._decision.question.get("id")!=ticket or (
			table._decision.submitted or not table._decision.places.has(key)):
		flow._fail("attack command lost its ticket or source "+key)
		return
	_actor = _piece(key)
	if not _actor or not _actor.is_visible_in_tree():
		flow._fail("attacking card is not on the table")
		return
	_origin = _pose(_actor)
	if _strikes==0 and _targets:
		await _drag(flow,_point(key),_point("B:MonsterZone:"+str(_targets[0])))
	else: await flow._click(_point(key))


func _aim(flow: Node, table: Control, q: Dictionary) -> void:
	if not table._decision.attack_targeting() or not table._field_prompt.visible or (
			table.attacking_from()!="A:MonsterZone:"+str(ATTACKERS[_strikes])):
		flow._fail("missing attack prompt or source marker")
		return
	if not _targets:
		var targets: Array = q.choices.filter(func(c): return c.kind=="card" and c.side=="B")
		if not q.cancel or targets.size()!=2 or table._decision.places.size()!=2:
			flow._fail("expected two distinct targets plus a cancel action")
			return
		_targets = [targets.back().slot,targets.front().slot,-1]
		await flow._settle()
		var hover := InputEventMouseMotion.new()
		hover.position = _point("B:MonsterZone:"+str(_targets[0]))
		flow.get_tree().root.push_input(hover,true)
		if not _field._lane.visible or table._decision.submitted or _field._attacker!=table.attacking_from():
			flow._fail("hover did not aim at the second monster or committed early")
			return
		var prompt: Control = table._field_prompt
		var front: Rect2 = _field.grid.rects["A:MonsterZone:2"]
		if minf(prompt._caption.position.y,prompt._cancel.position.y)<front.end.y:
			flow._fail("attack prompt covered the monster stats")
			return
		await flow.capture_frame("37-aim")
		if _record:
			preload("player_check.gd").record_clip(flow,table)
			await flow.get_tree().create_timer(.38).timeout
		await flow._press("CancelAttack")
	elif _strikes==1:
		await flow._click(_point("B:MonsterZone:"+str(_targets[1])))
	else: flow._fail("drag did not submit the exact target on the next ticket")


func _event(flow: Node, table: Control, cue: Dictionary) -> void:
	if cue.kind=="destroy" and _strikes==1 and cue.side=="B" and cue.zone=="MonsterZone":
		await flow.capture_frame("37-break")
	if cue.kind=="damage" and cue.side=="B":
		var lethal := _damage.size()==2
		if cue.get("depleted")!=lethal:
			flow._fail("LP depletion marker does not match the damage sequence")
			return
		if not _damage: await flow.capture_frame("37-damage")
		if lethal:
			if not table._resolution._impact._wave or not table._resolution._impact._wave.visible:
				flow._fail("LP depletion wave is missing")
				return
			await flow.capture_frame("37-finish")
		_damage.append(cue.amount)
	if cue.kind not in ["attack","strike"]: return
	if not _targets or _strikes>=3 or cue.side!="A" or cue.destination_side!="B" or (
			cue.slot!=ATTACKERS[_strikes] or cue.target_slot!=_targets[_strikes] or table._decision.question):
		flow._fail("wrong source, target or open input during "+cue.kind)
		return
	if cue.kind=="attack" and not _declared:
		if not _origin.is_equal_approx(_pose(_actor)):
			flow._fail("attack declaration already moved the card")
			return
		if not _record and cue.target_slot>=0:
			_defender = _piece("B:MonsterZone:"+str(cue.target_slot))
			if not is_instance_valid(_defender):
				flow._fail("attack target is absent before impact")
				return
			_defender_origin = _pose(_defender)
		else: _defender_origin = null
		if cue.target_slot<0: await flow.capture_frame("37-declare")
		_declared = true
		return
	if cue.kind!="strike" or not _declared or not _displaced(_actor,_origin):
		flow._fail("strike missing its declaration or physical lunge")
		return
	if not _record and (not _field.battle_framed() or (
			cue.target_slot>=0 and not _displaced(_defender,_defender_origin))):
		flow._fail("strike missing its camera or defender recoil")
		return
	# 连续录制保留完整节奏，普通截图额外检验暂停和跳过。
	if _record:
		if _strikes!=1: await flow.capture_frame("37-strike" if _strikes==0 else "37-direct")
	elif _strikes==0:
		await flow._press("PauseCue")
		var hit: Variant = _pose(_actor)
		var recoil: Variant = _pose(_defender)
		await flow._settle()
		if not table._resolution.paused or table._decision.question or not _field.battle_framed() or (
				not hit.is_equal_approx(_pose(_actor)) or not recoil.is_equal_approx(_pose(_defender))):
			flow._fail("attack moved while paused")
			return
		await flow.capture_frame("37-strike")
		await flow._press("PauseCue")
	elif _strikes==1: table._resolution.skip()
	else: await flow.capture_frame("37-direct")
	_strikes += 1
	_declared = false
	_returning = true


func _piece(key: String) -> Node:
	return _field._table.piece(key) if _field.spatial else _field._faces.get(key)


func _pose(piece: Node) -> Variant:
	if piece is Control: return (piece as Control).get_transform()
	return (piece as Node3D).transform


func _defender_reset() -> bool:
	return _defender_origin==null or (is_instance_valid(_defender) and _defender_origin.is_equal_approx(_pose(_defender)))


func _displaced(piece: Node, origin: Variant) -> bool:
	if not is_instance_valid(piece): return false
	# 2D 推镜会重排所有场格。局部缩放也发生变化才算出击或后退。
	if piece is Control: return not origin.get_scale().is_equal_approx(piece.scale)
	return not origin.is_equal_approx(_pose(piece))


func _point(key: String) -> Vector2:
	return _field.get_global_transform_with_canvas()*_field.grid.rects[key].get_center()


func _drag(flow: Node, start: Vector2, end: Vector2) -> void:
	var root := flow.get_tree().root
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = start
	root.push_input(touch,true)
	await flow.get_tree().process_frame
	var drag := InputEventScreenDrag.new()
	drag.position = end
	drag.relative = end-start
	root.push_input(drag,true)
	await flow.get_tree().process_frame
	var release := InputEventScreenTouch.new()
	release.position = end
	root.push_input(release,true)
