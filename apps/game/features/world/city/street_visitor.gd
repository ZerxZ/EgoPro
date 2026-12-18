extends Control

signal inquiry(id: String)
signal rent_offer(source: Button, id: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

## 每位居民只占一个位置。浏览目的地时可看人，抵达后才能开始活动。
func setup(person: Dictionary, words: Dictionary, on_site: bool, meet: Callable) -> void:
	name = "Visitor_"+person.id
	Skylight.fill(self)
	mouse_filter = MOUSE_FILTER_IGNORE
	var portrait := TextureButton.new()
	portrait.ignore_texture_size = true
	portrait.stretch_mode = TextureButton.STRETCH_KEEP_ASPECT_CENTERED
	portrait.texture_normal = load(person.portrait)
	portrait.focus_mode = FOCUS_NONE
	if on_site and person.available:
		portrait.accessibility_name = person.name
		portrait.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		portrait.pressed.connect(meet.bind(person.id))
	else:
		portrait.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(portrait)
	var badge := Skylight.button("")
	badge.name = "Meet_"+person.id
	badge.disabled = not (on_site and person.available)
	badge.accessibility_name = person.name+"  "+person.event
	badge.pressed.connect(meet.bind(person.id))
	add_child(badge)
	var paper := Skylight.panel(Color(Palette.deep(),0.96),10)
	paper.border_width_left = 5
	paper.border_color = Palette.gold() if person.on_duty else Palette.glow()
	badge.add_theme_stylebox_override("disabled",paper)
	var caption := Skylight.column(badge,2)
	caption.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	caption.offset_left = 9
	caption.offset_right = -9
	caption.alignment = BoxContainer.ALIGNMENT_CENTER
	caption.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var info := activity_text(person,words)
	var label := Skylight.label(person.name,25,Color.WHITE if badge.disabled else Palette.ink())
	var detail_color := Palette.glow() if badge.disabled else Palette.accent()
	var detail := Skylight.label(info,19,Palette.gold() if person.on_duty else detail_color)
	for line in [label,detail]:
		line.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		caption.add_child(line)
	badge.tooltip_text = info
	badge.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	badge.offset_bottom = -18
	badge.offset_top = -126
	if on_site and person.get("inquiry",false):
		var ask_key := "inquiry.arrived_talk" if person.get("inquiry_arrived",false) else ("inquiry.note_talk" if person.get("inquiry_recorded",false) else "inquiry.talk")
		var ask := _topic(person,"Ask_",words[ask_key])
		ask.pressed.connect(inquiry.emit.bind(person.id))
	if on_site and person.get("rent_offer",false):
		var offer := _topic(person,"RentOffer_",words["rent_accounts.offer"],person.get("inquiry",false))
		offer.pressed.connect(rent_offer.emit.bind(offer,person.id))
	resized.connect(func():
		# 统一脚线，以免竖屏和三人同场时立绘悬空。
		var height := minf(size.y,size.x*1.72)
		portrait.size = Vector2(height*832.0/1216.0,height)
		portrait.position = Vector2((size.x-portrait.size.x)/2.0,size.y-height)
	)

func _topic(person: Dictionary, prefix: String, caption: String, stacked := false) -> Button:
	var btn := Skylight.button(caption,true)
	btn.name = prefix+person.id
	btn.add_theme_font_size_override("font_size",21)
	btn.accessibility_name = person.name+"  "+caption
	add_child(btn)
	btn.set_anchors_and_offsets_preset(PRESET_BOTTOM_RIGHT)
	btn.offset_bottom = -216 if stacked else -140
	btn.offset_top = btn.offset_bottom-62
	btn.offset_right = -12
	btn.offset_left = -192
	return btn

static func activity_text(person: Dictionary, words: Dictionary) -> String:
	var info: String = person.event if person.event else words["district.browse"]
	if person.done: info = words["city.done"]
	elif person.event and not person.on_duty:
		if not person.available: info = words["city.insufficient"]
		elif person.get("gift",false): info = words["flat.share"]
		elif person.change:
			info += "   %+d DP" % person.change
			if person.get("until",""): info += "  →  " + person.until
	return info
