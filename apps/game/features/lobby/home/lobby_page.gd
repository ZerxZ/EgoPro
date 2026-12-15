extends "res://generated/egogui/page.gd"

const Nav := preload("res://generated/egogui/navigation_button.gd")
const Options := preload("res://features/lobby/home/options.gd")
var modal: Control
var icon_root: String

func initialize(model: Dictionary) -> void:
	icon_root = model.icons
	mount(model)

func navigation(id: String, caption: String, icon: String, tone: String, run: Callable, hint := "", stack := false) -> Button:
	var btn := Nav.new()
	btn.configure(id,caption,load(icon_root + icon + ".svg"),tone,hint,stack)
	btn.pressed.connect(run)
	canvas.add_child(btn)
	return btn

func send(verb: String, data := {}) -> Callable:
	return func(): intent.emit(verb,data)

func place(id: String, x: float, y: float, w: float, h: float) -> void:
	var item := canvas.get_node(id) as Control
	item.position = Vector2(x,y)
	item.size = Vector2(w,h)

func options(about := false) -> void:
	if is_instance_valid(modal): return
	modal = Options.new()
	canvas.add_child(modal)
	modal.display_changed.connect(func(data: Dictionary): intent.emit("display",data))
	modal.setup(words,about)
	modal.dismiss.connect(close_modal)

func close_modal() -> bool:
	if not is_instance_valid(modal): return false
	if modal.has_method("close_picker") and modal.close_picker(): return true
	var previous := modal.get_meta("previous") as Control if modal.has_meta("previous") else null
	modal.hide()
	modal.queue_free()
	modal = null
	if is_instance_valid(previous): previous.grab_focus()
	return true

func _input(event: InputEvent) -> void:
	if event.is_action_pressed("ui_cancel") and is_instance_valid(modal) and modal.has_meta("previous"):
		get_viewport().set_input_as_handled()
		close_modal()
