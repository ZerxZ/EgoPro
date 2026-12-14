extends "res://features/lobby/home/lobby_page.gd"

var _logo: TextureRect

func setup(model: Dictionary) -> void:
	initialize(model)
	var surface := Button.new()
	surface.name = "Tap"
	surface.flat = true
	surface.focus_mode = Control.FOCUS_NONE
	surface.pressed.connect(send("enter"))
	for state in ["hover","normal","pressed"]:
		surface.add_theme_stylebox_override(state,StyleBoxEmpty.new())
	canvas.add_child(surface)
	surface.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_logo = TextureRect.new()
	_logo.texture = load(model.logo)
	_logo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_logo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_logo.mouse_filter = MOUSE_FILTER_IGNORE
	canvas.add_child(_logo)
	navigation("Brand",words["home.brand"],"gem","navy",options.bind(true))
	navigation("About",words["home.about"],"info","navy",options.bind(true))
	navigation("Settings",words["home.settings"],"settings","sky",options)
	var enter := navigation("Enter",words["home.enter"],"play","sky",send("enter"))
	enter.grab_focus.call_deferred()
	adapt()

func adapt() -> void:
	if not _logo: return
	var sheet := canvas.size
	place("Brand",30,24,224,52)
	place("Settings",sheet.x-175,24,145,52)
	place("Enter",sheet.x/2-168,sheet.y*0.75,336,70)
	place("About",30,sheet.y-78,186,52)
	_logo.size = Vector2(minf(sheet.x*1.03,1040),sheet.y*0.65)
	_logo.position = Vector2((sheet.x-_logo.size.x)*0.5,sheet.y*0.09)
