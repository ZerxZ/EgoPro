extends Control
## 处理时只展开已经确认的环。发动无效、效果无效指向受影响者，金色标记保留处理者。
signal inspect(card: Dictionary)

const UI := preload("chrome.gd")
const Tile := preload("chain_tile.gd")
const CutIn := preload("effect_cut_in.gd")
const Ribbon := preload("chain_ribbon.gdshader")
const GAP := 178.0
const CANVAS := Vector2(960,464)

var _light := ShaderMaterial.new()
var _stage := Control.new()
var _row := Control.new()
var _head := UI.Style.label("",36,UI.GOLD)
var _detail := UI.Style.label("",24,Color.WHITE)
var _title := UI.Style.label("",20,UI.LIGHT)

func _ready() -> void:
	hide()
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var glow := ColorRect.new()
	glow.mouse_filter = MOUSE_FILTER_IGNORE
	_light.shader = Ribbon
	glow.material = _light
	add_child(glow)
	glow.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_stage)
	_stage.mouse_filter = MOUSE_FILTER_IGNORE
	_stage.size = CANVAS
	_stage.add_child(_row)
	_row.mouse_filter = MOUSE_FILTER_IGNORE
	for label in [_head,_detail,_title]:
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		label.clip_text = true
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.add_theme_font_override("font",get_tree().root.get_meta("card_heading" if label==_head else "card_emphasis"))
		_stage.add_child(label)
	_head.size = Vector2(CANVAS.x,66)
	_head.position.y = 5
	_title.size = Vector2(CANVAS.x,35)
	_title.position.y = 351
	_detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_detail.max_lines_visible = 2
	_detail.size = Vector2(CANVAS.x-52,71)
	_detail.position = Vector2(26,385)
	resized.connect(_fit)

func _fit() -> void:
	var wide := size.x>=size.y
	var unit := minf(1.0,(size.x-(605. if wide else 44.))/CANVAS.x)
	unit = clampf(unit,.56,size.y/805.)
	_stage.scale = Vector2.ONE*unit
	_stage.position = (size-CANVAS*unit)*.5
	_light.set_shader_parameter("extent",size)
	_light.set_shader_parameter("span",unit)

func begin(cue: Dictionary, links: Dictionary, words: Dictionary) -> bool:
	if not links.has(cue.link): return false
	var tone := Tile.tone(cue.kind)
	var index := 0
	var from_x := 0.0
	var to_x := 0.0
	var caption: String = words["duel.cue.link"].format({"n":cue.link})
	var from_link: bool = cue.resolving!=cue.link and links.has(cue.resolving)
	if from_link:
		caption = words["duel.cue.link"].format({"n":cue.resolving})+"  →  "+caption
	for n in links:
		var tile := Tile.new()
		_row.add_child(tile)
		var offset := index-(links.size()-1)*.5
		tile.setup(n,links[n],cue,words,offset)
		tile.position = (CANVAS-tile.size)*.5+Vector2.RIGHT*GAP*offset
		tile.pressed.connect(inspect.emit.bind(links[n].card))
		if n==cue.link: to_x = offset*GAP
		if n==cue.resolving: from_x = offset*GAP
		index += 1
	_light.set_shader_parameter("origin",from_x if from_link else to_x+GAP)
	_light.set_shader_parameter("focus",to_x)
	_light.set_shader_parameter("tint",tone)
	_light.set_shader_parameter("half_chain",(links.size()-1)*GAP*.5)
	_head.text = caption+"    ·    "+words["duel.cue."+cue.kind]
	_head.add_theme_color_override("font_color",tone)
	var side: String = words["duel.you" if cue.side=="A" else "duel.enemy"]
	_title.text = side+"    /    "+cue.card.name
	_title.add_theme_color_override("font_color",UI.LIGHT if cue.side=="A" else UI.PINK)
	_detail.text = CutIn.effect_text(cue.card,cue)
	var blocked: bool = cue.kind in ["negated","disabled"]
	if blocked:
		var effect: String = words["duel.choice_pendulum"] if cue.pendulum else words["duel.choice_effect"].format({"n":cue.index+1})
		_title.text += "    /    "+effect
		if _detail.text: _detail.text = words["duel.cue.prevented"].format({"effect":_detail.text})
	_detail.add_theme_color_override("font_color",tone.lightened(.38) if blocked else Color.WHITE)
	_fit()
	show()
	sample(0.)
	return true

func sample(t: float) -> void:
	var enter := smoothstep(.0,.13,t)
	modulate.a = enter*(1.-smoothstep(.88,1.,t))
	_light.set_shader_parameter("t",t)
	_row.position.y = 18.*(1.-enter)
	for tile in _row.get_children(): tile.sample(t)

func finish() -> void:
	hide()
	UI.empty(_row)
