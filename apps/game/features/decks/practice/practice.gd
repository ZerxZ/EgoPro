extends Control

signal intent(action: String, payload: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Styles := preload("res://generated/egogui/cards/card_styles.gd")
var _words: Dictionary
var _series: Button
var _cycle: Button
var _heading: Label
var _title: Label


func setup(model: Dictionary) -> void:
	_words = model.text
	_header(model.deck)
	%Inspector.setup(_words)
	%Tray.inspected.connect(%Inspector.show_card)
	%Tray.setup(model)
	if not model.hand.is_empty(): GameSfx.play(self,&"deal")
	resized.connect(_adapt)
	_adapt()


func _header(deck: String) -> void:
	var back := Skylight.button(_words["practice.back"])
	back.name = "Back"
	back.custom_minimum_size.x = 106
	back.pressed.connect(func(): intent.emit("back", {}))
	%Header.add_child(back)
	var plate := PanelContainer.new()
	Skylight.fill(plate)
	var style := Skylight.panel(Skylight.Palette.deep(), 8)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.border_width_left = 7
	style.border_color = Skylight.Palette.glow()
	plate.add_theme_stylebox_override("panel", style)
	%Header.add_child(plate)
	var headings := Skylight.row(plate, 18)
	_heading = Skylight.label(_words["practice.title"], 23, Skylight.Palette.glow())
	headings.add_child(_heading)
	_title = Skylight.label(deck, 26, Color.WHITE)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title)
	headings.add_child(_title)
	_series = Skylight.button("")
	_series.name = "CardSeries"
	_series.custom_minimum_size = Vector2(116, 68)
	_series.pressed.connect(_switch_frame.bind(true))
	%Header.add_child(_series)
	_cycle = Skylight.button("")
	_cycle.name = "CardFrame"
	_cycle.custom_minimum_size = Vector2(246, 68)
	_cycle.pressed.connect(_switch_frame)
	%Header.add_child(_cycle)
	_frame_caption()
	var redraw := Skylight.button(_words["practice.redraw"], true)
	redraw.name = "Redraw"
	redraw.custom_minimum_size = Vector2(158, 68)
	redraw.pressed.connect(func(): intent.emit("practice", {}))
	%Header.add_child(redraw)


func refresh_story_cards(model: Dictionary) -> void:
	_title.text = model.deck
	%Tray.refresh_story_cards(model)


func _frame_caption() -> void:
	var frame: String = get_tree().root.get_meta("card_frame", Face.FULL)
	_series.text = Styles.series_caption(frame, _words)
	_series.tooltip_text = Styles.series_hint(frame, _words)
	_series.accessibility_name = _series.tooltip_text
	var caption: String = _words["design." + Styles.base(frame)]
	_cycle.text = _words["practice.frame"].format({"frame":caption})
	_cycle.tooltip_text = _words["design.appearance"].format({"frame":caption})


func _switch_frame(change_series := false) -> void:
	var root := get_tree().root
	var frame := Styles.other(root.get_meta("card_frame", Face.FULL)) if change_series else Face.next_style(root)
	root.set_meta("card_frame", frame)
	_frame_caption()
	%Inspector.refresh_style()
	%Tray.refresh_style()
	intent.emit("display", {"card_frame":frame, "card_foil":root.get_meta("card_foil", true),
			"reduce_motion":root.get_meta("reduce_motion", false)})


func close_modal() -> bool:
	return %Inspector.close_modal()


func _adapt() -> void:
	if minf(size.x, size.y) <= 0.0: return
	var tall := size.y > size.x * 1.08
	var design := Vector2(900, 1320) if tall else Vector2(1320, 800)
	var zoom := minf(size.x / design.x, size.y / design.y)
	if not tall: zoom = minf(1.0, zoom)
	var logical_size := size / zoom
	$Page.scale = Vector2.ONE * zoom
	var side := roundi(maxf(28, (logical_size.x - 1680) / 2))
	var top := roundi(maxf(26, (logical_size.y - (1660 if tall else 1030)) / 2))
	for edge in ["margin_left", "margin_right"]:
		$Page.add_theme_constant_override(edge, side)
	for edge in ["margin_top", "margin_bottom"]:
		$Page.add_theme_constant_override(edge, top)
	_heading.visible = logical_size.x > 1080
	%Layout.vertical = tall
	%Shelf.size_flags_stretch_ratio = 1.55 if tall else 2.16
	%Inspector.set_layout(tall, %Shelf)
	%Tray.set_portrait(tall)
	$Page.size = logical_size
	$Page.set_deferred("size", logical_size)
