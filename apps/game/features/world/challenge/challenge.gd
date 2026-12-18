extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

const SWORDS := preload("res://generated/starcity/art/icons/swords.svg")
const STAR := preload("res://generated/starcity/art/icons/star.svg")
const EYE := preload("res://generated/starcity/art/icons/eye.svg")
const StoryCover := preload("res://features/world/story_cover.gd")
const RESULT := {"win":"duel.win.TeamA","loss":"duel.win.TeamB","draw":"duel.win.Draw"}
const MIST := Color("bce6fc")

@onready var _portrait: TextureRect = %Portrait
@onready var _header: HBoxContainer = %Header
@onready var _brief: VBoxContainer = %Brief

var _cover: TextureRect
var _title: Label
var _hint: Label
var _at_shop := false

func refresh_story_cards(model: Dictionary) -> void:
	var task: Dictionary = model.challenge
	if not task.personal: return
	_title.text = task.deck
	_title.tooltip_text = task.deck
	if _hint: _hint.text = task.hint
	if task.has("cover_card") and task.cover_card.has("read_art"):
		StoryCover.new().attach(_cover,task.cover_card)
		_cover.move_child(_cover.get_node("StoryCover"),0)

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	var task: Dictionary = model.challenge
	_at_shop = task.get("at_shop",false)
	_portrait.texture = load(task.portrait)
	_identity(model)
	_heading(task)
	_routes(task)
	var match_up := Skylight.row(_brief,10)
	_deck(match_up,words["personal.active" if task.personal else "challenge.borrowed"],
		task.cover,task.deck,Color("98e8ff"),true,task.get("cover_card",{}))
	_icon(match_up,SWORDS,36,Palette.gold())
	_deck(match_up,words["challenge.rival"].format(task),task.opponent_cover,task.opponent,Color("ffcca7"))
	if not task.get("hint","").is_empty():
		_hint = line(task.hint,22,Skylight.FOG)
		_brief.add_child(_hint)
	_footer(task,"" if task.personal else model.get("pack_name",""))
	_brief.minimum_size_changed.connect(adapt)
	adapt()

func _identity(model: Dictionary) -> void:
	action(_header,"Back","common.back","back")
	var card := PanelContainer.new()
	card.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.deep(),0.94),10))
	Skylight.fill(card)
	_header.add_child(card)
	var row := Skylight.row(Skylight.pad(card,20,0),22)
	row.add_child(Skylight.label(words["city.day"].format(model),20,MIST))
	var player := Skylight.label(model.name,23,Color.WHITE)
	player.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(player)
	row.add_child(player)
	row.add_child(Skylight.label(words["challenge.balance"].format(model),23,Palette.gold()))
	if model.has("pack_name"):
		var shop := action(_header,"CardShop","booster.shop","shop",true)
		shop.icon = preload("res://generated/starcity/art/icons/store.svg")
		if model.sealed_count>0: shop.text = words["booster.entry"].format(model)

func _routes(task: Dictionary) -> void:
	var row := Skylight.row(_brief,10)
	var loan := action(row,"LoanRoute","personal.loan","loan_route",not task.personal)
	var own := action(row,"PersonalRoute","personal.route","personal_route",task.personal)
	for button in [loan,own]:
		button.custom_minimum_size.y = 54
		Skylight.fill(button)
	if task.personal:
		var edit := action(row,"StoryEditor","personal.edit","edit_story")
		edit.custom_minimum_size.y = 54
	if task.get("replay",false):
		var replay := action(row,"Replay","personal.replay","replay")
		replay.custom_minimum_size.y = 54

func _heading(task: Dictionary) -> void:
	var head := Skylight.row(_brief,16)
	var heading := "flat.challenge" if task.get("at_home",false) else "challenge.title"
	var title := Skylight.label(words["challenge.shop" if _at_shop else heading],38,Color.WHITE)
	Skylight.fill(title)
	head.add_child(title)
	if task.get("has_note",false):
		var note := action(head,"TableNote","flat.new_note","notes",true)
		Skylight.line_icon(note,preload("res://generated/starcity/art/icons/book-open.svg"),22)
		note.custom_minimum_size.y = 48
	if task.outcome.is_empty(): return
	var key := "challenge.this" if task.finished else "challenge.last"
	head.add_child(Skylight.label(words[key].format(task),21,MIST))
	head.add_child(Skylight.label(words[RESULT[task.outcome]],30,Palette.gold()))

func _deck(parent: HBoxContainer, role: String, path: String, title: String, accent: Color,
		inspectable := false, cover_card: Dictionary = {}) -> void:
	var box := Skylight.column(parent,10)
	Skylight.fill(box)
	var tag := Skylight.label(role,22,accent)
	tag.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	box.add_child(tag)
	var art := TextureRect.new()
	art.texture = load(path)
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.custom_minimum_size.y = 230
	box.add_child(art)
	if cover_card.has("read_art"): StoryCover.new().attach(art,cover_card)
	if inspectable: _preview(art)
	var caption := Skylight.label(title,23,Color.WHITE)
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	caption.tooltip_text = title
	caption.mouse_filter = MOUSE_FILTER_PASS
	var stripe := Skylight.panel(Color(Palette.deep(),0.95),3)
	stripe.border_color = accent
	stripe.border_width_left = 5
	stripe.set_content_margin_all(10)
	stripe.content_margin_left = 16
	caption.add_theme_stylebox_override("normal",stripe)
	box.add_child(caption)
	if inspectable:
		_cover = art
		_title = caption

func _preview(art: Control) -> void:
	var button := Button.new()
	button.name = "PreviewLoan"
	button.flat = true
	button.accessibility_name = words["challenge.preview"]
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.pressed.connect(func(): intent.emit("practice",{}))
	art.add_child(button)
	button.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var focus := Skylight.panel(Color("65dbff22"),3)
	focus.set_border_width_all(3)
	focus.border_color = Palette.gold()
	for state in ["hover","pressed","focus"]: button.add_theme_stylebox_override(state,focus)
	var tag := PanelContainer.new()
	tag.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	tag.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.deep(),0.94),6))
	button.add_child(tag)
	var row := Skylight.row(Skylight.pad(tag,12,7),7)
	_icon(row,EYE,21,Color("98e8ff"))
	row.add_child(Skylight.label(words["challenge.preview"],18,Color.WHITE))
	tag.set_anchors_and_offsets_preset(PRESET_BOTTOM_RIGHT,PRESET_MODE_MINSIZE,9)

func _footer(task: Dictionary, pack_name: String) -> void:
	var bar := Skylight.row(_brief,18)
	_icon(bar,STAR,35,Palette.gold())
	var reward := Skylight.column(bar,0)
	Skylight.fill(reward)
	var caption := "challenge.received" if task.won else "challenge.reward"
	if task.earned>0: caption = "challenge.paid"
	reward.add_child(Skylight.label(words[caption],21,MIST))
	var amount: int = task.earned if task.earned>0 else task.reward
	var display := "challenge.balance" if task.won and task.earned==0 else "challenge.amount"
	var value: String = words[display].format({"dp":amount,"amount":amount})
	if pack_name: value = words["booster.gift"].format({"reward":value})
	var prize := Skylight.label(value,23 if pack_name else 32,Palette.gold())
	prize.tooltip_text = pack_name
	prize.mouse_filter = MOUSE_FILTER_PASS
	reward.add_child(prize)
	var key := "challenge.start" if task.outcome.is_empty() else "challenge.again"
	var launch := preload("res://generated/egogui/navigation_button.gd").new()
	if task.personal: key = "personal.start" if task.outcome.is_empty() else "personal.again"
	launch.configure("PersonalDuel" if task.personal else "BorrowDuel",words[key],SWORDS,"sun",
		words["personal.saved" if task.personal else "challenge.loan"])
	launch.custom_minimum_size = Vector2(308,84)
	launch.pressed.connect(func(): intent.emit("personal" if task.personal else "borrow",{}))
	bar.add_child(launch)
	launch.grab_focus.call_deferred()

func _icon(parent: Control, texture: Texture2D, extent: int, tint: Color) -> void:
	var glyph := TextureRect.new()
	glyph.texture = texture
	glyph.custom_minimum_size = Vector2.ONE*extent
	glyph.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	glyph.self_modulate = tint
	parent.add_child(glyph)

func adapt() -> void:
	if not _portrait.texture: return
	var space := canvas.size
	var inset := 48.0 if tall else minf(space.x*0.06,116)
	var width := space.x-2*inset if tall else 632.0
	_header.position = Vector2(inset,36)
	_header.size = Vector2(width,62)
	_brief.size = Vector2(width,_brief.get_combined_minimum_size().y)
	var room := space.y-_brief.size.y
	_brief.position = Vector2(inset,room-56 if tall else (room+98)/2)
	# 宿敌原画的面部在画面右侧，竖屏时把人物留在对阵区上方。
	var shade: GradientTexture2D = %Shade.texture
	var fade_at := _brief.position.y-182
	shade.fill_from = Vector2(0,1) if tall else Vector2.ZERO
	shade.fill_to = Vector2(0,fade_at/space.y) if tall else Vector2((inset+width+260)/space.x,0)
	%Shade.size = space
	var source := _portrait.texture.get_size()
	if _at_shop:
		var free_space := space.x - inset - width
		_portrait.size = source * minf(free_space * 1.15 / source.x, space.y * 1.42 / source.y)
		_portrait.position = Vector2(space.x - (free_space + _portrait.size.x) / 2.0, space.y * 0.045)
		return
	var height := lerpf(space.y,fade_at,shade.gradient.offsets[1])+1 if tall else space.y
	_portrait.size = source*maxf(space.x/source.x,height/source.y)
	_portrait.position = Vector2((space.x-_portrait.size.x)*0.72,0)
