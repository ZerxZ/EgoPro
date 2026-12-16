extends AudioStreamPlayer
## 每张牌桌独占一个播放器。局内变速只作用于演出，不改变音乐的节拍。

const LEVEL_DB := -9.0
const MUTE_KEY := &"duel_music_muted"
var _fade: Tween

func _ready() -> void:
	if AudioServer.get_bus_index(&"Music") >= 0: bus = &"Music"

func begin(paused := false) -> void:
	# 再战可能早于上一局淡出结束，不能让旧回调停掉新曲。
	if _fade and _fade.is_valid(): _fade.kill()
	stop()
	volume_linear = 0.0
	play()
	stream_paused = paused
	if not get_tree().root.get_meta(MUTE_KEY, false):
		_fade_to(db_to_linear(LEVEL_DB), 0.28)

func finish() -> void:
	if stream_paused or not playing:
		stop()
		return
	_fade_to(0.0, 0.75)
	_fade.tween_callback(stop)

func toggle_mute(event: InputEventKey) -> bool:
	if not playing or event.get_keycode_with_modifiers() != KEY_M: return false
	var focus := get_viewport().gui_get_focus_owner()
	if focus is LineEdit or focus is TextEdit: return false
	var muted: bool = not get_tree().root.get_meta(MUTE_KEY, false)
	get_tree().root.set_meta(MUTE_KEY, muted)
	_fade_to(0.0 if muted else db_to_linear(LEVEL_DB), 0.12)
	return true

func _fade_to(target: float, seconds: float) -> void:
	if _fade and _fade.is_valid(): _fade.kill()
	_fade = create_tween()
	_fade.tween_property(self, "volume_linear", target, seconds).set_trans(Tween.TRANS_SINE)
