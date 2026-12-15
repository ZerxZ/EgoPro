extends Node3D
## 一层底座、桌垫和共用材质的嵌板。阴影和纹样固定在台面，不随画面比例拉伸。
const Plan := preload("table_plan.gd")
const Enamel := preload("enamel.gdshader")
const Marble := preload("res://generated/starcity/art/scenes/tide_slate.png")
const Mat := preload("res://generated/starcity/art/scenes/tide_table.png")
const Monster := preload("res://generated/starcity/art/icons/swords.svg")
const Spell := preload("res://generated/starcity/art/icons/zap.svg")
const Extra := preload("res://generated/starcity/art/icons/gem.svg")
const Field := preload("res://generated/starcity/art/icons/compass.svg")

func build(centers: Dictionary) -> void:
	var size := Plan.EDGE*2
	var base := BoxMesh.new()
	base.size = Vector3(size.x,.121,size.y)
	var brass := StandardMaterial3D.new()
	brass.albedo_color = Color("bc8e52")
	base.material = brass
	_place(base,Vector3.DOWN*.095)
	_place(_plate(size,Mat,Color.WHITE,0),Vector3.DOWN*.032)
	var rows := {}
	for team in ["A","B"]:
		var ink := Color("53e1ff" if team=="A" else "ff8094")
		rows[team+":MonsterZone"] = _plate(Plan.TILE,Marble,ink,1,Monster)
		rows[team+":SpellZone"] = _plate(Plan.TILE,Marble,ink,1,Spell)
	var shared := _plate(Plan.TILE,Marble,Color("ffcf74"),2,Extra)
	var field := _plate(Plan.TILE,Marble,Color("54f0b0"),2,Field)
	for key: String in centers:
		if key.begins_with("EM:"): _place(shared,centers[key])
		elif key.ends_with("SpellZone:5"): _place(field,centers[key])
		elif key.contains("Zone:"): _place(rows[key.rsplit(":",true,1)[0]],centers[key])

func _plate(dim: Vector2, art: Texture2D, tint: Color, style: int, icon: Texture2D = null) -> PlaneMesh:
	var plate := PlaneMesh.new()
	plate.size = dim
	var enamel := ShaderMaterial.new()
	enamel.shader = Enamel
	enamel.set_shader_parameter("art",art)
	enamel.set_shader_parameter("tint",tint)
	enamel.set_shader_parameter("style",style)
	if icon: enamel.set_shader_parameter("glyph",icon)
	plate.material = enamel
	return plate

func _place(mesh: Mesh, point: Vector3) -> void:
	var piece := MeshInstance3D.new()
	piece.mesh = mesh
	piece.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(piece)
	piece.position = point
