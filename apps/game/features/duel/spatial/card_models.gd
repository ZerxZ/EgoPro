extends Node3D
## 每个公开正面有一张按需刷新的纹理。里侧牌直接用卡套，永不生成正面。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const DIM := Vector2i(160,224)
var _pieces := {}
var _states := {}
var _opponents := {}

func piece(key: String) -> Node3D:
	return _pieces.get(key)

func present(centers: Dictionary, cards: Dictionary, owners: Dictionary, pending: Dictionary, sleeve: Texture2D) -> void:
	for key: String in _pieces.keys():
		var cell: Dictionary = cards.get(key,{})
		# 共用额外区的左右格不指明控制者，箭头方向随实际持有方切换。
		if not cell or pending.has(key) or _opponents[key]!=(owners[key]=="B") or \
				_states[key].hidden!=cell.hidden or _states[key].defending!=cell.defending or _states[key].card!=cell.card:
			_pieces[key].hide()
			_pieces[key].queue_free()
			_pieces.erase(key)
			_states.erase(key)
			_opponents.erase(key)
	for key: String in cards:
		if not centers.has(key) or pending.has(key) or _pieces.has(key): continue
		var cell: Dictionary = cards[key]
		var monster := key.contains("MonsterZone") or key.begins_with("EM:")
		var pivot := Node3D.new()
		add_child(pivot)
		pivot.position = centers[key]
		if monster and not cell.hidden: pivot.position.z -= .105
		if cell.defending: pivot.rotation.y = -PI*.5
		_opponents[key] = owners[key]=="B"
		var face := sleeve if cell.hidden else _render(pivot,cell.card,_opponents[key])
		var width := .80 if monster else .87
		var card := Sprite3D.new()
		card.texture = face
		card.pixel_size = width/face.get_width()
		card.rotation.x = -PI*.5
		card.position.y = .046
		card.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR
		card.alpha_cut = SpriteBase3D.ALPHA_CUT_DISCARD
		pivot.add_child(card)
		# 侧边厚度与接触阴影同样跟随表示形式旋转。
		var depth := card.pixel_size*face.get_height()
		_slab(pivot,width,depth,.038,Color("dfbd83"),Vector3(0,.022,0))
		_slab(pivot,width+.045,depth+.045,.003,Color("031324"),Vector3(.026,.005,.03))
		_pieces[key] = pivot
		_states[key] = cell

func _slab(parent: Node3D, width: float, depth: float, high: float, color: Color, at: Vector3) -> void:
	var slab := MeshInstance3D.new()
	var shape := BoxMesh.new()
	shape.size = Vector3(width,high,depth)
	var surface := StandardMaterial3D.new()
	surface.albedo_color = color
	surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	shape.material = surface
	slab.mesh = shape
	parent.add_child(slab)
	slab.position = at

func _render(parent: Node3D, source: Dictionary, opposite: bool) -> Texture2D:
	var view := SubViewport.new()
	view.disable_3d = true
	view.transparent_bg = true
	view.gui_disable_input = true
	view.size = DIM
	view.render_target_update_mode = SubViewport.UPDATE_ONCE
	parent.add_child(view)
	var face := Face.new()
	face.on_board = true
	face.size = DIM
	view.add_child(face)
	face.illustration_loaded.connect(func(_art): view.render_target_update_mode = SubViewport.UPDATE_ONCE)
	var card := source.duplicate()
	card["opponent"] = opposite
	face.setup(card,true)
	return view.get_texture()
