extends RefCounted
## 位移、镜头、光轨与声音共用同一条时间轴。最后一击只延长起手，不拉慢命中。
const LENGTH := .90
const LAUNCH := .23
const CONTACT := .48
const WINDUP := .94
const FINISH_LENGTH := WINDUP + LENGTH*(1.-LAUNCH)
const FINISH_LAUNCH := WINDUP/FINISH_LENGTH
const FINISH_CONTACT := FINISH_LAUNCH + LENGTH*(CONTACT-LAUNCH)/FINISH_LENGTH

static func alert(t: float) -> float:
	var seconds := t*WINDUP/LAUNCH
	return _pulse(seconds-.055,.23)+_pulse(seconds-.415,.275)

static func _pulse(seconds: float, length: float) -> float:
	return smoothstep(0.,.025,seconds)*(1.-smoothstep(length*.49,length,seconds))

static func motion(t: float, closing: bool) -> float:
	if not closing: return t
	if t<FINISH_LAUNCH: return LAUNCH*t/FINISH_LAUNCH
	return LAUNCH+(t-FINISH_LAUNCH)*(1.-LAUNCH)/(1.-FINISH_LAUNCH)

static func drive(t: float) -> float:
	# 末端速度陡升，接触点直接截停，避免匀速滑行或提前减速。
	return bezier_interpolate(0.,.015,.095,1.,clampf(inverse_lerp(LAUNCH,CONTACT,t),0.,1.))

static func release(t: float) -> float:
	return bezier_interpolate(0.,.26,1.,1.,clampf(inverse_lerp(.61,.96,t),0.,1.))
