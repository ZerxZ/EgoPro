extends RefCounted
## 每局独立的演出时钟。只控制注册的补间与动画计时，不改变输入、协议轮询和全局时间。
var rate := 1.0
var _running: Array[Tween] = []

func set_fast(enabled: bool) -> void:
	rate = 2.0 if enabled else 1.0
	for animation in _running:
		if animation.is_valid(): animation.set_speed_scale(rate)

func tween(owner: Node) -> Tween:
	_running = _running.filter(func(t: Tween): return t.is_valid())
	var animation := owner.create_tween().set_speed_scale(rate)
	_running.append(animation)
	return animation
