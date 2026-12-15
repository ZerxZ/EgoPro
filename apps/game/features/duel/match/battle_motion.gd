extends RefCounted
## 冲刺借用桌面上现有的卡片。进度可反向采样，跳过、重排和中途切镜都要先归位。
const Clock := preload("strike_clock.gd")
var _face: Control
var _model: Node3D
var _home: Transform3D
var _position: Vector2
var _rotation: float
var _scale: Vector2
var _order: int

func reset() -> void:
	if is_instance_valid(_face):
		_face.position = _position
		_face.rotation = _rotation
		_face.scale = _scale
		_face.z_index = _order
	if is_instance_valid(_model): _model.transform = _home
	_model = null
	_face = null

func _bind(face: Control, table: TextureRect, key: String) -> void:
	var model: Node3D = table.piece(key) if table else null
	if model != _model or face != _face:
		reset()
		_face = face
		_position = face.position
		_rotation = face.rotation
		_scale = face.scale
		_order = face.z_index
		_model = model
		if model: _home = model.transform

func sample(face: Control, table: TextureRect, key: String, path: Vector2, height: float, t: float) -> void:
	_bind(face,table,key)
	var axis := path.normalized()
	# 收势、离桌、冲出、短暂停顿、回落。卡片前沿抵达碰撞点，保留守方的主体。
	var raise_card := bezier_interpolate(0.,.1,1.08,1.,clampf(t/Clock.LAUNCH,0.,1.))
	var rush := Clock.drive(t)
	var settle := Clock.release(t)
	var lift := raise_card*(1.-settle)
	var wind := raise_card*(1.-rush)
	var recoil := smoothstep(.55,.61,t)*(1.-settle)
	var offset := axis*(maxf(path.length()-.78*height,path.length()*.45)*rush*(1.-settle)
			-height*(.30*wind+.18*recoil))
	var turn := axis.angle_to(Vector2.UP if axis.y<0 else Vector2.DOWN)
	_pose(table,offset,lift*(.38+.28*wind),turn*.72*lift,signf(axis.y)*(.34*wind-.21*rush*lift),
		1.+.14*lift+.17*wind)

func recoil(face: Control, table: TextureRect, key: String, axis: Vector2, height: float, t: float) -> void:
	_bind(face,table,key)
	var hit := smoothstep(.48,.507,t)*(1.-smoothstep(.565,.71,t))
	var rebound := smoothstep(.58,.73,t)*(1.-smoothstep(.73,.93,t))
	var bump := hit-.30*rebound
	var spin := (.105 if axis.x>=0 else -.105)*bump
	_pose(table,axis*height*.235*bump,.14*absf(bump),spin,-axis.y*.15*bump,1.-.065*bump)

func _pose(table: TextureRect, offset: Vector2, lift: float, turn: float, pitch: float, scale_by: float) -> void:
	if _model:
		var camera: Camera3D = table.camera
		var point := camera.unproject_position(_home.origin)+offset*camera.get_viewport().get_visible_rect().size/table.size
		var plane := Plane(Vector3.UP,_home.origin.y+lift)
		var end: Variant = plane.intersects_ray(camera.project_ray_origin(point),camera.project_ray_normal(point))
		if end is Vector3:
			var tilt := Basis(Vector3.UP,turn)*Basis(Vector3.RIGHT,pitch)
			_model.transform = Transform3D(tilt*_home.basis,end)
	else:
		_face.z_index = _order+1
		_face.position = _position+offset
		_face.scale = _scale*scale_by
		_face.rotation = _rotation-turn
