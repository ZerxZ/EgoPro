extends RefCounted
## 仅用于 37-motion。每个音效对齐下一张要写入的画面，不读取声卡，也不使用墙钟时间。

const RATE := 24000
const SAMPLES_PER_FRAME := 800  # 固定 30 fps
var frames := 0
var _events: Array[Dictionary] = []
var _source: Signal


func listen(source: Signal) -> void:
	_source = source
	_source.connect(_mark)


func _mark(stream: AudioStreamWAV, db: float, pitch: float) -> void:
	_events.append({"start":frames*SAMPLES_PER_FRAME,"stream":stream,"gain":db_to_linear(db),"pitch":pitch})


func write(path: String) -> bool:
	if not _source.is_null(): _source.disconnect(_mark)
	var mix := PackedFloat32Array()
	mix.resize(frames*SAMPLES_PER_FRAME)
	for event in _events:
		if not _mix_voice(mix,event.stream,event.start,event.gain,event.pitch): return false
	var peak := 0.0
	for value in mix: peak = maxf(peak,absf(value))
	if peak<=0.0 or not is_finite(peak): return false
	if peak>1.0:
		for i in mix.size(): mix[i] /= peak
	var file := FileAccess.open(path,FileAccess.WRITE)
	if not file: return false
	file.store_buffer(mix.to_byte_array())
	file.flush()
	var complete := file.get_error()==OK and file.get_length()==mix.size()*4
	file.close()
	if complete: print("BATTLE AUDIO OK / frames=",frames," sounds=",_events.size())
	return complete


func _mix_voice(mix: PackedFloat32Array, stream: AudioStreamWAV, start: int, gain: float, pitch: float) -> bool:
	if not stream or stream.stereo or stream.mix_rate!=RATE or stream.format!=AudioStreamWAV.FORMAT_16_BITS:
		return false
	var pcm := stream.data
	if pcm.is_empty() or pcm.size()%2 or pitch<=0.0 or not is_finite(pitch) or not is_finite(gain):
		return false
	# pitch_scale 改变播放速度，也会改变音效长度。线性插值后叠加，限长到实录最后一帧。
	var samples := pcm.size()>>1
	var count := mini(ceili(samples/pitch),mix.size()-start)
	for i: int in count:
		var source := i*pitch
		var index := floori(source)
		var a := pcm.decode_s16(index*2)
		var b := pcm.decode_s16((index+1)*2) if index+1<samples else 0
		mix[start+i] += lerpf(a,b,source-index)*gain/32768.0
	return true
