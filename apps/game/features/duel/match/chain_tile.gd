extends Button
## 一个已确认的连锁环。卡片可反复出现，焦点和标记跟随环号。
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Seal := preload("chain_seal.gdshader")
const RED := Color("ff626d")
const VIOLET := Color("cda0ff")

var _mount := Panel.new()
var _face := Face.new()
var _stamp: ColorRect
var _token := UI.Style.label("",34,Color.WHITE)
var _focus := false
var _new_seal := false
var _rest := 0.0

static func tone(kind: String) -> Color:
	if kind=="negated": return RED
	if kind=="disabled": return VIOLET
	return UI.GOLD

func setup(n: int, source: Dictionary, cue: Dictionary, words: Dictionary, offset: float) -> void:
	name = "ChainCard"+str(n)
	size = Vector2(130,182)
	flat = true
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var empty := StyleBoxEmpty.new()
	for state in ["normal","pressed","hover","hover_pressed"]:
		add_theme_stylebox_override(state,empty)
	var ring := UI.Style.panel(Color.TRANSPARENT,8)
	ring.set_border_width_all(2)
	ring.border_color = Color.WHITE
	ring.set_expand_margin_all(9)
	add_theme_stylebox_override("focus",ring)
	var stopped: bool = not source.void.is_empty()
	_focus = n==cue.link or n==cue.resolving
	_new_seal = stopped and n==cue.link
	_rest = offset*.035
	var tint := UI.PINK if source.side=="B" else UI.LIGHT
	if stopped: tint = tone(source.void)
	elif _focus: tint = UI.GOLD
	elif source.done: tint = Color("7d96b2")
	_mount.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_mount.size = size
	_mount.pivot_offset = size*.5
	var frame := UI.Style.panel(UI.INK,7)
	frame.border_color = tint
	frame.set_border_width_all(2)
	frame.set_expand_margin_all(3)
	frame.shadow_color = Color(tint,.68 if _focus else .19)
	frame.shadow_size = 24 if _focus else 11
	_mount.add_theme_stylebox_override("panel",frame)
	add_child(_mount)
	_mount.add_child(_face)
	_face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_face.style_override = Face.showcase_style(get_tree().root)
	_face.thumbnail_caption = false
	_face.setup(source.card,true)
	_face.modulate = Color("727285") if stopped or source.done else Color.WHITE
	if stopped:
		_stamp = ColorRect.new()
		_stamp.size = Vector2(152,152)
		_stamp.position = (size-_stamp.size)*.5
		var shader := ShaderMaterial.new()
		shader.shader = Seal
		shader.set_shader_parameter("tint",tint)
		shader.set_shader_parameter("broken",source.void=="negated")
		_stamp.material = shader
		_mount.add_child(_stamp)
	var effect: String = words["duel.cue.link"].format({"n":n})
	if source.pendulum: effect = words["duel.choice_pendulum"]
	elif source.card.has("recorded_effect"):
		effect = words["duel.choice_effect"].format({"n":source.card.recorded_effect+1})
	var mark: String = words["duel.cue."+source.void] if stopped else effect
	var flag := UI.Style.label(mark,16,UI.INK)
	var heading: Font = get_tree().root.get_meta("card_heading")
	flag.add_theme_font_override("font",heading)
	flag.add_theme_stylebox_override("normal",UI.Style.panel(tint,3))
	flag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	flag.size = Vector2(96,28)
	flag.position = Vector2(17,-12)
	_mount.add_child(flag)
	var badge := UI.Style.panel(Color("061324"),34)
	badge.set_border_width_all(3)
	badge.border_color = tint
	badge.shadow_color = Color(tint,.60 if _focus else .28)
	badge.shadow_size = 8
	_token.add_theme_stylebox_override("normal",badge)
	_token.add_theme_color_override("font_color",tint)
	_token.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	_token.add_theme_font_size_override("font_size",26 if n>9 else 34)
	_token.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_token.text = str(n)
	_token.size = Vector2(64,64)
	_token.position = Vector2(33,137)
	_token.pivot_offset = _token.size*.5
	add_child(_token)
	if source.done:
		var tick := UI.Style.label("✓",22,UI.GOLD)
		tick.position = Vector2(85,163)
		tick.add_theme_constant_override("outline_size",6)
		tick.add_theme_color_override("font_outline_color",UI.INK)
		add_child(tick)
	tooltip_text = source.card.name+"  "+effect
	accessibility_name = words["duel.cue.link"].format({"n":n})+"  "+tooltip_text
	if stopped: accessibility_name += "  "+mark

func sample(t: float, reveal: float) -> void:
	# 处理环先抬起，光脉冲抵达被无效的环时才压下封印。按钮命中区保持稳定。
	var local := smoothstep(.19,.89,t) if _new_seal else t
	var lift := smoothstep(.0,.28,local)
	var pulse := sin(PI*smoothstep(.03,.54,local))
	var push := pulse if _focus else 0.0
	_mount.position.y = -10.+24.*(1.-reveal)-(28.*lift if _focus else .0)-6.*push
	_mount.scale = Vector2.ONE*(.93+(.15*lift if _focus else .0)+push*.035-.12*(1.-reveal))
	_mount.rotation = _rest*(1.-lift if _focus else 1.)-.08*(1.-reveal)
	_token.scale = Vector2.ONE*(.76+.24*reveal+push*.16)
	if _stamp:
		_stamp.material.set_shader_parameter("t",local if _new_seal else 1.)
		if _new_seal:
			_stamp.modulate.a = smoothstep(.0,.18,local)
			_mount.position.x = sin(local*TAU*1.7)*3.5*pulse
