extends Node3D
class_name DuelCameraRig
## DuelCameraRig — MDPro3 / Master Duel telephoto camera rig (70° pitch, 30° FOV, trauma shake, and dramatic 3D summon close-up zoom).

const CAMERA_3D_RES := preload("res://addons/phantom_camera/scripts/resources/camera_3d_resource.gd")
const TWEEN_RES := preload("res://addons/phantom_camera/scripts/resources/tween_resource.gd")
## 可操作区域含两侧倾斜牌堆及少量镜头震动余量。
const BOARD_HALF_WIDTH := 3.48

@export var overview_position: Vector3 = Vector3(0.0, 9.55, 3.62)
@export var overview_rotation_deg: Vector3 = Vector3(-70.0, 0.0, 0.0)
@export var duel_fov: float = 30.0
@export var trauma_decay: float = 1.9

@onready var camera: Camera3D = $MainCamera
@onready var overview_pcam: Node3D = $OverviewPCam
@onready var focus_pcam: Node3D = $SummonFocusPCam

var _overview_cam_res: Resource
var _focus_cam_res: Resource
var _shake_trauma: float = 0.0
var _shake_clock: float = 0.0
var _focus_timer: float = 0.0
var _focus_total: float = 0.0
var _focus_start_pos: Vector3 = Vector3.ZERO
var _focus_end_pos: Vector3 = Vector3.ZERO
var _focus_look_target: Vector3 = Vector3.ZERO
var _impact_fov_tween: Tween = null


func _ready() -> void:
	_overview_cam_res = CAMERA_3D_RES.new()
	_overview_cam_res.fov = duel_fov
	_focus_cam_res = CAMERA_3D_RES.new()
	_focus_cam_res.fov = 26.5

	var ov_tween := TWEEN_RES.new()
	ov_tween.duration = 0.34
	ov_tween.transition = TWEEN_RES.TransitionType.CUBIC
	ov_tween.ease = TWEEN_RES.EaseType.EASE_IN_OUT

	var fc_tween := TWEEN_RES.new()
	fc_tween.duration = 0.24
	fc_tween.transition = TWEEN_RES.TransitionType.CUBIC
	fc_tween.ease = TWEEN_RES.EaseType.EASE_OUT

	if overview_pcam.has_method("set_camera_3d_resource"):
		overview_pcam.call("set_camera_3d_resource", _overview_cam_res)
	if overview_pcam.has_method("set_tween_resource"):
		overview_pcam.call("set_tween_resource", ov_tween)
	if focus_pcam.has_method("set_camera_3d_resource"):
		focus_pcam.call("set_camera_3d_resource", _focus_cam_res)
	if focus_pcam.has_method("set_tween_resource"):
		focus_pcam.call("set_tween_resource", fc_tween)

	camera.fov = duel_fov
	overview_pcam.rotation_degrees = overview_rotation_deg
	get_viewport().size_changed.connect(_fit_overview)
	_fit_overview()
	_set_pcam_priority(overview_pcam, 10)
	_set_pcam_priority(focus_pcam, 0)


func _fit_overview() -> void:
	# 宽屏保持原构图。窄屏沿视线后退，保留原俯角与近景切换的视场角。
	var frame := get_viewport().get_visible_rect().size
	if frame.x <= 0.0 or frame.y <= 0.0:
		return
	var half_angle := deg_to_rad(duel_fov) * 0.5
	var required := BOARD_HALF_WIDTH * frame.y / (frame.x * tan(half_angle))
	var back := overview_pcam.basis.z.normalized()
	# 镜头最近端的牌堆比棋盘中心更靠近视点。
	var deck_depth := overview_position.dot(back) - 2.22 * absf(back.z)
	# 上下角的 LP 栏和底部手牌需要留出高度，尤其是右上角的额外卡组张数。
	var vertical_margin := overview_position.dot(back) * 0.105
	overview_pcam.position = overview_position + back * maxf(vertical_margin, required - deck_depth)


func _set_pcam_priority(pcam: Node3D, value: int) -> void:
	if pcam.has_method("get_priority") and int(pcam.call("get_priority")) == value:
		return
	if pcam.has_method("set_priority"):
		pcam.call("set_priority", value)


func _process(delta: float) -> void:
	if not is_visible_in_tree():
		return
	if _focus_timer > 0.0:
		_focus_timer -= delta
		# Smooth cinematic dolly drift while holding close-up on the summoned monster!
		if _focus_total > 0.05:
			var t := clampf(1.0 - (_focus_timer / _focus_total), 0.0, 1.0)
			var cur_pos := _focus_start_pos.lerp(_focus_end_pos, t)
			focus_pcam.look_at_from_position(cur_pos, _focus_look_target, Vector3.UP)
		if _focus_timer <= 0.0:
			_set_pcam_priority(focus_pcam, 0)

	if _shake_trauma > 0.001:
		_shake_clock += delta * 28.0
		_shake_trauma = maxf(0.0, _shake_trauma - delta * trauma_decay)
		var amt: float = _shake_trauma * _shake_trauma
		camera.h_offset = sin(_shake_clock * 1.7) * 0.16 * amt
		camera.v_offset = cos(_shake_clock * 2.3) * 0.11 * amt
	else:
		camera.h_offset = lerpf(camera.h_offset, 0.0, minf(1.0, delta * 12.0))
		camera.v_offset = lerpf(camera.v_offset, 0.0, minf(1.0, delta * 12.0))


func add_trauma(amount: float) -> void:
	_shake_trauma = clampf(_shake_trauma + amount, 0.0, 1.0)


func pulse_landing_impact(is_heavy: bool = false) -> void:
	## Authentic MDPro3 CameraManager.ShakeCamera(heavy) + tactile FOV bass-drop recoil on card board-slam impact!
	add_trauma(0.62 if is_heavy else 0.28)
	if _impact_fov_tween != null and _impact_fov_tween.is_valid():
		_impact_fov_tween.kill()
	var dip_fov := (duel_fov - 1.8) if is_heavy else (duel_fov - 0.7)
	var tw := create_tween()
	_impact_fov_tween = tw
	tw.tween_property(_overview_cam_res, "fov", dip_fov, 0.07).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(_overview_cam_res, "fov", duel_fov, 0.24).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)


func is_closeup_active() -> bool:
	return _focus_timer > 0.0


func play_summon_closeup(world_target: Vector3, is_heavy: bool = false, duration: float = 0.96) -> void:
	## Dramatic Master Duel 3D close-up swoop framing the emerging monster card, towering upright 3D relief, and magic circle!
	## Aim slightly lower/forward (+Z) so the monster card + upright 3D relief frame cleanly in the upper-center ABOVE the lower-third nameplate!
	var cam_h := 2.02 if is_heavy else 2.52
	var cam_z := 3.12 if is_heavy else 3.30
	var side_arc := clampf(-world_target.x * 0.14, -0.42, 0.42)
	if absf(side_arc) < 0.12:
		side_arc = 0.22 if is_heavy else 0.14

	_focus_cam_res.fov = 26.0 if is_heavy else 28.0
	_focus_look_target = world_target + Vector3(0.0, 0.34 if is_heavy else 0.28, 0.16)
	_focus_start_pos = world_target + Vector3(side_arc, cam_h, cam_z)
	# Subtle slow dolly-in & slight heroic arc drift during the hero hold beat
	_focus_end_pos = world_target + Vector3(side_arc * 0.45, cam_h - 0.14, cam_z - 0.28)
	focus_pcam.look_at_from_position(_focus_start_pos, _focus_look_target, Vector3.UP)
	_set_pcam_priority(focus_pcam, 25)
	_focus_total = clampf(duration, 0.50, 1.80)
	_focus_timer = _focus_total


func pulse_summon_focus(world_target: Vector3, duration: float = 0.85) -> void:
	play_summon_closeup(world_target, true, duration)
