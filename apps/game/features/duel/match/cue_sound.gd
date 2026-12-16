extends RefCounted
## 只在公开段落的播放时钟跨过落点时出声。缩放、重投影和战报回看不推进这个时钟。
const Clock := preload("strike_clock.gd")
const Impact := preload("cue_impact.gd")
const Damage := preload("damage_burst.gd")
const PRIORITY := {
	&"depleted":6, &"damage":5, &"recover":4, &"cost":4,
	&"finisher":3, &"impact":3, &"negate":3, &"fracture":3,
	&"control":2, &"activate":2, &"resolve":1, &"poise":1, &"flutter":1, &"target":1
}
const ACTION := {
	"attack":&"poise", "destroy":&"fracture", "depart":&"flutter",
	"disabled":&"negate", "negated":&"negate"
}

var _through := 0.0

static func summary(stage: Node, steps: Array) -> void:
	# 减少动态效果时整批同时生效，只取最高优先级最后一条已确认结果。
	var selected := &""
	for cue: Dictionary in steps:
		if cue.kind in ["damage","cost","recover"] and cue.amount<=0: continue
		var sound: StringName = ACTION.get(cue.kind,StringName(cue.kind))
		if cue.kind=="damage" and cue.get("depleted",false): sound = &"depleted"
		if cue.kind=="strike": sound = &"finisher" if cue.get("final_blow",false) else &"impact"
		if PRIORITY.has(sound) and PRIORITY[sound]>=PRIORITY.get(selected,0): selected = sound
	if selected!=&"": GameSfx.play(stage,selected)

func begin() -> void:
	_through = 0.0

func seek(progress: float) -> void:
	# 暂停可能把画面拉回可读区，恢复时不能把已经听过的声点再播一次。
	_through = maxf(progress,_through)

func advance(stage: Node, cue: Dictionary, t: float, rate: float, forming: bool) -> void:
	if t<=_through: return
	var last := _through
	_through = t
	var fast := rate>=4.0
	var pitch := 1.04 if rate>1.0 else 1.0
	var trim := -4.0 if fast else 0.0
	match cue.kind:
		"strike":
			_strike(stage,cue.get("final_blow",false),last,t,rate,trim)
		"damage","cost","recover":
			var contact := Damage.CONTACT if cue.kind=="damage" else Impact.LIFE_CONTACT
			if cue.amount>0 and last<contact and t>=contact:
				var depleted: bool = cue.kind=="damage" and cue.get("depleted",false)
				GameSfx.play(stage,&"depleted" if depleted else StringName(cue.kind),pitch,trim)
		"destroy","depart":
			if last<Impact.RELEASE and t>=Impact.RELEASE:
				if not fast or cue.kind=="destroy":
					GameSfx.play(stage,&"fracture" if cue.kind=="destroy" else &"flutter",pitch,trim)
			elif not fast and last<Impact.LAND and t>=Impact.LAND and cue.destination!="" and cue.destination_side in ["A","B"]:
				GameSfx.play(stage,&"settle",pitch)
		"activate","target","control","attack":
			if fast and cue.kind in ["target","attack"]: return
			var start := .16 if cue.kind=="control" else .075
			if last<start and t>=start and t<.58:
				GameSfx.play(stage,&"poise" if cue.kind=="attack" else StringName(cue.kind),pitch,trim)
		"resolve","disabled","negated":
			var resolve: bool = cue.kind=="resolve"
			if fast and resolve: return
			# 多环先展开整列，再让处理脉冲抵达焦点。无效只响一次封印声。
			var pulse := .15 if resolve else .34
			if forming: pulse = lerpf(.23,1.,pulse)
			if last<pulse and t>=pulse:
				GameSfx.play(stage,&"resolve" if resolve else &"negate",pitch,trim)

func _strike(stage: Node, closing: bool, last: float, t: float, rate: float, trim: float) -> void:
	var launch := Clock.FINISH_LAUNCH if closing else Clock.LAUNCH
	var contact := Clock.FINISH_CONTACT if closing else Clock.CONTACT
	if last<contact and t>=contact:
		# 中途加速或掉帧时，旧的警报、冲刺不能拖到命中之后。
		GameSfx.clear(stage)
		GameSfx.play(stage,&"finisher" if closing else &"impact",1.0,trim)
	elif rate<4.0 and last<launch and t>=launch:
		if closing: GameSfx.clear(stage)
		GameSfx.play(stage,&"rush",1.8 if rate==2.0 else 1.0)
	elif closing and rate<4.0 and last==0.0 and t<.20:
		GameSfx.play(stage,&"charge",1.8 if rate==2.0 else 1.0)
