extends RefCounted

const LocalPrint := preload("res://generated/egogui/cards/local_print.gd")
const CODE := 90079999


static func run(flow: Node, zoom: CanvasLayer, thumbnail: Texture2D) -> void:
	var raw: Texture2D = zoom._original_art
	var initial: Texture2D = zoom._face.illustration()
	if not raw or not initial is LocalPrint or LocalPrint.original(initial)!=raw:
		flow._fail("external art did not load for framing")
		return
	await flow._press("AdjustArt")
	await flow._press("CropIn")
	if flow.failed: return
	var picker: Control = zoom._cropping._picker
	var before: Rect2 = picker.area
	var box: Rect2 = picker._box()
	var point := picker.get_global_transform_with_canvas()*(box.position+box.size*before.get_center())
	_pan(flow.get_tree().root,point,Vector2(7,0))
	await flow._settle()
	if picker.area.position.x<=before.position.x or picker.area.size!=before.size or (
			zoom._face.illustration().uv.origin!=picker.area.position or LocalPrint.saved(CODE).has_area()):
		flow._fail("framing drag did not update the private preview")
		return
	await flow._page("workshop","01e-cdb-window")
	await flow._press("CropCancel")
	if flow.failed: return
	if zoom._face.illustration()!=initial or LocalPrint.saved(CODE).has_area():
		flow._fail("cancelled framing altered the source")
		return
	await flow._press("AdjustArt")
	await flow._press("CropAll")
	await flow._press("CropSave")
	if flow.failed: return
	if zoom._cropping or LocalPrint.saved(CODE)!=LocalPrint.WHOLE or zoom._face.illustration()!=raw or (
			not _thumbnail_updated(flow,LocalPrint.original(thumbnail))):
		flow._fail("explicit whole image did not reach both the card and the thumbnail")
		return
	await flow._press("AdjustArt")
	await flow._press("CropAuto")
	await flow._press("CropSave")
	if flow.failed: return
	if zoom._cropping or LocalPrint.saved(CODE).has_area() or zoom._face.illustration()!=initial or (
			not _thumbnail_updated(flow,thumbnail) or zoom._original_art!=raw):
		flow._fail("restoring automatic framing lost the original image or thumbnail")
		return
	await flow._press("CloseCardZoom")
	if not flow.failed: print("WINDOW OK / drag preview, cancel, whole image, auto and visible thumbnail")


static func _thumbnail_updated(flow: Node, expected: Texture2D) -> bool:
	for face in flow.get_tree().get_nodes_in_group(LocalPrint.viewers(CODE)):
		if face.illustration()==expected: return true
	return false


static func _pan(root: Window, point: Vector2, delta: Vector2) -> void:
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = point
	root.push_input(touch,true)
	var drag := InputEventScreenDrag.new()
	drag.relative = delta
	drag.position = point+delta
	root.push_input(drag,true)
	var release := InputEventScreenTouch.new()
	release.position = point+delta
	root.push_input(release,true)
