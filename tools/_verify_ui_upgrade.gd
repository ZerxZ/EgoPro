extends Node

const OUT_DIR := "C:/Users/non78/.t3/userdata/providers/antigravity/7be9b928ae8cba283f02640839db79b9ad29c4740201527659e873129d9e1991/antigravity-acp/brain/439e6bab-9bbd-4613-af51-be68c0518ff8/"
const RPG_SCENE := preload("res://frontend/rpg/era_rpg_stage.tscn")

func _ready() -> void:
	call_deferred("_run")

func _wait_frames(n: int = 8) -> void:
	for _i in range(n):
		await get_tree().process_frame

func _snap(filename: String) -> void:
	await RenderingServer.frame_post_draw
	var img: Image = get_viewport().get_texture().get_image()
	if img != null:
		var path := OUT_DIR + filename
		var err := img.save_png(path)
		print("[VERIFY] Saved ", filename, " err=", err, " size=", img.get_size())

func _run() -> void:
	await _wait_frames(8)

	var rpg_inst: Node = RPG_SCENE.instantiate()
	add_child(rpg_inst)
	await _wait_frames(14)

	var host: Control = rpg_inst.get_node_or_null("ExplorationEgoUiHost")
	if host != null:
		# All 10 args required for Godot C# dynamic call():
		# (showTransit, showSaveModal, actionTabIdx, travelDistrictId, showCharDossier, showPlayerSheet, previewCityId, atlasMode, interactionMode, vnPreviewMode)
		host.call("set_preview_overlay_for_test", false, false, 0, "", false, true, "", false, 0, 0)
		await _wait_frames(10)
		await _snap("verify_player_sheet_portrait.png")

		host.call("set_preview_overlay_for_test", false, true, 0, "", false, false, "", false, 0, 0)
		await _wait_frames(10)
		await _snap("verify_exploration_two_tier_save.png")

	print("[VERIFY] FINAL 2 SCREENSHOTS COMPLETED")
	get_tree().quit(0)
