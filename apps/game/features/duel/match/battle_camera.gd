extends RefCounted
## 只在交锋期间改投影。以原机位的落点定构图，不将上一帧的放大结果再次代入。
const Clock := preload("strike_clock.gd")
var active := false
var _focus := Vector2.ZERO
var _axis := Vector2.UP

func frame(grid: RefCounted, table: TextureRect, dim: Vector2, flat: bool, source: String, target: String, direct: bool, t: float, closing: bool) -> void:
	if not active:
		if not grid.rects.has(source) or not grid.rects.has(target): return
		_focus = grid.rects[target].get_center()
		_axis = grid.rects[source].get_center().direction_to(_focus)
		active = true
	var wind := smoothstep(0.,Clock.LAUNCH,t)
	var rush := Clock.drive(t)
	var jolt := smoothstep(.48,.502,t)*(1.-smoothstep(.55,.595,t))
	var rebound := smoothstep(.55,.60,t)*(1.-smoothstep(.60,.71,t))
	var push := (wind*.34+rush*.66)*(1.-Clock.release(t))
	var zoom := 1.+(.16 if direct else .125)*push + .021*jolt
	var pan := (dim*.5-_focus)*(zoom-1.)*.88
	if closing:
		# 蓄势跟随出击者，冲刺时交给目标。采样基准始终在原始投影上。
		zoom += .095*wind*(1.-rush)
		pan += _axis*dim.y*.046*wind*(1.-rush)
	pan += _axis*dim.y*(.018*jolt-.008*rebound)
	if table: table.battle_frame(zoom,pan,target)
	else: grid.fit(dim*zoom,flat,pan+dim*(.5-.5*zoom))

func restore(grid: RefCounted, table: TextureRect, dim: Vector2, flat: bool) -> void:
	active = false
	if table: table.battle_frame(1.,Vector2.ZERO,"")
	else: grid.fit(dim,flat)
