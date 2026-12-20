extends Control

## 201 的移动与物品提交给世界。看空房和拜访只移动镜头，不改变玩家家中的状态。
signal intent(action: String, data: Dictionary)
signal dismiss
signal browse
signal invite_requested
const Rail := preload("room_rail.gd")
const Design := preload("room_designer.gd")
const Activity := preload("room_activity.gd")
const View := preload("room_view.gd")
const Visitor := preload("street_visitor.gd")
const Journal := preload("../booster/journal_button.gd")
const Housemates := preload("housemate_panel.gd")
const HousemateTalk := preload("housemate_talk.gd")

var journal: Button
var _hud := preload("room_hud.gd").new()
var _view: View
var _rail: Rail
var _activity: Control
var _source: Control
var _model: Dictionary
var _words: Dictionary
var _home: Dictionary
var _unit: Dictionary
var _host: Dictionary
var _room: String

func setup(model: Dictionary, unit := {}, host := {}) -> void:
	_model = model
	_words = model.text
	_home = model.district.home
	_unit = unit
	_host = host
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_hud)
	_hud.setup(model,unit.is_empty())
	_hud.leave.connect(dismiss.emit)
	_hud.mail.connect(_letter)
	_hud.invite_requested.connect(invite_requested.emit)
	_hud.link_requested.connect(_send.bind("star_link",""))
	_hud.rails_changed.connect(_display_rails)
	_show(_home.room if unit.is_empty() else ("entry" if host.is_empty() else "lounge"))

func panorama() -> bool:
	return _unit.is_empty() and not _hud.rails_visible

func guest() -> String:
	return _host.get("id","")

func _show(room: String) -> void:
	if _view:
		_view.hide()
		_view.queue_free()
		_rail.hide()
		_rail.queue_free()
	if _unit.is_empty() and not _bedroom_owner(room).is_empty():
		room = _home.bedroom
	_room = room
	_view = View.new()
	add_child(_view)
	move_child(_view,0)
	_view.setup(room,_model.district.next.is_empty(),_design(room))
	var present := _room_housemates(room)
	_add_daughter(present,room)
	if not present.is_empty():
		_view.show_housemates(present,_words,_open_talk,_hud.rails_visible)
	_rail = Rail.new()
	add_child(_rail)
	_rail.setup()
	_navigation()
	_display_rails(_hud.rails_visible)
	var address: String = _words["flat.my_home"]
	if not _unit.is_empty():
		address = _words["flat.layout"].format({"suite":_unit.address}) if _host.is_empty() else _words["flat.guest"].format({"suite":_unit.address,"host":_host.name})
	_hud.location(address+"   /   "+_title(room))
	var life: Dictionary = _model.get("family",{}).get("life",{})
	if _unit.is_empty() and life.get("here",false) and life.location == room:
		if _model.family.get("club",{}).get("can_reply",false):
			_rail.action("FamilyClub",_words["club.open"],"book-open",_send.bind("star_link","club"))
		var family_label: String = _words["life.visit."+life.topic] if not life.joined else _words["life.visit.done"]
		_rail.action("FamilyTogether",family_label,"heart",_send.bind("star_link","week"))
		if _model.family.get("first_card",{}).get("can_share",false):
			_rail.action("FamilyCards",_words["first_card.open"],"book-open",_send.bind("star_link","card"))
		elif _model.family.has("deck"):
			var key := "family_deck.play" if _model.family.deck.day else "family_deck.open"
			_rail.action("FamilyDeck",_words[key],"swords",_send.bind("star_link","deck"))
	match room:
		"corridor": _corridor()
		"entry": _common()
		"lounge":
			_door("entry",.94,.55,.13)
			_door("kitchen",.195,.35,.23)
			if not _host.is_empty(): _greet()
			elif _unit.is_empty(): _lounge()
		"kitchen":
			_door("entry",.94,.46,.12)
			if _unit.is_empty(): _kitchen()
		"bath":
			_door("entry",.93,.53,.14)
			if _unit.is_empty(): _bath()
		"cards":
			_door("entry",.94,.47,.12)
			if _unit.is_empty(): _cards()
		_:
			_door("corridor",.944,.51,.11)
			_bedroom()
	if _unit.is_empty() and _bedroom_owner(room).is_empty():
		var items: Array = _design(room).get("items",[])
		for i in items.size():
			var item: Dictionary = items[i]
			if item.has("memory"):
				var key := "Recall_"+str(item.id).get_slice(".",1)+"_"+str(i)
				_view.mark_memory(key,_words["decor."+item.id],item,_send.bind("star_link",item.memory.section))
		_rail.action("Decorate",_words["decor.edit"],"layers",_open.bind("design"))
		if _changed("designs"): _hud.say(_words["decor.saved"])
	if _unit.is_empty(): _announce_housemate_change()
	if not _unit.is_empty() and _host.is_empty() and _words.has("flat.tour_"+room):
		_hud.say(_words["flat.tour_"+room])
	_focus_navigation.call_deferred()

func _add_daughter(present: Array, room: String) -> void:
	# 与室友共用站位，不进入室友名册或交谈记录。
	if not _unit.is_empty() or not _model.has("family"): return
	var family: Dictionary = _model.family
	var life: Dictionary = family.get("life",{})
	var breakfast: bool = room == "kitchen" and "draw" in family.actions
	if not breakfast and not (life.get("here",false) and life.location == room): return
	var face := "normal"
	if not breakfast:
		if family.stage == "missed" and _model.day == family.start_day+7: face = "sad"
		elif life.joined: face = "smile"
		elif room == "cards": face = "excited"
		elif room == "lounge": face = "smile"
	present.append({
		"id":"@daughter", "name":family.name, "portrait":family.portraits.get(face,family.portrait),
		"hint":_words["link.meet"].format(family), "role":_words["link.child"],
		"open":_send.bind("star_link","family" if breakfast else "week")
	})

func _focus_navigation() -> void:
	# 首醒和换房后给手柄一个不耗时的落点，不抢对话、邀约或营业簿的焦点。
	if not is_visible_in_tree() or get_viewport().gui_get_focus_owner(): return
	var target := find_child("ExploreDistrict" if _hud.rails_visible else "Panels",true,false) as Button
	if target and target.is_visible_in_tree() and target.get_focus_mode_with_override() != Control.FOCUS_NONE:
		target.grab_focus()

func _design(id: String) -> Dictionary:
	if _unit.is_empty(): return _home.designs.get(id,{})
	var style: String = _unit.get("style","")
	if style.is_empty(): return {}
	var decor: Dictionary = preload("suite_preview.gd").style_design(style)
	if id.begins_with("bedroom"): return decor
	return {"light":decor.light,"items":decor.items if id == "lounge" else []}

func _title(id: String, fallback := "") -> String:
	var owner := _bedroom_owner(id)
	if not owner.is_empty(): return _mate_text("bedroom_of",owner)
	var title: String = _design(id).get("title","")
	if not title.is_empty(): return title
	return _words["flat."+id] if fallback.is_empty() else fallback

func _display_rails(shown: bool) -> void:
	_rail.visible = shown
	_view.panorama(not shown)

func _navigation() -> void:
	var own := _unit.is_empty()
	if not _host.is_empty():
		for id in ["lounge","entry"]:
			_rail.room(id,_words["flat."+id],id==_room,_enter.bind(id))
		return
	var bed: String = _home.bedroom if own else _home.bedrooms[0]
	if _room == "corridor" or (_room in _home.bedrooms and _room != bed):
		for id: String in _home.bedrooms:
			var owner := _bedroom_owner(id)
			if not owner.is_empty():
				_rail.room(id,_title(id),false,Callable(),{},true,_mate_text("private_door",owner))
			else:
				_rail.room(id,_title(id),id==_room,_walk.bind(id),_design(id))
		_rail.room("entry",_title("entry",_words["flat.sharedwing"]),false,_walk.bind("entry"),_design("entry"))
	else:
		for id: String in [bed,"lounge","kitchen","bath","cards","entry","corridor"]:
			var label: String = _words["flat.my_bed"] if id==bed and own else _words["flat."+id]
			_rail.room(id,_title(id,label),id==_room,_walk.bind(id),_design(id))
	if _room == "entry" and own:
		_rail.action("Down",_words["district.downstairs"],"store",_send.bind("district_move","shop"))
	if _room in ["entry","corridor"] and own:
		_rail.action("OpenBasement",_words["estate.deck"],"package",func(): intent.emit("warehouse_open",{}))
	if own: _rail.outside(_words["room.out"],browse.emit)

func _walk(id: String) -> void:
	if _unit.is_empty():
		var owner := _bedroom_owner(id)
		if not owner.is_empty():
			_hud.say(_mate_text("private_door",owner))
			return
		_send("home_walk",id)
	else: _enter(id)

func _action(key: String, title: String, icon: String, area: Rect2, point: Vector2, activate: Callable) -> void:
	_view.mark(key,title,icon,area,point,activate)
	_rail.action("Action_"+key,title,icon,activate)

func _open(key: String) -> void:
	if _activity: return
	if key == "design" and (not _unit.is_empty() or not _bedroom_owner(_room).is_empty()): return
	if key == "housemates" and (not _unit.is_empty() or not _home.has("housemates")): return
	_source = get_viewport().gui_get_focus_owner()
	if key == "design": _activity = preload("room_designer.tscn").instantiate()
	elif key == "housemates": _activity = Housemates.new()
	else: _activity = Activity.new()
	add_child(_activity)
	for control: Control in [_hud,_rail,_view]:
		control.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_hud.hide()
	_rail.hide()
	_view.hints(false)
	_activity.closed.connect(close_activity)
	if _activity is Design:
		_activity.apply_design.connect(func(data: Dictionary): intent.emit("home_decorate",data))
		_activity.setup(_model)
	elif _activity is Housemates:
		_activity.chosen.connect(_send)
		_activity.setup(_model)
	else:
		_activity.chosen.connect(_send)
		_activity.setup(key,_model)

func _open_talk(mate_id: String) -> void:
	if _activity or not _unit.is_empty(): return
	var present := _room_housemates(_room)
	if present.is_empty(): return
	_source = get_viewport().gui_get_focus_owner()
	_activity = HousemateTalk.new()
	add_child(_activity)
	for control: Control in [_hud,_rail,_view]:
		control.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_hud.hide()
	_rail.hide()
	_view.hints(false)
	_view.focus_housemate(mate_id)
	_activity.closed.connect(close_activity)
	_activity.speaker_changed.connect(_view.focus_housemate)
	_activity.chat_completed.connect(func(id: String): _send("home_chat",id))
	_activity.setup(present,mate_id,_words)

func close_activity() -> bool:
	if not _activity: return false
	if _activity.has_method("cancel") and _activity.cancel(): return true
	_view.focus_housemate("")
	_activity.hide()
	_activity.queue_free()
	_activity = null
	for control: Control in [_hud,_rail,_view]:
		control.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_hud.show()
	_rail.visible = _hud.rails_visible
	_view.hints(true)
	if is_instance_valid(_source): _source.grab_focus()
	return true

func _enter(id: String) -> void:
	if _unit.is_empty():
		var owner := _bedroom_owner(id)
		if not owner.is_empty():
			_hud.say(_mate_text("private_door",owner))
			return
		intent.emit("home_room",{"id":id})
	elif _host.is_empty() or id in ["entry","lounge"]: _show(id)
	else: _hud.say(_words["flat.private_door"])

func _door(id: String, x: float, y: float, width: float, label := "") -> View.Hotspot:
	var title := _title(id,label)
	var blocked := (not _host.is_empty() and id not in ["entry","lounge"]) or (_unit.is_empty() and not _bedroom_owner(id).is_empty())
	var area := Rect2(x-width/2,.18,width,.61)
	return _view.mark("Door_"+id,title,"shield" if blocked else "chevron-right",area,Vector2(x,y),_enter.bind(id))

func _corridor() -> void:
	# 远处的门更窄，交错放置门牌，避免遮住相邻把手。
	var x := [.178,.331,.402,.598,.669,.822]
	var widths := [.17,.078,.052,.052,.078,.17]
	var y := [.133,.48,.46,.46,.48,.133]
	for i in _home.bedrooms.size():
		var id: String = _home.bedrooms[i]
		var owner := _bedroom_owner(id)
		var title: String = _mate_text("bedroom_of",owner) if not owner.is_empty() else (_words["flat.my_bed"] if _unit.is_empty() and id==_home.bedroom else _words["flat."+id])
		var door := _door(id,x[i],y[i],widths[i],title)
		door.number_door(i+1,_unit.is_empty() and id==_home.bedroom,not owner.is_empty())
	_door("entry",.5,.765,.14,_words["flat.sharedwing"])

func _common() -> void:
	_door("bath",.123,.54,.174)
	_door("kitchen",.342,.54,.19)
	_door("lounge",.634,.54,.242)
	_door("cards",.888,.54,.178)
	_view.mark("Door_corridor",_title("corridor"),"arrow-left-right",Rect2(.21,.81,.27,.18),
		Vector2(.35,.9),_enter.bind("corridor"))
	if _unit.is_empty():
		_view.mark("Downstairs",_words["district.downstairs"],"store",Rect2(.5,.81,.3,.18),
			Vector2(.65,.9),_send.bind("district_move","shop"))

func _bedroom() -> void:
	if _unit.is_empty() and not _bedroom_owner(_room).is_empty(): return
	var scene := View.layout(_room,_design(_room))
	var mine: bool = _home.bedroom == _room
	if _unit.is_empty():
		_action("Computer",_words["room.pc"],"room_laptop",Rect2(.63,.445,.255,.32),Vector2(.748,.612),_open.bind("pc"))
		if scene == "bedroom":
			_action("Diary",_words["room.diary"],"book-open",Rect2(.538,.775,.214,.19),Vector2(.65,.86),_open.bind("diary"))
		else: _rail.action("Diary",_words["room.diary"],"book-open",_open.bind("diary"))
		if scene == "bedroom" and _model.can_reply:
			var mail: String = _model.mail_key if _model.sent else "flat.letter"
			_view.mark("Envelope",_words[mail],"room_mail",Rect2(.754,.785,.236,.21),Vector2(.84,.9),_letter)
		if mine and _model.get("morning",false): _wake()
		elif mine and _changed("bedroom"): _hud.say(_words["flat.sleep_here"])
	_action("Window",_words["flat.more"],"eye",Rect2(.38,.19,.26,.32),
		Vector2(.595,.36),_hud.say.bind(_words["flat."+scene+"_note"]))
	if _unit.is_empty():
		_action("Bed",_words["flat.bed" if mine else "flat.claim"],"room_bed",Rect2(.01,.53,.36,.45),
			Vector2(.185,.74),_send.bind("rest","") if mine else _send.bind("home_do","claim"))

func _changed(field: String) -> bool:
	var prior: Dictionary = _model.get("previous_home",{})
	return prior.has(field) and prior[field] != _home[field]

func _wake() -> void:
	var district: Dictionary = _model.district
	var lines := PackedStringArray()
	if district.time == "09:00":
		if _model.get("new_mail",false): lines.append(_words["letter.delivered"])
		if _model.day==1: lines.append(_words["flat.first"])
		if district.housing.all_yesterday: lines.append(_words["flat.rent"].format({"yesterday":district.housing.all_yesterday}))
		var income: int = district.housing.venues.yesterday
		if income: lines.append(_words["neighbor.income"].format({"income":income}))
		if district.till.last: lines.append(_words["flat.till"].format(district.till))
	if not lines.is_empty(): _hud.say("   ·   ".join(lines))

func _bath() -> void:
	_action("Sink",_words["flat.clean" if _home.washed else "flat.wash"],"room_wash",Rect2(.11,.38,.28,.53),
		Vector2(.32,.68),_hud.say.bind(_words["flat.washed"]) if _home.washed else _send.bind("home_do","wash"))
	_action("Bath",_words["room.fresh" if _home.bathed else "flat.shower"],"room_bathtub",Rect2(.395,.38,.43,.53),
		Vector2(.655,.69),_hud.say.bind(_words["flat.bathed"]) if _home.bathed else _send.bind("home_do","bathe"))
	if _changed("washed") or _changed("bathed"): _hud.say(_words["flat.bathed" if _home.bathed else "flat.washed"])

func _kitchen() -> void:
	if _model.has("family") and _model.family.stage == "breakfast":
		_rail.action("FamilyBreakfast",_words["link.breakfast"],"heart",_send.bind("star_link","family"))
	var meal: String = _home.meal
	var label: String = _words["room."+meal] if meal else _words["room.cook"]
	_action("Plate",label,"room_cook",Rect2(.125,.67,.35,.32),Vector2(.26,.79),
		_hud.say.bind(_words["room.made_"+meal]) if meal else _open.bind("cook"))
	var empty: bool = _home.cocoa == "empty"
	var title: String = _words["flat.brew" if empty else ("flat.prepared" if _home.cocoa=="packed" else "flat.pour")]
	_action("Flask",title,"room_cocoa",Rect2(.48,.39,.36,.585),Vector2(.59,.67),
		_send.bind("home_do","brew") if empty else _hud.say.bind(_words["flat."+_home.cocoa]))
	if _changed("cocoa"): _hud.say(_words["flat."+_home.cocoa])
	elif meal and _changed("meal"): _hud.say(_words["room.made_"+meal])

func _cards() -> void:
	if _model.has("challenge"):
		_action("Binders",_words["flat.edit"],"pencil",Rect2(.21,.138,.605,.535),Vector2(.38,.4),_send.bind("deck_room",""))
		_action("Table",_words["flat.invite"].format(_model),"swords",Rect2(.36,.69,.542,.30),
			Vector2(.55,.79),_send.bind("challenge",""))
	_action("Deck",_words["flat.deck"],"square-stack",Rect2(.08,.69,.27,.3),
		Vector2(.216,.89),_send.bind("practice",""))

func _lounge() -> void:
	if _model.has("family"):
		var title: String = _words["link.album" if _model.family.memory else "link.home"]
		_rail.action("FamilyDesk",title,"book-open",_send.bind("star_link","album"))
	_action("TV",_words["room.tv"],"room_television",Rect2(.71,.232,.17,.415),Vector2(.802,.44),_open.bind("tv"))
	if _model.district.next:
		_action("Sofa",_words["room.sit"].format(_model.district),"fast-forward",Rect2(0,.54,.37,.45),
			Vector2(.2,.72),_send.bind("district_wait",""))
	else: _rail.action("Sleep",_words["flat.turnin"],"home",_send.bind("rest",""))
	if _unit.is_empty() and _home.has("housemates"):
		var button := _rail.action("Housemates",_mate_text("entry"),"users",_open.bind("housemates"))
		var living := _housemates().filter(func(mate): return not str(mate.get("bedroom","")).is_empty()).size()
		if living > 0: button.tooltip_text = _mate_text("entry_tip",{"count":living})
	if not _model.has("pack_name"): return
	journal = Journal.new()
	add_child(journal)
	journal.hide()
	journal.setup(_words,self)
	journal.update_till(_model.district.till)
	journal.request.connect(func(verb): intent.emit(verb,{}))
	journal.configured.connect(func(data: Dictionary): intent.emit("shop_configure",data))
	journal.scheduled.connect(func(data: Dictionary): intent.emit("shop_schedule",data))
	_action("Ledger",_words["flat.book"],"book-open",Rect2(.42,.625,.3,.305),
		Vector2(.536,.78),_send.bind("shop_journal",""))

func _greet() -> void:
	_view.show_actor(_host.portrait)
	var caption: String = _words["flat.guest_done"] if _host.done else Visitor.activity_text(_host,_words)
	_action("Talk_"+_host.id,caption,"users",Rect2(.305,.09,.39,.91),Vector2(.5,.845),
		_send.bind("district_meet",_host.id) if _host.available else _hud.say.bind(caption))

func _letter() -> void:
	_send("letter" if _model.letter or _model.sent else "notes","")

func _housemates() -> Array:
	if not _unit.is_empty(): return []
	return _home.get("housemates",[])

func _bedroom_owner(room_id: String) -> Dictionary:
	if not _unit.is_empty() or room_id.is_empty(): return {}
	for mate: Dictionary in _housemates():
		if str(mate.get("bedroom","")) == room_id: return mate
	return {}

func _room_housemates(room_id: String) -> Array:
	if not _unit.is_empty(): return []
	var result: Array = []
	for mate: Dictionary in _housemates():
		if not str(mate.get("bedroom","")).is_empty() and str(mate.get("room","")) == room_id:
			result.append(mate)
	return result

func _announce_housemate_change() -> void:
	var prior: Dictionary = _model.get("previous_home",{})
	if not prior.has("housemates") or not _home.has("housemates"): return
	var before := {}
	for item: Dictionary in prior.get("housemates",[]):
		var bed := str(item.get("bedroom",""))
		if not bed.is_empty(): before[str(item.get("id",""))] = item
	var after := {}
	for item: Dictionary in _home.get("housemates",[]):
		var bed := str(item.get("bedroom",""))
		if not bed.is_empty(): after[str(item.get("id",""))] = item
	for id: String in after:
		if not before.has(id):
			var mate: Dictionary = after[id]
			_hud.say(_mate_text("invited_toast",{
				"name":str(mate.get("name","")),
				"room":str(_words.get("flat."+str(mate.get("bedroom","")),""))
			}))
			return
	for id: String in before:
		if not after.has(id):
			var old_mate: Dictionary = before[id]
			_hud.say(_mate_text("farewell_toast",{"name":str(old_mate.get("name",""))}))
			return

func _mate_text(key: String, params := {}) -> String:
	var raw := str(_words.get("housemates."+key,""))
	return raw if params.is_empty() else raw.format(params)

func _send(action: String, id: String) -> void:
	intent.emit(action,{"id":id} if id else {})
