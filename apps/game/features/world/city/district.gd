extends Control

signal intent(action: String, payload: Dictionary)
signal dismiss
signal menu_requested
signal invite_requested
signal inspect(unit: Dictionary, host: Dictionary, source: BaseButton)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Nav := preload("res://generated/egogui/navigation_button.gd")
const SandboxMenu := preload("res://generated/egogui/sandbox_menu.gd")
const Tools := preload("city_tools.gd")
const Choice := preload("place_choice.gd")
const RoomView := preload("room_view.gd")
const Visitor := preload("street_visitor.gd")
const BuildingsPanel := preload("buildings_panel.gd")
const VenuePanel := preload("venue_panel.gd")
const Housing := preload("housing_panel.gd")
const AccountsPanel := preload("rent_accounts.gd")
const LeaseDialog := preload("lease_dialog.gd")
const Outings := preload("outings.gd")
const ReadingBar := preload("../../story/dialogue/reading_bar.gd")
const ICONS := {
	"home":preload("res://generated/starcity/art/icons/home.svg"),
	"apartment":preload("res://generated/starcity/art/icons/users.svg"),
	"shop":preload("res://generated/starcity/art/icons/store.svg"),
	"harbor":preload("res://generated/starcity/art/icons/pier.svg"),
	"cafe":preload("res://generated/starcity/art/icons/room_cocoa.svg"),
	"street":preload("res://generated/starcity/art/icons/compass.svg")
}
const GO := preload("res://generated/starcity/art/icons/chevron-right.svg")
const WAIT := preload("res://generated/starcity/art/icons/fast-forward.svg")

var district: Dictionary
var journal := preload("../booster/journal_button.gd").new()
var _words: Dictionary
var _title: Label
var _note: Label
var _route := Skylight.button("",true)
var _selected: Dictionary
var _calendar_choice: Dictionary = {}
var _listen_to := ""
var _shop: bool
var _table: bool
var _address: Label
var _funds: Label
var _fader: Tween
var _lease: LeaseDialog
var _accounts: AccountsPanel
var _visit_sheet: Control
var _origin: Button
var _model: Dictionary
var _work := HBoxContainer.new()
var _seat: Button
var _rest: Button
var _day: Label
var _header_row: HBoxContainer
var _footer_row: HBoxContainer

func setup(model: Dictionary, preview := "") -> void:
	_model = model
	district = model.district
	_words = model.text
	_shop = model.has("pack_name")
	_table = model.has("challenge")
	_setup_header(model)
	_setup_footer()
	var compact: bool = district.places.size() > 4
	if compact: $Places.add_theme_constant_override("separation",9)
	if _words.has("outings.open") and (compact or not district.outings.is_empty()):
		var calendar := Skylight.button(_words["outings.open"],true)
		calendar.name = "OpenOutings"
		calendar.custom_minimum_size.y = 56
		Skylight.line_icon(calendar,preload("res://generated/starcity/art/icons/book-open.svg"),26)
		$Places.add_child(calendar)
		calendar.pressed.connect(_open_outings.bind(calendar))
	var group := ButtonGroup.new()
	for place: Dictionary in district.places:
		var here: bool = place.id == district.place
		var button := Choice.new()
		$Places.add_child(button)
		button.setup(place,ICONS[place.id],_words["district.here"] if here else "",_backdrop(place),_design(place),compact)
		button.button_group = group
		button.pressed.connect(_preview.bind(place))
		if place.id == (preview if preview else district.place):
			button.button_pressed = true
			_focus_location.call_deferred(button)
			_preview(place)
	$Scenery.modulate = Color("c9c4e7") if district.next.is_empty() else Color.WHITE
	resized.connect(_arrange)
	_arrange()

func _focus_location(button: Button) -> void:
	# 排班保存后营业簿仍在最上层，不让地图抢走弹窗焦点。
	if button.get_focus_mode_with_override() != Control.FOCUS_NONE:
		button.grab_focus()

func _setup_header(model: Dictionary) -> void:
	$Header.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),0.93),0))
	var bar := Skylight.row(Skylight.pad($Header,26,19),20)
	_header_row = bar
	if district.place == "home":
		var back := Skylight.button(_words["flat.up"])
		back.name = "Back"
		back.pressed.connect(dismiss.emit)
		bar.add_child(back)
	var clock := Skylight.label(district.time,36,Color.WHITE)
	clock.add_theme_font_override("font", get_tree().root.get_meta("card_emphasis"))
	bar.add_child(clock)
	_day = Skylight.label(_words["city.day"].format(model)+"   "+district.weekday,22,Palette.glow())
	bar.add_child(_day)
	_address = Skylight.label(district.housing.building_name if district.place == "apartment" else _words["district."+district.place],23,Color.WHITE)
	bar.add_child(_address)
	_funds = Skylight.label("%d DP" % model.dp,25,Palette.gold())
	bar.add_child(_funds)
	var last: bool = district.next.is_empty()
	if not last:
		var wait := Nav.new()
		wait.configure("DistrictWait",_words["district.until"].format(district),WAIT,"white")
		wait.custom_minimum_size = Vector2(214,62)
		wait.pressed.connect(func(): intent.emit("district_wait",{}))
		var next_period := MarginContainer.new()
		next_period.add_theme_constant_override("margin_right",16)
		bar.add_child(next_period)
		next_period.add_child(wait)
	_rest = Tools.secondary("DistrictWait" if last else "Rest",_words["city.rest"],
		preload("res://generated/starcity/art/icons/room_bed.svg"),func(): intent.emit("rest",{}))
	bar.add_child(_rest)
	var spacer := Control.new()
	Skylight.fill(spacer)
	bar.add_child(spacer)
	if district.get("invite",{}):
		bar.add_child(Tools.invitation(model,invite_requested.emit))
	if model.has("family"):
		bar.add_child(Tools.star_link(model,func(): intent.emit("star_link",{})))
	if model.can_reply:
		bar.add_child(Tools.mailbox(model,"Letter",func():
			intent.emit("letter" if model.letter or model.sent else "notes",{})))
	bar.add_child(SandboxMenu.trigger(_words["city.menu"],menu_requested.emit))

func _setup_footer() -> void:
	var glass := Skylight.panel(Color(Palette.night(),0.95),0)
	glass.border_width_top = 2
	glass.border_color = Palette.glow()
	$Footer.add_theme_stylebox_override("panel",glass)
	var bar := Skylight.row(Skylight.pad($Footer,40,20),26)
	_footer_row = bar
	var column := Skylight.column(bar,3)
	Skylight.fill(column)
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	_title = Skylight.label("",29,Color.WHITE)
	_note = Skylight.label("",21,Palette.glow())
	_note.name = "PlaceActivity"
	for line in [_title,_note]:
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		column.add_child(line)
	_seat = Skylight.button("",true)
	_seat.name = "FamilySeat"
	_seat.custom_minimum_size = Vector2(192,80)
	Skylight.line_icon(_seat,preload("res://generated/starcity/art/icons/heart.svg"),25)
	_seat.pressed.connect(func(): intent.emit("star_link",{"id":"family"}))
	column.add_child(_seat)
	_seat.hide()
	_work.add_theme_constant_override("separation",10)
	bar.add_child(_work)
	bar.add_child(journal)
	journal.setup(_words,self)
	journal.visible = _shop
	journal.update_till(district.till)
	journal.request.connect(func(verb): intent.emit(verb,{}))
	journal.configured.connect(func(options: Dictionary): intent.emit("shop_configure",options))
	journal.scheduled.connect(func(options: Dictionary): intent.emit("shop_schedule",options))
	_route.custom_minimum_size = Vector2(288,80)
	_route.name = "DistrictGo"
	_route.add_theme_constant_override("icon_max_width",28)
	_route.add_theme_font_size_override("font_size",26)
	_emphasize(_seat,true)
	_route.pressed.connect(_travel)
	bar.add_child(_route)

func _emphasize(button: Button, main: bool) -> void:
	var surface := Palette.gold() if main else Palette.primary()
	var ink := Palette.on_gold() if main else Palette.on_primary()
	for state in ["normal","hover","pressed","hover_pressed","focus"]:
		if state != "focus":
			var face := button.get_theme_stylebox(state) as StyleBoxFlat
			face.bg_color = surface.lerp(ink,0.07 if state != "normal" else 0.0)
		button.add_theme_color_override("font_"+state+"_color" if state != "normal" else "font_color",ink)
		button.add_theme_color_override("icon_"+state+"_color",ink)

func _design(place: Dictionary) -> Dictionary:
	if place.id != "home": return {}
	var room: String = district.home.room if district.place == "home" else "entry"
	return district.home.designs.get(room,{})

func _backdrop(place: Dictionary) -> Texture2D:
	if place.id == "home": return RoomView.picture(district.home.room if district.place=="home" else "entry",_design(place))
	return load(place.background)

func _preview(place: Dictionary) -> void:
	if _selected == place: return
	var changed := not _selected.is_empty()
	_selected = place
	var here: bool = place.id == district.place
	$Scenery.texture = _backdrop(place)
	RoomView.decorate($Scenery,_design(place))
	for child in $People.get_children():
		$People.remove_child(child)
		child.queue_free()
	if place.id == "apartment":
		var panel := Housing.new()
		$People.add_child(panel)
		panel.setup(_words,district.housing,here,place.people,_meet)
		panel.review.connect(_review_lease)
		panel.relocate.connect(_open_buildings)
		panel.inspect.connect(inspect.emit)
	else:
		for person: Dictionary in place.people:
			var visitor := Visitor.new()
			$People.add_child(visitor)
			visitor.setup(person,_words,here,_open_club if person.get("club",false) else _meet)
			visitor.rent_offer.connect(_open_accounts)
			visitor.inquiry.connect(func(id: String): intent.emit("district_inquiry",{"id":id}))
	_title.text = _words["district.here" if here else "district.preview"]+"    /    "+place.name
	_note.text = _words.get("district."+place.id+"_note","")
	if here and place.id=="shop" and _model.day==1: _note.text = _words["district.first"]
	_offer_actions(here,place)
	if here and _model.has("rent_reply"):
		_note.text = _words["rent_accounts."+_model.rent_reply.key].format(_model.rent_reply)
	elif here and place.id == "shop" and district.till.revenue:
		_note.text = _words["shop_journal.daily"].format(district.till)
	elif here and place.id == "shop" and district.time=="09:00" and district.till.last:
		_note.text = _words["shop_journal.last"].format(district.till)
	_listen_to = ""
	var titles := PackedStringArray()
	var public_title := ""
	for event: Dictionary in district.outings:
		if event.place != place.id: continue
		if not event.now:
			if titles.is_empty() and place.id in ["cafe","harbor"]:
				_note.text = _words["out_event.next"].format(event)
			break
		titles.append(event.title)
		if here and _has_notice(place.id) and event.has("speaker") and not event.witnessed:
			_listen_to = event.speaker
			public_title = event.title
	if not titles.is_empty(): _note.text = "　/　".join(titles)
	var title: String = _words["district.move"].format({"place":place.name})
	if here:
		match place.id:
			"shop": title = _words["district.business"]
			"street": title = _words["challenge.title"]
	_route.visible = not here or (place.id=="shop" and _shop) or (place.id=="street" and _table) or _has_notice(place.id)
	if here and _has_notice(place.id): title = _words["out_event.out_"+_notice_key(place.id)]
	_route.text = title
	_route.icon = ICONS[place.id] if here else GO
	if _listen_to:
		var notice := Skylight.button(title)
		notice.name = "ReadNotice"
		notice.add_theme_font_size_override("font_size",21)
		Skylight.line_icon(notice,ICONS[place.id],24)
		notice.pressed.connect(_read_notice.bind(notice))
		_work.add_child(notice)
		_route.text = _words["out_event.listen"]
		if titles.size() > 1: _route.text = _words.get("club.listen_other","{title}").format({"title":public_title})
		_route.icon = ICONS.apartment
	if here and place.id == "street": _route.icon = preload("res://generated/starcity/art/icons/swords.svg")
	if here and district.get("invite",{}).get("status") == "due" and district.invite.here:
		_note.text = _words["invite.waiting"].format(district.invite)
		if place.id == "street": _route.text = _words["invite_panel.join"]
	if changed: _arrange()
	if changed and not get_tree().root.get_meta("reduce_motion",false):
		if _fader: _fader.kill()
		_fader = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fader.tween_property($People,"modulate:a",1.0,0.17).from(0.0)

func preview_place() -> String:
	return _selected.id

func close_preview() -> bool:
	if _selected.id == district.place: return false
	_select_place(district.place)
	return true

func _select_place(id: String) -> void:
	var button := $Places.get_node("Location_"+id) as Button
	button.button_pressed = true
	button.grab_focus()
	for place: Dictionary in district.places:
		if place.id == id: _preview(place)

func _open_outings(source: Button) -> void:
	if not _begin_dialog(source): return
	var agenda := Outings.new()
	_visit_sheet = agenda
	get_parent().add_child(agenda)
	agenda.closed.connect(_close_dialog)
	agenda.preview.connect(func(place: String):
		_calendar_choice = agenda.selected_outing()
		_close_dialog()
		_select_place(place)
		# 只预览地点时保留点选的日期，不能拿同一地点最早的一场替代它。
		if place != district.place and not _calendar_choice.now:
			_note.text = _words["out_event.next"].format(_calendar_choice))
	agenda.setup(_model,_calendar_choice)

func _notice_key(id: String) -> String:
	return "ferry" if id == "harbor" else "counter"

func _has_notice(id: String) -> bool:
	return id in ["harbor","cafe"] and _words.has("out_event."+_notice_key(id))

func _read_notice(source: Button) -> void:
	if not _begin_dialog(source): return
	var bar := ReadingBar.new()
	_visit_sheet = bar
	get_parent().add_child(bar)
	bar.name = "PlaceNotice"
	bar.setup(source.text,_words["dialogue.advance"],false)
	bar.body.text = _words["out_event."+_notice_key(_selected.id)]
	bar.advance.pressed.connect(_close_dialog)
	bar.advance.grab_focus()
	for item in [$Places,$Footer,$Header,$People]: item.hide()

func _offer_actions(here: bool, place: Dictionary) -> void:
	for button in _work.get_children():
		_work.remove_child(button)
		button.queue_free()
	_seat.visible = here and place.id == "shop" and _model.has("family") and _model.family.due
	_route.custom_minimum_size.x = 178 if _seat.visible else 288
	_emphasize(_route,not _seat.visible)
	_title.visible = not _seat.visible
	_note.visible = not _seat.visible
	if not here: return
	var club: Dictionary = _model.get("family",{}).get("club",{})
	if place.id == "cafe" and club.get("here",false):
		var paper := Skylight.button(_words["club.attend" if club.can_attend else "club.read"],true)
		paper.name = "CafeClub"
		Skylight.line_icon(paper,preload("res://generated/starcity/art/icons/heart.svg"),25)
		_emphasize(paper,club.can_attend)
		_emphasize(_route,not club.can_attend)
		paper.pressed.connect(_open_club.bind("family_daughter"))
		_work.add_child(paper)
	if _seat.visible:
		var title: String = _words["link.repair" if "repair" in _model.family.actions else "link.seat"]
		_seat.text = title
		_seat.accessibility_name = title+"   ·   "+_model.family.name
		_seat.tooltip_text = _seat.accessibility_name
	if place.id == "apartment":
		var towers := Skylight.button(_words["buildings_panel.open"])
		towers.name = "OpenBuildings"
		towers.add_theme_font_size_override("font_size",22)
		towers.pressed.connect(_open_buildings.bind(towers))
		_work.add_child(towers)
	if place.id in ["apartment","shop"]:
		if not district.housing.venues.items.is_empty():
			var shops := Skylight.button(_words["venue_panel.open"])
			shops.name = "OpenVenues"
			shops.add_theme_font_size_override("font_size",22)
			shops.pressed.connect(_open_venues.bind(shops))
			_work.add_child(shops)
		var basement := Skylight.button(_words["estate.deck"])
		basement.name = "OpenBasement"
		basement.add_theme_font_size_override("font_size",22)
		basement.pressed.connect(func(): intent.emit("warehouse_open",{}))
		_work.add_child(basement)
	var arrivals: Dictionary = district.get("arrivals",{})
	if place.id == "shop" and int(arrivals.get("recorded",0)) > 0:
		var arrived_count: int = int(arrivals.get("arrived",0))
		var caption: String = _words["inquiry.arrived_count"].format({"count":arrived_count}) if arrived_count > 0 else _words["inquiry.note_count"].format({"count":int(arrivals.get("recorded",0))})
		var notes := Skylight.button(caption,arrived_count > 0)
		notes.name = "ShopArrivals"
		notes.add_theme_font_size_override("font_size",22)
		notes.pressed.connect(func(): intent.emit("district_inquiry",{"id":""}))
		_work.add_child(notes)
	if place.id == "apartment" and not district.housing.accounts.is_empty():
		var caption: String = _words["rent_accounts.open"]
		if district.housing.arrears:
			caption += "  ·  "+_words["rent_accounts.balance"].format({"due":district.housing.arrears})
		var accounts := Skylight.button(caption,district.housing.arrears > 0)
		accounts.name = "RentAccountsOpen"
		accounts.add_theme_font_size_override("font_size",22)
		accounts.pressed.connect(_open_accounts.bind(accounts))
		_work.add_child(accounts)
	for lead: Dictionary in _model.activities:
		if lead.resident or lead.done or (lead.place and lead.place != place.id): continue
		var text: String = _words["district.activity"].format({"title":lead.title,"amount":"%+d" % lead.change})
		if lead.timed and district.next: text += "   →  "+district.next
		var visit := Skylight.button(text)
		visit.name = "Visit_"+lead.id
		visit.add_theme_font_size_override("font_size",19)
		visit.disabled = not lead.available
		visit.tooltip_text = lead.description
		visit.pressed.connect(func(): intent.emit("visit",{"activity":lead.id}))
		_work.add_child(visit)

func _travel() -> void:
	if _selected.id != district.place:
		intent.emit("district_move",{"id":_selected.id})
	elif _listen_to:
		_meet(_listen_to)
	elif _has_notice(_selected.id):
		_read_notice(_route)
	elif _selected.id == "street" and district.get("invite",{}).get("status") == "due" and district.invite.here:
		invite_requested.emit()
	else:
		intent.emit("shop" if _selected.id=="shop" else "challenge",{})

func _open_club(_id: String) -> void:
	intent.emit("star_link",{"id":"club"})

func _meet(id: String) -> void:
	if district.get("invite",{}).get("status") == "due" and district.invite.id == id:
		invite_requested.emit()
		return
	intent.emit("district_meet",{"id":id})

func _begin_dialog(source: Button) -> bool:
	if _lease or _accounts or _visit_sheet: return false
	_origin = source
	focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	return true

func _open_buildings(source: Button, resident: Dictionary = {}) -> void:
	if not _begin_dialog(source): return
	var sheet := BuildingsPanel.new()
	_visit_sheet = sheet
	get_parent().add_child(sheet)
	sheet.setup(_words,district.housing,resident)
	sheet.dismissed.connect(_close_dialog)
	sheet.confirmed.connect(intent.emit)

func _open_venues(source: Button) -> void:
	if not _begin_dialog(source): return
	var sheet := VenuePanel.new()
	_visit_sheet = sheet
	get_parent().add_child(sheet)
	sheet.setup(_words,district.housing.venues)
	sheet.dismissed.connect(_close_dialog)
	sheet.confirmed.connect(intent.emit)

func _open_accounts(source: Button, resident := "") -> void:
	var book: Dictionary = district.housing
	if resident:
		var matches: Array = book.accounts.filter(func(a): return a.id == resident and a.reunion)
		if matches.is_empty(): return
		book = {"accounts":matches,"arrears":matches[0].due}
	if not _begin_dialog(source): return
	_accounts = AccountsPanel.new()
	get_parent().add_child(_accounts)
	_accounts.setup(_words,book)
	_accounts.dismissed.connect(_close_dialog)
	_accounts.confirmed.connect(intent.emit)

func _review_lease(operation: String, terms: Dictionary, source: Button) -> void:
	if not _begin_dialog(source): return
	_lease = LeaseDialog.new()
	get_parent().add_child(_lease)
	_lease.setup(_words,operation,terms,source)
	_lease.dismiss.connect(close_lease)
	_lease.confirm.connect(intent.emit)

func close_lease() -> bool:
	if not _lease and not _accounts and not _visit_sheet: return false
	if _accounts and _accounts.cancel(): return true
	if _visit_sheet and _visit_sheet.has_method("cancel") and _visit_sheet.call("cancel"): return true
	_close_dialog()
	return true

func _close_dialog() -> void:
	var modal: Control = _visit_sheet if _visit_sheet else (_accounts if _accounts else _lease)
	if modal is ReadingBar:
		for item in [$Places,$Footer,$Header,$People]: item.show()
	modal.hide()
	modal.queue_free()
	_visit_sheet = null
	_accounts = null
	_lease = null
	focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	_origin.grab_focus()
	_origin = null

func _arrange() -> void:
	var tall := size.y > size.x*1.05
	_address.visible = not tall
	_rest.visible = not tall or district.next.is_empty()
	_day.visible = not tall
	_day.text = _words["city.day"].format(_model)+"   "+district.weekday
	var mail := _header_row.get_node_or_null("Letter") as Button
	if mail:
		mail.custom_minimum_size.x = 168
		mail.text = mail.accessibility_name
		mail.tooltip_text = ""
	_header_row.add_theme_constant_override("separation",12 if tall else 20)
	# 较长的天数或余额优先占用空隙，始终保留右侧的菜单热区。
	if _header_row.get_combined_minimum_size().x > size.x-52:
		_header_row.add_theme_constant_override("separation",12)
		if _header_row.get_combined_minimum_size().x > size.x-52: _address.hide()
		if _header_row.get_combined_minimum_size().x > size.x-52 and mail:
			mail.custom_minimum_size.x = 72
			mail.text = ""
			mail.tooltip_text = mail.accessibility_name
		if _header_row.get_combined_minimum_size().x > size.x-52: _day.text = district.weekday
	_footer_row.get_child(0).visible = _seat.visible or not tall or not _work.get_child_count()
	_footer_row.add_theme_constant_override("separation",10 if tall or _seat.visible else 26)
	_funds.visible = not tall or size.x > 930
	# 容器要等子控件隐藏后才会缩回最小宽度，避免右上菜单留在屏外。
	$Header.set_deferred("size",Vector2(size.x,100))
	$Footer.size = Vector2(size.x,122)
	$Footer.position = Vector2(0,size.y-122)
	$Places.vertical = not tall
	# 4:3 横屏为房态与住户留出并排宽度，邀请操作无需滚到页脚下方。
	var rail := clampf(size.x-1160.0,280.0,352.0) if _selected.id=="apartment" else 352.0
	if tall:
		$Places.position = Vector2(24,128)
		$Places.size = Vector2(size.x-48,178)
	else:
		var height := minf(760 if district.places.size() > 4 else 588,size.y-262)
		$Places.position = Vector2(size.x-rail-42,(size.y-height)/2.0-10)
		$Places.size = Vector2(rail,height)
	var left := 32.0 if tall else 42.0
	var top := 334.0 if tall else 120.0
	var available := size.x-left-(32.0 if tall else rail+73.0)
	var width := minf(available,1280 if _selected.id=="apartment" else maxf(490,$People.get_child_count()*466))
	$People.position = Vector2(left+(available-width)*0.5,top)
	$People.size = Vector2(width,size.y-top-122)
