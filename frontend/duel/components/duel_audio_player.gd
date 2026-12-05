extends Node
class_name DuelAudioPlayer
## DuelAudioPlayer — 通用化 BYOD 外部音效/BGM 播放器（适配标准 YGOPro sound/*.wav + sound/BGM/ 及 MDPro3 Sound/）。
## 严格零内置版权音频：所有音频按需从用户挂载的外部目录直读，未挂载或文件缺失时静默降级零报错。

var _sfx_map: Dictionary = {} # key -> absolute path
var _bgm_map: Dictionary = {} # mood -> Array[String]
var _stream_cache: Dictionary = {} # path -> AudioStream
var _sfx_pool: Array[AudioStreamPlayer] = []
var _sfx_cursor: int = 0
var _bgm_player: AudioStreamPlayer
var _current_bgm_mood: String = ""
var _muted: bool = false
var _bgm_volume_01: float = 0.80
var _sfx_volume_01: float = 0.85
var _voice_volume_01: float = 0.90


func _ready() -> void:
	for i in range(6):
		var p := AudioStreamPlayer.new()
		p.name = "Sfx_%d" % i
		p.volume_db = _calc_db(-6.0, _sfx_volume_01)
		add_child(p)
		_sfx_pool.append(p)

	_bgm_player = AudioStreamPlayer.new()
	_bgm_player.name = "BgmPlayer"
	_bgm_player.volume_db = _calc_db(-14.0, _bgm_volume_01)
	add_child(_bgm_player)


func _calc_db(base_db: float, linear_01: float) -> float:
	var v := clampf(linear_01, 0.0, 1.0)
	if v <= 0.01:
		return -80.0
	return base_db + linear_to_db(v)


func set_bgm_volume(vol_01: float) -> void:
	_bgm_volume_01 = clampf(vol_01, 0.0, 1.0)
	if is_instance_valid(_bgm_player):
		_bgm_player.volume_db = _calc_db(-14.0, _bgm_volume_01)


func set_sfx_volume(vol_01: float) -> void:
	_sfx_volume_01 = clampf(vol_01, 0.0, 1.0)
	var target_db := _calc_db(-6.0, _sfx_volume_01)
	for p in _sfx_pool:
		if is_instance_valid(p):
			p.volume_db = target_db


func set_voice_volume(vol_01: float) -> void:
	_voice_volume_01 = clampf(vol_01, 0.0, 1.0)


func _exit_tree() -> void:
	stop_bgm()
	if is_instance_valid(_bgm_player):
		_bgm_player.stream = null
	for p in _sfx_pool:
		if is_instance_valid(p):
			p.stop()
			p.stream = null
	_stream_cache.clear()


func configure_catalog(sfx_paths: Dictionary, bgm_by_mood: Dictionary) -> void:
	_sfx_map = sfx_paths.duplicate(true)
	_bgm_map = bgm_by_mood.duplicate(true)
	_stream_cache.clear()


func set_muted(muted: bool) -> void:
	_muted = muted
	if _muted and is_instance_valid(_bgm_player):
		_bgm_player.stop()


func play_sfx(key: String, pitch_scale: float = 1.0) -> void:
	if _muted or _sfx_pool.is_empty():
		return
	var path: String = String(_sfx_map.get(key, ""))
	if path == "" and key == "specialsummon":
		path = String(_sfx_map.get("summon", ""))
	if path == "" and key == "directattack":
		path = String(_sfx_map.get("attack", ""))
	if path == "":
		return

	var stream: AudioStream = _load_audio_stream(path, false)
	if stream == null:
		return

	var player: AudioStreamPlayer = _sfx_pool[_sfx_cursor % _sfx_pool.size()]
	_sfx_cursor = (_sfx_cursor + 1) % _sfx_pool.size()
	player.stream = stream
	player.pitch_scale = clampf(pitch_scale, 0.55, 2.0)
	player.play()


func play_bgm(mood: String) -> void:
	if _muted or not is_instance_valid(_bgm_player):
		return
	if mood == _current_bgm_mood and _bgm_player.playing:
		return

	var tracks: Variant = _bgm_map.get(mood, [])
	if not (tracks is Array) or (tracks as Array).is_empty():
		if mood != "duel":
			tracks = _bgm_map.get("duel", [])
	if not (tracks is Array) or (tracks as Array).is_empty():
		return

	var list: Array = tracks as Array
	var pick_path: String = String(list[randi() % list.size()])
	var stream: AudioStream = _load_audio_stream(pick_path, true)
	if stream == null:
		return

	_current_bgm_mood = mood
	_bgm_player.stream = stream
	_bgm_player.play()


func stop_bgm() -> void:
	_current_bgm_mood = ""
	if is_instance_valid(_bgm_player):
		_bgm_player.stop()


func _load_audio_stream(path: String, enable_loop: bool) -> AudioStream:
	if path == "" or not FileAccess.file_exists(path):
		return null
	var cache_key := "%s|%s" % [path, str(enable_loop)]
	if _stream_cache.has(cache_key):
		return _stream_cache[cache_key] as AudioStream

	var ext := path.get_extension().to_lower()
	var stream: AudioStream = null
	if ext == "wav":
		stream = AudioStreamWAV.load_from_file(path)
	elif ext == "mp3":
		var mp3 := AudioStreamMP3.load_from_file(path)
		if mp3 != null:
			mp3.loop = enable_loop
			stream = mp3
	elif ext == "ogg":
		var ogg := AudioStreamOggVorbis.load_from_file(path)
		if ogg != null:
			ogg.loop = enable_loop
			stream = ogg

	if stream != null:
		if _stream_cache.size() >= 64:
			_stream_cache.clear()
		_stream_cache[cache_key] = stream
	return stream
