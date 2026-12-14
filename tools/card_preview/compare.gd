extends SceneTree
## 本地画稿留在原路径，试排使用运行时纹理。只将卡面组合截图写入构建目录。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Fonts := preload("res://bootstrap/typefaces.gd")
const Atlas := preload("res://generated/egogui/cards/badge_atlas.gd")
const STYLES := [Face.FRAMED, Face.FULL, Face.FULL_RULES]
const CAPTIONS := ["卡框版","全身图版","全身图带效果版"]
var wall := ColorRect.new()
var output: String
var cards := []
var finished := true

func _initialize() -> void:
	call_deferred("_start")

func _start() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or not OS.has_environment("EGOPRO_LOCAL_PREVIEW"):
		quit(2)
		return
	output = args[0]
	Atlas.install(root)
	wall.color = Color("081422")
	wall.theme = Theme.new()
	wall.theme.default_font = Fonts.install(root,ThemeDB.fallback_font)
	root.add_child(wall)
	wall.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for data: Dictionary in JSON.parse_string(OS.get_environment("EGOPRO_LOCAL_PREVIEW")):
		var picture := Image.load_from_file(data.source)
		if not picture or picture.is_empty():
			quit(3)
			return
		data.texture = ImageTexture.create_from_image(picture)
		for key in ["id","level","attribute","atk","def","link_markers","left_scale","right_scale","pendulum_index"]:
			data[key] = int(data[key])
		data.printed = PackedStringArray(data.printed)
		cards.append(data)
	for data in cards:
		for i in 3: _place(data,i,i)
		await _capture(str(data.id))
		if data.source_text.length()>80:
			await _detail(data)
	if cards.size() == 3:
		for j in 3:
			for i in 3: _place(cards[i],i,j)
			await _capture(args[1]+"_"+STYLES[j])
	quit(0 if finished else 4)

func _place(data: Dictionary, slot: int, style: int) -> void:
	var x := 30 + 520*slot
	var caption := Label.new()
	caption.add_theme_font_size_override("font_size",24)
	caption.add_theme_color_override("font_color",Color("abd9f3"))
	caption.position = Vector2(x,34)
	caption.text = CAPTIONS[style]
	wall.add_child(caption)
	var face := Face.new()
	face.name = "Card"+str(slot)
	face.style_override = STYLES[style]
	face.position = Vector2(x,93)
	face.size = Vector2(500,700)
	wall.add_child(face)
	face.setup(data,false,data.texture)
	var foot := Label.new()
	foot.add_theme_font_size_override("font_size",19)
	foot.add_theme_color_override("font_color",Color("87a3be"))
	foot.position = Vector2(x,815)
	foot.text = "MDPro3   /   本机只读试排     ·     %08d" % data.id
	wall.add_child(foot)

func _detail(data: Dictionary) -> void:
	_place(data,0,2)
	var file := str(data.id)+"_detail"
	var article := Label.new()
	article.add_theme_font_override("font",root.get_meta("card_print"))
	article.add_theme_color_override("font_color",Color("e2f1ff"))
	article.add_theme_constant_override("line_spacing",10)
	article.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	article.position = Vector2(585,100)
	article.size = Vector2(940,690)
	article.text = data.source_text
	wall.add_child(article)
	for pixels in range(28,15,-1):
		article.add_theme_font_size_override("font_size",pixels)
		if article.get_line_count()*(article.get_line_height()+10)<=700: break
	await _capture(file)

func _capture(key: String) -> void:
	for i in 5: await process_frame
	await RenderingServer.frame_post_draw
	var err := root.get_texture().get_image().save_png(output.path_join(key+".png"))
	if err != OK: finished = false
	print("PREVIEW ",key," ",error_string(err))
	for entry in wall.get_children():
		entry.queue_free()
	await process_frame
