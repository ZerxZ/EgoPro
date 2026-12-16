extends Node
## 局内动作、菜单和工坊共用固定声道。只在发声时持有对应节点的退出订阅。
signal sounded(cue: StringName, db: float, pitch: float)

const CHANNELS := 8
var _bank: Dictionary
var _voices: Array[AudioStreamPlayer] = []
var _owners: Array[Node] = []
var _cursor := 0
var _last_action := -1
var _last_button := -100
var _enabled := true


func _ready() -> void:
	# 编辑器首次扫描时还没有导入音频，推迟到运行时加载资源清单。
	_bank = load("res://audio/clips.gd").BANK
	for i in CHANNELS:
		var voice := AudioStreamPlayer.new()
		if AudioServer.get_bus_index(&"SFX") >= 0: voice.bus = &"SFX"
		add_child(voice)
		voice.finished.connect(_release.bind(i))
		_voices.append(voice)
		_owners.append(null)
	get_tree().node_added.connect(_observe)


func set_enabled(enabled: bool) -> void:
	_enabled = enabled
	if not enabled:
		for i in CHANNELS: _release(i)


func play(scope: Node, cue: StringName, pitch := 1.0, trim_db := 0.0) -> void:
	if not _enabled or not is_instance_valid(scope) or not scope.is_inside_tree() or scope.is_queued_for_deletion(): return
	if not _bank.has(cue):
		push_error("Missing SFX: " + str(cue))
		return
	_last_action = Engine.get_process_frames()
	var i := _cursor
	for offset in CHANNELS:
		var candidate := (_cursor + offset) % CHANNELS
		if not _voices[candidate].playing:
			i = candidate
			break
	_cursor = (i + 1) % CHANNELS
	_release(i)
	if scope != self and scope not in _owners:
		scope.tree_exiting.connect(clear.bind(scope))
	_owners[i] = scope
	var entry: Array = _bank[cue]
	var voice := _voices[i]
	voice.stream = entry[0]
	voice.volume_db = minf(entry[1] + trim_db, -1.0)
	voice.pitch_scale = clampf(pitch, 0.5, 2.0)
	voice.play()
	sounded.emit(cue, voice.volume_db, voice.pitch_scale)


func clear(scope: Node) -> void:
	for i in CHANNELS:
		if _owners[i] == scope: _release(i)


func _release(i: int) -> void:
	var scope := _owners[i]
	_owners[i] = null
	if is_instance_valid(scope) and scope != self and scope not in _owners:
		scope.tree_exiting.disconnect(clear.bind(scope))
	_voices[i].stop()


func _observe(node: Node) -> void:
	if node is BaseButton and not node.pressed.is_connected(_pressed.bind(node)):
		node.pressed.connect(_pressed.bind(node))


func _pressed(button: BaseButton) -> void:
	if not _enabled or button.disabled or not button.is_visible_in_tree(): return
	var cue := &"toggle" if button.toggle_mode else &"click"
	if button.name in [&"Back", &"Dismiss", &"Cancel", &"Close", &"Return"]: cue = &"back"
	# 同帧若有真实的交易、选卡、页面切换等反馈，就让出普通点击声。
	_button_feedback.call_deferred(cue, Engine.get_process_frames())


func _button_feedback(cue: StringName, frame: int) -> void:
	var now := Time.get_ticks_msec()
	if _last_action >= frame or now - _last_button < 52: return
	_last_button = now
	play(self, cue)
