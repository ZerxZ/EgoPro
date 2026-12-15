extends Control
## 静态印刷层和动效分开。背面只有一张共享着色器的画窗，立绘从不经过材质。
const Crystal := preload("crystal.gdshader")
const Print := preload("keepsake_print.gd")
const Sheet := preload("../card_sheet.gd")
const Styles := preload("../card_styles.gd")
const Contour := preload("../card_contour.gd")
const MOTIFS := {"fusion": 0, "synchro": 1, "ritual": 2}

var _material := ShaderMaterial.new()
var _period := 12.0
var _phase := 0.0
var _print: Print


func setup(person: Dictionary, text: Dictionary, animate: bool, monster: bool, mode := "framed") -> void:
	var info: Dictionary = person.keepsake
	size = Sheet.SIZE
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_period = info.period
	_material.shader = Crystal
	_material.set_shader_parameter("motif", MOTIFS[info.motif])
	_material.set_shader_parameter("aura", Color(info.aura))
	if monster and not person.monster.has("full_art"):
		mode = "rd_framed" if Styles.is_rd(mode) else "framed"
	var height := Print.art_end(monster,mode,person.monster if monster else {}) - 34.
	_material.set_shader_parameter("window_height", height)
	_material.set_shader_parameter("full_body", Styles.base(mode) != "framed")
	var sky := ColorRect.new()
	sky.position = Vector2(7, 36)
	sky.size = Vector2(486, height)
	sky.material = _material
	sky.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(sky)
	_print = Print.new()
	add_child(_print)
	_print.setup(person, text, monster, mode)
	set_process(animate)


func highlight(active: PackedInt32Array) -> void:
	_print.highlight(active)


func _process(delta: float) -> void:
	_phase = fposmod(_phase + delta / _period, 1.0)
	_material.set_shader_parameter("phase", _phase)


func _draw() -> void:
	Contour.fill(self, Rect2(Vector2.ZERO, Sheet.SIZE), 26, Print.INK)
