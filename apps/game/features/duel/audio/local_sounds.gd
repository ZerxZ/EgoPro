extends RefCounted
## 玩家在 user://duel_audio 放入自有音频即可替换单个声点，缺项沿用原声。
const SLOTS := ["poise","charge","rush","impact","fracture","flutter","settle","damage","depleted",
	"attack","directattack","destroyed","explode"]
const ALIASES := {"attack":"poise","destroyed":"fracture","explode":"depleted"}

static func read() -> Dictionary:
	var bank := {}
	if not DirAccess.dir_exists_absolute("user://duel_audio"): return bank
	for slot in SLOTS:
		for ext in ["ogg","wav"]:
			var path := "user://duel_audio/%s.%s"%[slot,ext]
			if not FileAccess.file_exists(path): continue
			var file := FileAccess.open(path,FileAccess.READ)
			if not file or file.get_length()<=0 or file.get_length()>1048576: continue
			var data := file.get_buffer(file.get_length())
			var sample: AudioStream
			if ext=="ogg":
				sample = AudioStreamOggVorbis.load_from_buffer(data)
				if sample: (sample as AudioStreamOggVorbis).loop = false
			else:
				sample = AudioStreamWAV.load_from_buffer(data)
				if sample: (sample as AudioStreamWAV).loop_mode = AudioStreamWAV.LOOP_DISABLED
			if sample and sample.get_length()>0. and sample.get_length()<=2.:
				bank[slot] = sample
				break
	for name: String in ALIASES:
		var slot: String = ALIASES[name]
		if bank.has(name) and not bank.has(slot): bank[slot] = bank[name]
	return bank
