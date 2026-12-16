extends RefCounted

## 差分与底图共用画布，直接交给 GPU 合成，避免每句回读或复制整张立绘。
const Layer := preload("face_layer.gdshader")

static func show_on(target: TextureRect, image: Texture2D, body: Texture2D = null) -> void:
	target.texture = image
	target.material = null
	if not body: return
	if not image or image.get_size() != body.get_size():
		target.texture = body
		return
	var material := ShaderMaterial.new()
	material.shader = Layer
	material.set_shader_parameter("body",body)
	target.material = material
