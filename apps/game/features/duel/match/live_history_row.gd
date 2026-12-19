extends PanelContainer
## 行内只呈现事件自身的公开字段。完整战报标题留给悬停和朗读。
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const HEART := preload("res://generated/starcity/art/icons/heart.svg")
const GEM := preload("res://generated/starcity/art/icons/gem.svg")
const ENERGY := preload("res://generated/starcity/art/icons/zap.svg")
const MARKS := {
	"activate":ENERGY,
	"resolve":preload("res://generated/starcity/art/icons/layers.svg"),
	"target":preload("res://generated/starcity/art/icons/compass.svg"),
	"attack":preload("res://generated/starcity/art/icons/swords.svg"),
	"strike":preload("res://generated/starcity/art/icons/swords.svg"),
	"destroy":preload("res://generated/starcity/art/icons/swords.svg"),
	"control":preload("res://generated/starcity/art/icons/arrow-left-right.svg"),
	"depart":preload("res://generated/starcity/art/icons/chevron-right.svg"),
	"negated":preload("res://generated/starcity/art/icons/shield.svg"),
	"disabled":preload("res://generated/starcity/art/icons/shield.svg")
}
const LIFE := ["damage","recover","cost","lp"]

static func icon(parent: Control, image: Texture2D, tint: Color, extent: int) -> TextureRect:
	var stamp := TextureRect.new()
	stamp.texture = image
	stamp.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	stamp.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	stamp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	stamp.custom_minimum_size = Vector2(extent,extent)
	stamp.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	stamp.self_modulate = tint
	parent.add_child(stamp)
	return stamp

func setup(event: Dictionary, words: Dictionary, inspect: Callable) -> void:
	var kind: String = event.kind
	var tint := UI.PINK if event.team=="B" else UI.LIGHT
	var card: Dictionary = event.card
	var secret: bool = card.get("hidden",false)
	tooltip_text = words["inspect.hidden"] if secret else event.caption
	accessibility_name = tooltip_text
	var title := tooltip_text.get_slice("\n",0)
	var row := _strip(kind,tint)
	if kind=="phase":
		icon(row,GEM,UI.GOLD,16)
		var stage := _label(row,title,16,UI.GOLD,true)
		stage.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	elif kind in LIFE:
		var color := Color("78ffca") if kind=="recover" else UI.PINK if kind!="lp" else UI.FOREGROUND
		icon(row,HEART,color,19)
		if event.get("amount",0)>0 and kind!="lp":
			var owner: String = words["duel.you" if event.team=="A" else "duel.enemy"]
			_label(row,owner+"  "+words["duel.cue."+kind],16,tint,true)
			var amount: int = event.amount if kind=="recover" else -event.amount
			var life := UI.Style.label("LP  %+d" % amount,19,color)
			life.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
			row.add_child(life)
		else:
			_label(row,title,16,color,true)
	elif not secret and card.get("id",0)>0 and card.get("name","") and card.get("frame",""):
		_card_row(row,event,words,tint,title)
		_open_with(inspect.bind(card))
	else:
		icon(row,MARKS.get(kind,ENERGY),tint,18)
		_paragraph(row,title)

func _strip(kind: String, tint: Color) -> HBoxContainer:
	var phase := kind=="phase"
	var surface := UI.Style.panel(Color("2e3037ed") if phase else Color("091b2cf2"),2)
	surface.border_width_left = 3
	surface.border_color = UI.GOLD if phase else tint
	surface.set_content_margin_all(0)
	add_theme_stylebox_override("panel",surface)
	if kind=="activate" or phase:
		var wash := GradientTexture2D.new()
		wash.gradient = Gradient.new()
		wash.gradient.colors = PackedColorArray([Color(surface.border_color,.28 if not phase else .11),Color(surface.border_color,0)])
		wash.width = 64
		wash.height = 1
		var light := TextureRect.new()
		light.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		light.texture = wash
		light.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(light)
	var pad := UI.Style.pad(self,10,6)
	pad.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	return UI.Style.row(pad,8)

func _card_row(row: HBoxContainer, event: Dictionary, words: Dictionary, tint: Color, title: String) -> void:
	var card: Dictionary = event.card
	# 外部卡只走本局绑定的只读缩图请求。没有读取权限时只保留图标和已公开名称。
	if not card.get("external",false) or card.get("read_art",Callable()).is_valid():
		var face := Face.new()
		face.custom_minimum_size = Vector2(44,62)
		face.size_flags_vertical = SIZE_SHRINK_CENTER
		face.thumbnail_caption = false
		row.add_child(face)
		face.setup(card,true)
	else:
		icon(row,preload("res://generated/starcity/art/icons/square-stack.svg"),tint,26)
	var kind: String = event.kind
	if kind=="card":
		var landing := UI.Style.column(row,3)
		UI.Style.fill(landing)
		landing.alignment = BoxContainer.ALIGNMENT_CENTER
		_label(landing,title.trim_suffix(card.name).strip_edges(),15,tint,true)
		_label(landing,card.name,17,UI.FOREGROUND,true)
		return
	if not MARKS.has(kind) or not event.has("link"):
		_paragraph(row,title)
		return
	var details := UI.Style.column(row,0)
	UI.Style.fill(details)
	details.alignment = BoxContainer.ALIGNMENT_CENTER
	var head := UI.Style.row(details,5)
	var action: String = words["duel.live_activate" if kind=="activate" else "duel.cue."+kind]
	if event.get("direct",false):
		action = words["duel.cue.direct" if kind=="attack" else "duel.cue.direct_hit"]
	var color := UI.GOLD if kind=="activate" else tint
	icon(head,MARKS[kind],color,16)
	_label(head,action,15,color,true)
	if event.link:
		var link: String = words["duel.cue.link"].format({"n":event.link})
		if event.get("resolving",0)>0 and event.resolving!=event.link:
			link = "%d → %d" % [event.resolving,event.link]
		var badge := UI.Style.label(" "+link+" ",14,tint)
		badge.add_theme_stylebox_override("normal",UI.Style.panel(Color(tint,.13),3))
		head.add_child(badge)
	_label(details,card.name,17,UI.FOREGROUND,true)
	var path := _route(event,words)
	if path: _label(details,path,15,Color("bdd9ee"))

func _route(event: Dictionary, words: Dictionary) -> String:
	if event.kind in ["attack","strike"] and event.get("defender",""):
		return "→  "+event.defender
	if event.get("destination",""):
		var origin: String = words.get("zone."+event.get("zone",""),"")
		var target: String = words.get("zone."+event.destination,"")
		if event.get("destination_side","") and event.team!=event.destination_side:
			target = words["duel.you" if event.destination_side=="A" else "duel.enemy"]+" "+target
		if target: return origin+"  →  "+target
	if event.card.has("recorded_effect"):
		if event.get("pendulum",false): return words["duel.choice_pendulum"]
		return words["duel.choice_effect"].format({"n":event.card.recorded_effect+1})
	return ""

func _paragraph(parent: Control, caption: String) -> void:
	var line := _label(parent,caption,16,UI.FOREGROUND)
	line.clip_text = false
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	line.max_lines_visible = 3

func _label(parent: Control, caption: String, pixels: int, tint: Color, bold := false) -> Label:
	var label := UI.Style.label(caption,pixels,tint)
	if bold: label.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	label.clip_text = true
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	UI.Style.fill(label)
	parent.add_child(label)
	return label

func _open_with(view: Callable) -> void:
	var button := Button.new()
	button.name = "HistoryCard"
	button.flat = true
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.tooltip_text = tooltip_text
	button.accessibility_name = tooltip_text
	button.add_theme_stylebox_override("hover",UI.Style.panel(Color("8dddff24"),2))
	button.add_theme_stylebox_override("pressed",UI.Style.panel(Color("ffe19032"),2))
	var focus := UI.Style.panel(Color.TRANSPARENT,2)
	focus.set_border_width_all(2)
	focus.border_color = UI.GOLD
	button.add_theme_stylebox_override("focus",focus)
	button.pressed.connect(view)
	add_child(button)
