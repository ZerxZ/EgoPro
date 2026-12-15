extends Control
## 冲击、轨迹、离场卡片只依赖当前公开事件和可见场格。与父级共用可暂停的进度。
const Grid := preload("geometry.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const MODES := {"target":0,"destroy":1,"depart":2,"attack":3,"damage":4,"cost":4,"recover":4,"activate":5,"strike":7}
const RELEASE := .40

var _field: Control
var _score: Control
var _shade := ColorRect.new()
var _light := ShaderMaterial.new()
var _wave: ColorRect
var _damage := preload("damage_burst.gd").new()
var _bands := preload("final_bands.gd").new()
var _direct := Label.new()
var _flight: Control
var _origin_key := ""
var _marks: Array[ColorRect] = []
var _vacated: Array[String] = []

func setup(field: Control, score: Control, words: Dictionary) -> void:
	_field = field
	_score = score
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE
	_light.shader = preload("impact.gdshader")
	_shade.material = _light
	_shade.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_shade)
	add_child(_damage)
	add_child(_direct)
	var heading: FontVariation = get_tree().root.get_meta("card_heading").duplicate()
	heading.variation_transform = Transform2D(Vector2.RIGHT,Vector2(-.20,1),Vector2.ZERO)
	heading.spacing_glyph = 7
	_direct.add_theme_font_override("font",heading)
	_direct.add_theme_font_size_override("font_size",52)
	_direct.add_theme_color_override("font_color",Color.WHITE)
	_direct.add_theme_constant_override("outline_size",9)
	_direct.add_theme_color_override("font_outline_color",Color("06162f"))
	_direct.mouse_filter = MOUSE_FILTER_IGNORE
	_direct.text = words["duel.cue.direct"]
	add_child(_bands)
	_bands.setup(words["duel.cue.final_blow"],heading)
	_bands.hide()
	_direct.reset_size()
	_direct.hide()
	_shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	hide()

func begin(cue: Dictionary, tint: Color, link := {}) -> void:
	if not MODES.has(cue.kind): return
	_origin_key = link.get("origin","") if not link.get("void","") and not link.get("done",false) else ""
	_light.set_shader_parameter("tint",tint)
	_light.set_shader_parameter("mode",MODES[cue.kind])
	if cue.kind=="damage":
		var depleted: bool = cue.get("depleted",false)
		_damage.begin(cue.amount,depleted)
		if depleted: _begin_wave()
	_direct.visible = cue.kind=="attack" and cue.target_slot<0
	if cue.kind in ["attack","strike"]: _light.set_shader_parameter("direct",cue.target_slot<0)
	elif cue.amount: _light.set_shader_parameter("healing",cue.kind=="recover")
	var leaving: bool = cue.kind in ["depart","destroy"]
	if leaving and _origin_key:
		_afterglow(link.get("departed",{}),Grid.key(cue.side,cue.zone,cue.slot))
	# 场上魔法发动和取对象可能在同批收件。上个盘面尚无它时，用已确认的来源缩影标出起点。
	var echo: bool = cue.kind=="target" and cell(_origin_key).has_area() and not _field.has_card(_origin_key)
	if echo or (leaving and cue.destination and cue.destination_side in ["A","B"]):
		var card: Dictionary = link.card if echo else cue.card
		if card.get("id",0)>0 and card.has("name") and not card.get("hidden",false):
			var face := Face.new()
			face.thumbnail_caption = false
			face.setup(card,true)
			_flight = face
		else:
			var back := TextureRect.new()
			back.texture = _field.sleeve
			back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			_flight = back
		add_child(_flight)
		_flight.size = Vector2(100,140)
		_flight.pivot_offset = _flight.size*.5
		_flight.mouse_filter = MOUSE_FILTER_IGNORE
		_flight.hide()
	show()

func _begin_wave() -> void:
	if not _wave:
		_wave = ColorRect.new()
		_wave.mouse_filter = MOUSE_FILTER_IGNORE
		var ink := ShaderMaterial.new()
		ink.shader = preload("depletion.gdshader")
		_wave.material = ink
		add_child(_wave)
		move_child(_wave,0)
		_wave.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_wave.show()

func _afterglow(departed: Dictionary, current: String) -> void:
	# 每格一小片，不对整屏重复绘制。新卡占据旧位置时，不能把它标成离场。
	for key: String in departed:
		if key==current or _field.has_card(key): continue
		var i := _vacated.size()
		if i==_marks.size():
			var mark := ColorRect.new()
			mark.mouse_filter = MOUSE_FILTER_IGNORE
			var ink := ShaderMaterial.new()
			ink.shader = _light.shader
			ink.set_shader_parameter("mode",6)
			mark.material = ink
			add_child(mark)
			_marks.append(mark)
		_marks[i].material.set_shader_parameter("tint",departed[key])
		_vacated.append(key)

func _sample_marks(t: float) -> void:
	for i in _vacated.size():
		var area := cell(_vacated[i])
		var mark := _marks[i]
		mark.visible = area.has_area()
		mark.size = Vector2.ONE*area.size.y*1.35
		mark.position = area.get_center()-mark.size*.5
		mark.material.set_shader_parameter("t",t+float(_vacated.size()-1-i))

func _life(side: String) -> Vector2:
	if _score.has_method("life_focus"): return _score.life_focus(side)
	return size*Vector2(.5,.91 if side=="A" else .09)

func _edge(side: String) -> Vector2:
	# 以中央后场的投影为准，直攻沿牌桌中路冲出，不斜飞至 LP 窗口。
	var back := cell(Grid.key(side,"SpellZone",2))
	if back.has_area(): return back.get_center()+Vector2(0,back.size.y*(.23 if side=="A" else -.23))
	return size*Vector2(.5,.89 if side=="A" else .11)

func cell(key: String) -> Rect2:
	var area: Rect2 = _field.grid.rects.get(key,Rect2())
	area.position += _field.position
	return area

func sample(cue: Dictionary, area: Rect2, t: float) -> void:
	var source := area.get_center()
	var dest := source
	var unit := maxf(1.,area.size.y)
	_shade.visible = area.has_area() or cue.amount>0
	if not _shade.visible:
		if _flight: _flight.hide()
		for mark in _marks: mark.hide()
		return
	if cue.kind=="activate":
		t = minf(1.,t/.265)
		_shade.visible = t<1.
		if not _shade.visible: return
	elif cue.kind=="target":
		var caster := cell(_origin_key)
		if caster.has_area(): dest = caster.get_center()
		if _flight:
			_flight.visible = caster.has_area() and source!=dest
			_flight.position = dest-_flight.pivot_offset
			_flight.scale = Vector2.ONE*caster.size.y*.82/_flight.size.y
			_flight.modulate.a = .88*smoothstep(0.,.12,t)*(1.-smoothstep(.72,.96,t))
	elif cue.kind in ["attack","strike"]:
		var other: String = cue.destination_side
		if other not in ["A","B"]: other = "B" if cue.side=="A" else "A"
		if cue.target_slot<0: dest = _edge(other)
		else:
			var target := cell(Grid.key(other,"MonsterZone",cue.target_slot))
			if not target.has_area():
				_shade.hide()
				return
			dest = target.get_center()
		if _direct.visible:
			var sweep := smoothstep(.66,1.,t)-(1.-smoothstep(.0,.30,t))
			var band := _field.get_rect().get_center()
			band.y += _field.size.y*(.284 if cue.side=="A" else -.284)
			_direct.position = band-_direct.size*.5+Vector2(sweep*_field.size.x*.37,0)
			_direct.modulate.a = (1.-absf(sweep))*.98
			_light.set_shader_parameter("caster",band)
		if cue.kind=="strike":
			var closing: bool = cue.get("final_blow",false)
			if closing:
				_bands.sample(_field.get_rect(),t)
				_light.set_shader_parameter("alarm",preload("strike_clock.gd").alert(t))
			_light.set_shader_parameter("closing",closing)
			_light.set_shader_parameter("drive",preload("strike_clock.gd").drive(t))
			_light.set_shader_parameter("court_y",Vector2(_field.position.y,_field.get_rect().end.y))
			_field.strike(Grid.key(cue.side,cue.zone,cue.slot),cue,dest-source,t)
	elif cue.amount:
		source = _life(cue.side)
		if _damage.visible:
			var edge := _edge(cue.side)
			if _wave and _wave.visible:
				var wave := _wave.material as ShaderMaterial
				wave.set_shader_parameter("t",t)
				wave.set_shader_parameter("impact",edge)
				wave.set_shader_parameter("extent",size)
				wave.set_shader_parameter("field",_field.size)
				wave.set_shader_parameter("gauge",source)
			_damage.sample(edge,source,t)
			t = clampf((t-.40)/.6,0.,1.)
		# 只关联已经确认的发动格，不从上一条攻击或未确认的费用倒推来源。
		var caster := cell(_origin_key)
		_light.set_shader_parameter("caster",caster.get_center() if caster.has_area() else source)
		unit = clampf(size.y*.14,92.,142.)
	elif cue.kind in ["destroy","depart"]:
		_sample_marks(t)
		var caster := cell(_origin_key)
		_light.set_shader_parameter("caster",caster.get_center() if caster.has_area() else source)
		if _flight:
			var owner: String = cue.destination_side
			var pile := cell(Grid.key(owner,cue.destination,0))
			if pile.has_area(): dest = pile.get_center()
			elif cue.destination=="Hand": dest = size*Vector2(.5,.91 if owner=="A" else .09)
			_travel(source,dest,unit,t,cue.kind=="destroy")
	_light.set_shader_parameter("origin",source)
	_light.set_shader_parameter("destination",dest)
	_light.set_shader_parameter("extent",size)
	_light.set_shader_parameter("unit",unit)
	_light.set_shader_parameter("t",t)

func _travel(start: Vector2, end: Vector2, unit: float, t: float, broken: bool) -> void:
	_flight.visible = t>=RELEASE and start!=end
	# 轨迹及卡片共用弧高和进度。垂直回手时向场内弯，避开侧栏。
	var path := end-start
	var bend := path.orthogonal().normalized()*minf(.50*unit,path.length()*.16)
	if bend.dot(size*.5-start)<0.: bend = -bend
	var travel := smoothstep(RELEASE,.91,t)
	_light.set_shader_parameter("route",Vector3(bend.x,bend.y,travel))
	if not _flight.visible: return
	var height := lerpf(.65 if broken else .9,.2,travel)*unit
	_flight.position = start.lerp(end,travel)+bend*(4.*travel*(1.-travel))-_flight.pivot_offset
	_flight.scale = Vector2.ONE*height/_flight.size.y
	_flight.rotation = signf(end.x-start.x)*.34*sin(PI*travel)
	var glow := 1.+(1.2 if broken else .56)*(1.-travel)
	_flight.modulate = Color(glow,glow,glow,(.58 if broken else 1.)*(1.-smoothstep(.77,.94,t)))

func finish() -> void:
	if is_instance_valid(_field): _field.settle_attack()
	_bands.hide()
	_damage.hide()
	if _wave: _wave.hide()
	for mark in _marks: mark.hide()
	_vacated.clear()
	if _flight:
		_flight.hide()
		_flight.queue_free()
		_flight = null
	hide()
