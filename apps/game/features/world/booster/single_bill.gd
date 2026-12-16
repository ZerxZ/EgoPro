extends ColorRect
## 只展示柜台给出的报价。收款与卖给柜台是两种去向，回购说明跟随实际交易。

signal decided(yes: bool)
signal inspect(card: Dictionary)

const Counter := preload("counter_style.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")
const NOTES := {"buy":"counter.purchase","sell":"singles.sold","buyback":"counter.restore","checkout":"counter.sale"}


func setup(words: Dictionary, q: Dictionary, card: Dictionary) -> void:
	color = Color(Palette.night(),0.76)
	mouse_filter = MOUSE_FILTER_STOP
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var paper := PanelContainer.new()
	paper.custom_minimum_size.x = 784
	var surface := Skylight.sheet()
	surface.border_color = Palette.glow()
	surface.shadow_size = 24
	paper.add_theme_stylebox_override("panel",surface)
	center.add_child(paper)
	var body := Skylight.column(Skylight.pad(paper,28,24),20)
	var heading := Skylight.row(body,12)
	var gem := TextureRect.new()
	gem.texture = Gem
	gem.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	gem.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	gem.custom_minimum_size.x = 30
	gem.modulate = Palette.accent()
	heading.add_child(gem)
	var title := Skylight.label(words["counter.till"],31,Palette.ink())
	Skylight.fill(title)
	heading.add_child(title)
	heading.add_child(Skylight.label(words["counter.title"],21,Palette.muted()))
	var order := Skylight.row(body,26)
	_artwork(order,words,card)
	var action: String = words["counter.checkout" if q.mode=="checkout" else "singles."+q.mode]
	_amounts(Skylight.column(order,10),words,q,action)
	_notice(body,words[NOTES[q.mode]],q.mode=="checkout")
	var row := Skylight.row(body,18)
	var cancel := Counter.button(row,"SingleCancel",words["common.cancel"],decided.emit.bind(false))
	var confirm := Counter.button(row,"SingleConfirm",words["singles.review"].format({"action":action}),decided.emit.bind(true))
	Counter.paint(confirm,true,true)
	Skylight.fill(cancel)
	Skylight.fill(confirm)
	confirm.size_flags_stretch_ratio = 1.45
	cancel.grab_focus()
	if not get_tree().root.get_meta("reduce_motion",false):
		paper.modulate.a = 0.0
		create_tween().tween_property(paper,"modulate:a",1.0,0.12)


func _artwork(parent: Control, words: Dictionary, card: Dictionary) -> void:
	var face := Face.new()
	face.custom_minimum_size = Vector2(240,336)
	face.size_flags_vertical = SIZE_SHRINK_CENTER
	face.style_override = Face.showcase_style(get_tree().root)
	parent.add_child(face)
	face.setup(card)
	_enable_inspect.call_deferred(face,words["singles.enlarge"],card)


func _enable_inspect(face: Control, caption: String, card: Dictionary) -> void:
	if inspect.get_connections().is_empty(): return
	var view := Button.new()
	view.name = "SingleBillInspect"
	view.accessibility_name = caption
	view.tooltip_text = caption
	view.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","pressed","hover"]:
		var tint := Color.TRANSPARENT if state=="normal" else Color(Palette.glow(),0.09)
		view.add_theme_stylebox_override(state,Skylight.panel(tint,10))
	view.add_theme_stylebox_override("focus",Palette.ring())
	view.pressed.connect(inspect.emit.bind(card))
	face.add_child(view)
	view.set_anchors_and_offsets_preset(PRESET_FULL_RECT)


func _amounts(column: VBoxContainer, words: Dictionary, q: Dictionary, action: String) -> void:
	Skylight.fill(column)
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	var nameplate := Skylight.label(q.name,29,Palette.ink())
	nameplate.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	nameplate.max_lines_visible = 2
	nameplate.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	column.add_child(nameplate)
	column.add_child(Skylight.label(words["singles.summary"].format(q),22,Palette.muted()))
	var total := PanelContainer.new()
	var glass := Counter.glass(1.0)
	glass.shadow_size = 0
	glass.border_width_left = 5
	glass.border_color = Palette.gold()
	total.add_theme_stylebox_override("panel",glass)
	column.add_child(total)
	var ledger := Skylight.column(Skylight.pad(total,18,14),7)
	var sign_text := "+" if q.after>q.before else "−"
	var due: String = words["singles.order"].format({"action":action,"total":sign_text+str(q.total)})
	ledger.add_child(Skylight.label(due,32 if due.length()<18 else 27,Palette.gold()))
	ledger.add_child(Skylight.label(words["counter.balance"],18,Palette.glow()))
	var balance: String = words["singles.balance"].format(q)
	ledger.add_child(Skylight.label(balance,24 if balance.length()<24 else 20,Color.WHITE))


func _notice(parent: Control, text: String, final_sale: bool) -> void:
	var note := Skylight.label(text,21,Palette.on_gold() if final_sale else Palette.ink())
	note.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var fill := Palette.gold() if final_sale else Palette.paper().lerp(Palette.primary(),0.21)
	var band := Skylight.panel(fill,7)
	band.set_content_margin_all(10)
	note.add_theme_stylebox_override("normal",band)
	parent.add_child(note)
