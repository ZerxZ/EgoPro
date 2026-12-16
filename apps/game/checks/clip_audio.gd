extends RefCounted
## 仅为 37-motion 标记每个实际发声点。只写项目音效键、播放参数和配乐起点。
var frame := 0
var _score := {}
var _events := []

func begin(music: AudioStreamPlayer) -> void:
	_score = {"offset":music.get_playback_position(),"volume":music.volume_linear}
	GameSfx.sounded.connect(_record)

func _record(cue: StringName, db: float, pitch: float) -> void:
	_events.append([frame,str(cue),db_to_linear(db),pitch])

func finish(directory: String) -> bool:
	GameSfx.sounded.disconnect(_record)
	var heard := PackedStringArray()
	for e in _events:
		if e[1] in ["impact","damage","charge","finisher","depleted"]:
			heard.append(e[1])
	print("BATTLE AUDIO / ",frame," frames / ",_events.size()," events / ",", ".join(heard))
	if heard != PackedStringArray(["impact","damage","impact","damage","charge","finisher","depleted"]):
		return false
	var file := FileAccess.open(directory.path_join("mix.json"),FileAccess.WRITE)
	if not file: return false
	file.store_string(JSON.stringify({"music":_score,"events":_events,"frames":frame}))
	file.close()
	return true
