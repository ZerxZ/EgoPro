extends Node
## 局内短音效只跟随公开演出进度。换段让已响的尾音自然消退，跳过的声点不补播。

signal sounded(stream: AudioStreamWAV, db: float, pitch: float)

# 进度、原始 PCM、音量 dB、是否可在 4× 时省略。
const Clock := preload("../match/strike_clock.gd")
const RUSH := preload("rush.wav")
const CRASH := preload("impact.wav")
const FINAL_BLOW := [
	[.0,preload("charge.wav"),-10.5,true],
	[Clock.FINISH_LAUNCH,RUSH,-9.,true],
	[Clock.FINISH_CONTACT,CRASH,-2.6,false]
]
const LOSS := [.52,preload("damage.wav"),-10.0,false]
const FINISH := [[.16,preload("depleted.wav"),-9.5,false],LOSS]
const LAND := [.91,preload("settle.wav"),-14.0,true]
const SILENT := []
const CUES := {
	"attack": [[.06,preload("poise.wav"),-13.0,true]],
	"strike": [[Clock.LAUNCH,RUSH,-9.,true],[Clock.CONTACT,CRASH,-3.2,false]],
	"damage": [LOSS],
	"destroy": [[.40,preload("fracture.wav"),-6.5,false],LAND],
	"depart": [[.40,preload("flutter.wav"),-14.5,true],LAND]
}

var _voices: Array[AudioStreamPlayer] = []
var _voice := 0
var _notes: Array = SILENT
var _next := 0
var _land := false
var _custom := {}
var _direct := false


func _ready() -> void:
	# 本地可选音色不参与发行和实机录制。只处理明确放入应用数据目录的短音频。
	if OS.get_environment("EGOPRO_GAME_SLOTS").is_empty():
		_custom = preload("local_sounds.gd").read()
	var bus := &"SFX" if AudioServer.get_bus_index(&"SFX")>=0 else &"Master"
	for i in 4:
		var player := AudioStreamPlayer.new()
		player.bus = bus
		add_child(player)
		_voices.append(player)


func begin(kind: String, depleted: bool, land: bool, closing: bool, direct: bool) -> void:
	_direct = kind=="attack" and direct
	_notes = FINISH if kind=="damage" and depleted else CUES.get(kind,SILENT)
	if closing: _notes = FINAL_BLOW
	_next = 0
	_land = land


func sample(t: float, rate: float) -> void:
	if rate<=0.0 or _voices.is_empty(): return
	while _next<_notes.size() and _notes[_next][0]<=t:
		var beat: Array = _notes[_next]
		_next += 1
		if is_same(beat,LAND) and not _land: continue
		# 快进或卡帧时保留命中与结果，不让蓄势、落定等装饰与主音挤在一起。
		if beat[3] and (rate>=4.0 or t-beat[0]>.24): continue
		var pitch := clampf(1.0+(rate-1.0)*.06,1.0,1.12)
		if rate==2. and (beat[1]==RUSH or beat==FINAL_BLOW[0]): pitch = 1.8
		_play(beat[1],beat[2]-(3.5 if rate>=4.0 else 0.0),pitch)


func _play(stream: AudioStreamWAV, db: float, pitch: float) -> void:
	var player := _voices[_voice]
	_voice = (_voice+1)%_voices.size()
	var voice := stream.resource_path.get_file().get_basename()
	if _direct and _custom.has("directattack"): voice = "directattack"
	player.stream = _custom.get(voice,stream)
	player.volume_db = db
	player.pitch_scale = pitch
	player.play()
	if player.playing and player.stream==stream: sounded.emit(stream,player.volume_db,player.pitch_scale)


func reset() -> void:
	_notes = SILENT
	_next = 0
	_voice = 0
	for player in _voices:
		player.stop()
		player.stream = null


func _exit_tree() -> void:
	reset()
