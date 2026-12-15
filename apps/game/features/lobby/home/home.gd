extends "res://features/lobby/home/lobby_page.gd"

const Chapter := preload("res://features/lobby/chapter/chapter.tscn")
const Stage := preload("res://features/lobby/cast/stage.tscn")
const Picker := preload("res://features/lobby/cast/picker.tscn")
const Layout := preload("res://features/lobby/home/home_layout.gd")

const Dock := preload("home_dock.gd")
const Cards := preload("home_cards.gd")

var _model: Dictionary
var _ready_for_layout := false
var _stage: Control
var _dialogue: Button

func setup(model: Dictionary) -> void:
	initialize(model)
	_model = model
	_stage = Stage.instantiate()
	canvas.add_child(_stage)
	_stage.setup(model.residents,model.cast)
	_stage.talk.connect(func(id: String): intent.emit("talk",{"id":id}))
	_stage.changed.connect(_change_cast)
	_header(model)
	_actions(model)
	_dock()
	var status: String = words[model.chapter.status].format(model.chapter)
	Cards.chapter(canvas,words["home.updates"],status,model.chapter.art,_chapter)
	_speaker(model)
	_ready_for_layout = true
	adapt()

func _header(model: Dictionary) -> void:
	var profile: Dictionary = model.current
	if profile.is_empty():
		navigation("Profile",words["home.anon"],"users","navy",send("new"),words["home.create"])
	else:
		var identity := profile.duplicate()
		identity.gender = words["register." + profile.gender]
		navigation("Profile",profile.name,"users","navy",send("profiles"),words["home.slot"].format(identity))
	navigation("Count",words["home.cards"].format({"count":model.cards}),"square-stack","navy",send("practice"))
	navigation("Decks",words["home.decks"].format({"count":model.decks}),"layers","navy",send("loadout"))
	navigation("Reload",words["home.refresh"],"refresh-cw","sky",send("reload"))
	navigation("Settings",words["home.settings"],"settings","sky",options)
	navigation("About",words["home.short_about"],"info","white",options.bind(true))
	canvas.get_node("Settings").tooltip_text = words["home.settings_title"]

func _actions(model: Dictionary) -> void:
	var profile: Dictionary = model.current
	var primary: Button
	if profile.is_empty():
		primary = Cards.story(canvas,"New",words["home.new"],words["home.chapter"],send("new"))
	else:
		primary = Cards.story(canvas,"Resume",words["home.resume"],words["home.mission"].format(profile),send("resume",{"id":profile.id}))
		navigation("New",words["home.again"],"pencil","white",send("new"))
	primary.grab_focus.call_deferred()

func _dock() -> void:
	var swap := Callable() if _model.residents.is_empty() else _picker
	Dock.mount(canvas,words,[send("loadout"),send("practice"),send("duel"),send("arena"),swap,send("profiles")])
	canvas.get_node("Loadout").tooltip_text = _model.deck
	canvas.get_node("Swap").tooltip_text = words["home.swap"]

func _speaker(model: Dictionary) -> void:
	if model.cast.is_empty(): return
	var id: String = model.cast[model.cast.size() >> 1]
	var member: Dictionary = model.residents.filter(func(x): return x.id == id)[0]
	var talk := send("group") if model.group else send("talk",{"id":id})
	var headline: String = member.family + "   /   " + words["home.chat"] if model.group else member.name
	_dialogue = Cards.greeting(canvas,headline,member.greeting,talk)
	_dialogue.tooltip_text = words["home.tap"]

func _change_cast(ids: Array) -> void:
	if is_instance_valid(modal): close_modal()
	intent.emit("cast",{"ids":",".join(ids)})

func refresh(change: Dictionary) -> void:
	if change.refresh != "cast": return
	_model.cast = change.cast
	_model.group = change.group
	_stage.set_members(change.cast)
	if is_instance_valid(_dialogue):
		canvas.remove_child(_dialogue)
		_dialogue.queue_free()
		_dialogue = null
	_speaker(_model)
	adapt()

func _chapter() -> void:
	if is_instance_valid(modal): return
	modal = Chapter.instantiate()
	canvas.add_child(modal)
	modal.dismiss.connect(close_modal)
	var current: Dictionary = _model.current
	var play := send("new") if current.is_empty() else send("resume",{"id": current.id})
	modal.play.connect(play)
	modal.setup(_model.chapter,words,current)

func _picker() -> void:
	if is_instance_valid(modal): return
	modal = Picker.instantiate()
	canvas.add_child(modal)
	modal.confirmed.connect(_change_cast)
	modal.cancelled.connect(close_modal)
	modal.setup(_model.residents,_model.cast,words)

func adapt() -> void:
	if not _ready_for_layout: return
	Layout.position_controls(canvas.size,tall,place,_stage,not _model.current.is_empty(),_dialogue != null)
