extends Control
## 只展示同一张票据上的提议。查看场面时遮罩仍独占输入，不能误点场格发出回答。
signal accepted
signal declined

const UI := preload("chrome.gd")
const Style := UI.Style
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Art := preload("../arena/seat_art.gd")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
const Shield := preload("res://generated/starcity/art/icons/shield.svg")
const Check := preload("choice_mark.svg")
const LOW_LP := 4000 # 双打初始共享 LP 的四分之一，只改变提示样式。
var _words: Dictionary
var _items: Array[Dictionary]
var _info: Control
var _frame: Dictionary
var _seen := {}
var _face := Face.new()
var _position := 0
var _fold: Button
var _manual: Button
var _approve: Button
var _progress: Label
var _action := Style.label("",20,UI.LIGHT)
var _title := Style.label("",27,UI.FOREGROUND)
var _excerpt := Style.label("",19,Color("cbe4fa"))
var _notice := Style.label("",19,UI.GOLD)

func setup(words: Dictionary, person: Dictionary, items: Array[Dictionary], frame: Dictionary, info: Control) -> void:
	_words = words
	_items = items
	_frame = frame
	_info = info
	UI.panel(%Sheet,UI.LIGHT,17)
	%Sheet.custom_minimum_size.x = 746
	_static_banner(person.portrait)
	%Name.text = words["partner.review"].format({"name":person.name})
	%Name.tooltip_text = %Name.text
	%Name.add_theme_font_size_override("font_size",22)
	%Name.add_theme_color_override("font_color",UI.GOLD)
	%Name.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_fold = UI.button(%Heading,"ReviewBoard",words["partner.board"],_toggle,false,46)
	_icon(_fold,Eye)
	_fold.custom_minimum_size.x = 162
	_fold.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.dress(%ReviewCard)
	%ReviewCard.add_theme_stylebox_override("normal", StyleBoxEmpty.new())
	%ReviewCard.pressed.connect(info.open_zoom)
	%ReviewCard.tooltip_text = words["inspect.zoom"]
	%ReviewCard.add_child(_face)
	_face.mouse_filter = MOUSE_FILTER_IGNORE
	_face.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,6)
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_notice.add_theme_stylebox_override("normal",UI.strip(UI.GOLD))
	_notice.custom_minimum_size.y = 46
	for label in [_action,_title,_excerpt,_notice]:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		label.max_lines_visible = 3 if label==_excerpt else 2
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		%Description.add_child(label)
	if items.size()>1: _add_pages()
	_manual = UI.button(%Actions,"Resume",words["partner.manual"],declined.emit,false,55)
	_approve = UI.button(%Actions,"ApprovePartner",words["partner.approve"],_accept,true,55)
	_icon(_manual,Shield)
	_icon(_approve,Check)
	for state in ["normal","hover","focus","pressed"]:
		_approve.add_theme_color_override("icon_"+state+"_color",Color.WHITE)
	Style.fill(_manual)
	Style.fill(_approve)
	_show_item(0)
	focus_safe()
	if not get_tree().root.get_meta("reduce_motion",false):
		create_tween().tween_property(self,"modulate:a",1.0,0.16).from(0.0)

func _icon(button: Button, icon: Texture2D) -> void:
	button.icon = icon
	button.add_theme_constant_override("icon_max_width",24)

func _static_banner(path: String) -> void:
	var material := ShaderMaterial.new()
	material.shader = preload("../speech/portrait_band.gdshader")
	%Avatar.material = material
	var picture := Art.texture(path)
	material.set_shader_parameter("still",true)
	material.set_shader_parameter("accent",UI.LIGHT)
	if not picture:
		%Name.anchor_right = 0.91
		return
	material.set_shader_parameter("has_portrait",true)
	material.set_shader_parameter("portrait",picture)
	var ratio := picture.get_size().aspect()
	var crop := 0.47 if ratio>1.0 else 0.30
	material.set_shader_parameter("focus",Vector2(0.69,0.28) if ratio>1.0 else Vector2(0.5,0.16))
	%Avatar.resized.connect(func():
		if %Avatar.size.y>0:
			material.set_shader_parameter("window_size",Vector2(%Avatar.size.aspect()*0.374*crop/ratio,crop)))

func _add_pages() -> void:
	var nav := Style.row(%Detail,9)
	for step in [-1,1]:
		var key := "partner.previous" if step<0 else "partner.next"
		var button := UI.button(nav,"PrevChoice" if step<0 else "NextChoice",_words[key],_step.bind(step),false,44)
		Style.fill(button)
		if step<0:
			_progress = Style.label("",20,UI.LIGHT)
			nav.add_child(_progress)

func _step(step: int) -> void:
	_show_item(posmod(_position+step,_items.size()))

func _show_item(at: int) -> void:
	_position = at
	var choice := _items[at]
	_seen[at] = true
	_info.inspect(choice.card)
	_face.setup(choice.card,true)
	%ReviewCard.accessibility_name = choice.card.name
	_title.text = choice.card.name
	var verb: String = _words["play.activate"] if choice.kind=="yes" else choice.label
	if choice.effect_index>=0:
		verb += "   ·   "+(_words["duel.choice_pendulum"] if choice.effect_index==choice.card.get("pendulum_index",-1)
			else _words["duel.choice_effect"].format({"n":choice.effect_index+1}))
	var zone: String = _words.get("zone."+choice.zone,"")
	if choice.zone in ["MonsterZone","SpellZone"]:
		zone = _words["partner."+choice.zone].format({"slot":choice.slot+1})
		if choice.zone=="SpellZone" and choice.slot==5: zone = _words["partner.field"]
	_action.text = verb+("     /     "+zone if zone else "")
	var text: String = choice.effect if choice.effect_index>=0 else choice.card.description
	if choice.effect_index<0 and choice.card.printed.size()==1: text = choice.card.printed[0]
	_excerpt.text = text.replace("\n","  ")
	_excerpt.visible = not text.is_empty()
	var preview: Dictionary = choice.get("lp_preview",{})
	_notice.visible = preview.is_empty()
	%LpPreview.visible = not preview.is_empty()
	if preview.is_empty():
		_notice.text = _warning(choice)
		_approve.accessibility_description = _notice.text
	else:
		_show_payment(preview)
	if _progress:
		_progress.text = "%d  /  %d" % [at+1,_items.size()]
		_approve.disabled = _seen.size()<_items.size()
		_approve.text = _words["partner.review_all" if _approve.disabled else "partner.approve_all"].format(
			{"n":_seen.size(),"total":_items.size()})

func _show_payment(preview: Dictionary) -> void:
	# 条形仅对照本次提议前后的 LP。预估值由提议提供，不影响牌桌上的实时 LP。
	var low: bool = preview.after <= LOW_LP
	var balance := UI.PINK if low else UI.LIGHT
	%Shared.text = _words["partner.lp.before"]
	%Payment.text = _words["partner.lp.half" if preview.kind=="half" else "partner.lp.fixed"]
	%Remaining.text = _words["partner.lp.low" if low else "partner.lp.after"]
	%LpBefore.text = str(preview.before)
	%LpCost.text = "-"+str(preview.amount) if preview.amount>0 else "0"
	%LpAfter.text = str(preview.after)
	for label in [%LpBefore,%LpCost,%LpAfter]:
		label.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	for label in [%Shared,%LpBefore]: label.add_theme_color_override("font_color",UI.FOREGROUND)
	for label in [%Payment,%LpCost]: label.add_theme_color_override("font_color",UI.GOLD)
	for label in [%Remaining,%LpAfter]: label.add_theme_color_override("font_color",balance)
	%LpBar.add_theme_stylebox_override("background",Style.panel(Color(UI.GOLD,0.3),2))
	%LpBar.add_theme_stylebox_override("fill",Style.panel(balance,2))
	%LpBar.max_value = preview.before
	%LpBar.value = preview.after
	_approve.accessibility_description = _words["partner.risk.lp"].format(
		{"lp":preview.before,"cost":preview.amount,"after":preview.after})

func _warning(choice: Dictionary) -> String:
	var purpose: String = _frame.prompt.purpose
	match choice.kind:
		"card": return _words.get("partner.risk."+purpose,_words["partner.risk.target"])
		"sum_card": return _words.get("partner.risk."+purpose,_words["partner.risk.sum"].format({"value":_frame.prompt.sum.target}))
		"tribute_card": return _words["partner.risk.tribute"]
		"summon","set_monster": return _words["partner.risk.summon"]
		"spsummon": return _words["partner.risk.material"]
		"set_spell": return _words["partner.risk.replace"]
	if choice.zone=="SpellZone": return _words["partner.risk.backrow"]
	return _words["partner.warning"]

func _accept() -> void:
	if _seen.size()==_items.size() and %Actions.visible: accepted.emit()

func _toggle() -> void:
	var folded: bool = %Content.visible
	_fold.grab_focus()
	for node in [$Shade,%Content,%Actions,%Avatar]: node.visible = not folded
	%Sheet.custom_minimum_size.x = 0 if folded else 746
	%Sheet.size_flags_horizontal = SIZE_SHRINK_END if folded else SIZE_SHRINK_CENTER
	$Layout.offset_right = -16 if folded else 0
	$Layout.offset_top = 108 if folded else 9
	$Layout.alignment = BoxContainer.ALIGNMENT_BEGIN if folded else BoxContainer.ALIGNMENT_CENTER
	_fold.text = _words["partner.restore" if folded else "partner.board"]
	_icon(_fold,Shield if folded else Eye)
	if not folded: focus_safe()

func focus_safe() -> void:
	if %Actions.visible: _manual.grab_focus()
	else: _fold.grab_focus()

func restore() -> bool:
	if %Content.visible: return false
	_toggle()
	return true
