extends Node3D
class_name DuelCameraRig
## DuelCameraRig — MDPro3 / Master Duel exact telephoto camera rig (70° pitch, 30° FOV, trauma shake & gentle summon focus).

const CAMERA_3D_RES := preload("res://addons/phantom_camera/scripts/resources/camera_3d_resource.gd")

@export var overview_position: Vector3 = Vector3(0.0, 11.2, 4.45)
@export var overview_rotation_deg: Vector3 = Vector3(-69.0, 0.0, 0.0)
@export var duel_fov: float = 30.0
@export var trauma_decay: float = 1.9

@onready var camera: Camera3D = $MainCamera
@onready var overview_pcam: Node3D = $OverviewPCam
@onready var focus_pcam: Node3D = $SummonFocusPCam

var _shake_trauma: float = 0.0
var _shake_clock: float = 0.0
var _focus_timer: float = 0.0


func _ready() -> void:
	var cam_res := CAMERA_3D_RES.new()
	cam_res.fov = duel_fov
	if overview_pcam.has_method("set_camera_3d_resource"):
		overview_pcam.call("set_camera_3d_resource", cam_res)
	if focus_pcam.has_method("set_camera_3d_resource"):
		focus_pcam.call("set_camera_3d_resource", cam_res)
	camera.fov = duel_fov
	overview_pcam.position = overview_position
	overview_pcam.rotation_degrees = overview_rotation_deg
	_set_pcam_priority(overview_pcam, 10)
	_set_pcam_priority(focus_pcam, 0)


func _set_pcam_priority(pcam: Node3D, value: int) -> void:
	if pcam.has_method("get_priority") and int(pcam.call("get_priority")) == value:
		return
	if pcam.has_method("set_priority"):
		pcam.call("set_priority", value)


func _process(delta: float) -> void:
	if _focus_timer > 0.0:
		_focus_timer -= delta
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


func pulse_summon_focus(world_target: Vector3, duration: float = 0.45) -> void:
	# Subtle Master Duel style zoom-in towards summoned monster without jarring steep jump
	var target_pos := overview_position.lerp(world_target + Vector3(0.0, 6.4, 2.55), 0.32)
	focus_pcam.position = target_pos
	focus_pcam.look_at_from_position(target_pos, world_target.lerp(Vector3(0.0, 0.0, 0.25), 0.55), Vector3.UP)
	_set_pcam_priority(focus_pcam, 20)
	_focus_timer = maxf(0.25, duration)
