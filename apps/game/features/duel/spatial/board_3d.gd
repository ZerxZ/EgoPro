extends TextureRect
## 仅在镜头真正移动时重投影。相机不持有房间、询问或卡片选择状态。
signal reprojected

const Plan := preload("table_plan.gd")
var plan := Plan.new()
var _grid: RefCounted
var _last: Transform3D
var _entered := false
var _rest_fov: float
@onready var camera: Camera3D = $View/Camera

func _ready() -> void:
	texture = $View.get_texture()
	process_priority = 50
	$View/Surface.build(plan.centers)
	var steady := _pose(28,16.2,.40)
	var still: bool = get_tree().root.get_meta("reduce_motion",false)
	$View/Play.transform = steady
	$View/Establish.transform = steady if still else _pose(14,19.5,.20)
	camera.transform = $View/Establish.transform
	visibility_changed.connect(_refresh_view)
	_refresh_view()

func _refresh_view() -> void:
	# 切回 3D 的第一帧还没有上一帧的纹理使用记录，强制更新一次再交还可见性裁剪。
	if not is_visible_in_tree(): return
	$View.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	if not RenderingServer.frame_post_draw.is_connected(_resume_culling):
		RenderingServer.frame_post_draw.connect(_resume_culling,CONNECT_ONE_SHOT)

func _resume_culling() -> void:
	if is_inside_tree(): $View.render_target_update_mode = SubViewport.UPDATE_WHEN_VISIBLE

func _pose(tilt: float, distance: float, focus: float) -> Transform3D:
	var axes := Basis(Vector3.RIGHT,deg_to_rad(tilt-90))
	return Transform3D(axes,axes.z*distance+Vector3(0,0,focus))

func fit(dim: Vector2, grid: RefCounted) -> void:
	_grid = grid
	size = dim
	var scale_to_screen := clampf(get_screen_transform().get_scale().x,.75,1.45)
	var pixels := Vector2i((dim*scale_to_screen).round())
	if $View.size!=pixels:
		$View.size = pixels
		_refresh_view()
	plan.frame(camera,float($View.size.x)/$View.size.y,$View/Play.transform)
	_rest_fov = camera.fov
	_update_grid()

# Phantom Camera 管机位与入场，交锋只调镜头视场和偏移。场格、触点和粒子仍走同一投影。
func battle_frame(zoom: float, pan: Vector2, target: String) -> void:
	if not target:
		camera.fov = _rest_fov
		camera.h_offset = 0.
		camera.v_offset = 0.
	else:
		var tangent := tan(deg_to_rad(_rest_fov*.5))/zoom
		var depth := -camera.to_local(plan.centers[target]).z
		var units := 2.*depth*tangent/size.y
		camera.fov = rad_to_deg(2.*atan(tangent))
		camera.h_offset = -pan.x*units
		camera.v_offset = pan.y*units
	_update_grid()

func _update_grid() -> void:
	_last = camera.global_transform
	plan.project(camera,size,_grid)

func _process(_delta: float) -> void:
	if not is_visible_in_tree() or not _grid: return
	if not _entered:
		_entered = true
		$View/Play.priority = 20
	if camera.global_transform != _last:
		_update_grid()
		reprojected.emit()

func piece(key: String) -> Node3D:
	return $View/Cards.piece(key)

func present(cards: Dictionary, owners: Dictionary, pending: Dictionary, counts: Dictionary, sleeve: Texture2D) -> void:
	$View/Piles.present(plan.centers,counts,sleeve)
	$View/Cards.present(plan.centers,cards,owners,pending,sleeve)
