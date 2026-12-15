extends "res://generated/egogui/onboarding_frame.gd"

const GENDERS := ["male", "female", "futanari", "genderless"]

@onready var editor: LineEdit = %NameField
var _buttons: Dictionary = {}
var _gender: String
var _next: Button


func setup(model: Dictionary) -> void:
    var text: Dictionary = model.text
    _make_pass(text)
    _make_fields(text, model.name)
    _select(model.gender if model.gender in GENDERS else GENDERS[0])
    configure_header(text["register.title"], text["register.back"], 1)
    set_process(false)
    if OS.has_feature("mobile"):
        editor.editing_toggled.connect(_toggle_keyboard)
    _buttons[_gender].grab_focus.call_deferred()


func _toggle_keyboard(editing: bool) -> void:
    set_process(editing)
    if not editing:
        frame.position.y = 0


func _process(_delta: float) -> void:
    # The keyboard reports physical pixels and animates independently of the IME.
    var height := DisplayServer.virtual_keyboard_get_height()
    if height <= 0:
        frame.position.y = 0
        return
    var bottom := float(DisplayServer.window_get_size().y - height)
    var local_bottom := get_screen_transform().affine_inverse() * Vector2(0, bottom)
    var from_field := get_global_transform().affine_inverse() * editor.get_global_transform()
    var field_end := (from_field * editor.size).y - frame.position.y
    frame.position.y = minf(0, local_bottom.y - field_end - 20)


func _make_pass(text: Dictionary) -> void:
    var paper := Skylight.sheet()
    paper.shadow_color = Color("0d244754")
    paper.shadow_size = 24
    paper.shadow_offset = Vector2(0, 9)
    paper.set_content_margin_all(8)
    %Pass.add_theme_stylebox_override("panel", paper)
    var ink := Skylight.panel(Palette.deep(), 18)
    ink.set_content_margin_all(34)
    ink.border_color = Palette.primary()
    ink.border_width_bottom = 8
    %Seal.add_theme_stylebox_override("panel", ink)
    var badge := Skylight.label(text["register.badge"], 25, Color.WHITE)
    badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    %Band.add_child(badge)
    %Band.move_child(badge, 0)
    var stamp := Skylight.label(text["register.issue"], 21, Palette.glow())
    stamp.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    %Band.add_child(stamp)
    %Emblem.resized.connect(%Emblem.queue_redraw)


func _make_fields(text: Dictionary, initial_name: String) -> void:
    var greeting := Skylight.label(text["register.greeting"], 35, Palette.ink())
    %Fields.add_child(greeting)
    %Fields.move_child(greeting, 0)
    editor.text = initial_name
    editor.placeholder_text = text["register.hint"]
    editor.add_theme_color_override("font_color", Palette.ink())
    editor.add_theme_color_override("caret_color", Palette.accent())
    editor.add_theme_color_override("selection_color", Palette.primary())
    editor.add_theme_color_override("font_selected_color", Palette.on_primary())
    editor.add_theme_color_override("font_placeholder_color", Palette.muted())
    var normal := Skylight.panel(Palette.paper(), 8)
    normal.set_border_width_all(2)
    normal.content_margin_left = 20
    normal.content_margin_right = 20
    normal.border_color = Palette.primary()
    editor.add_theme_stylebox_override("normal", normal)
    var focus := Skylight.panel(Color.TRANSPARENT, 10)
    focus.set_border_width_all(3)
    focus.border_color = Palette.accent()
    editor.add_theme_stylebox_override("focus", focus)
    var caption := Skylight.label(text["register.gender"], 23, Palette.muted())
    caption.custom_minimum_size.y = 48
    caption.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
    %Fields.add_child(caption)
    var choices := HBoxContainer.new()
    choices.add_theme_constant_override("separation", 10)
    %Fields.add_child(choices)
    for value in GENDERS:
        var button := Skylight.button(text["register." + value])
        button.name = "Gender_" + value
        button.custom_minimum_size = Vector2(112, 62)
        button.size_flags_horizontal = SIZE_EXPAND_FILL
        button.add_theme_font_size_override("font_size", 23)
        button.pressed.connect(_select.bind(value))
        choices.add_child(button)
        _buttons[value] = button
    var space := Control.new()
    space.custom_minimum_size.y = 8
    %Fields.add_child(space)
    _next = Skylight.button(text["register.next"], true)
    _next.name = "Continue"
    _next.custom_minimum_size = Vector2(0, 76)
    _next.pressed.connect(_submit)
    %Fields.add_child(_next)
    editor.text_changed.connect(_refresh_button)
    editor.text_submitted.connect(func(_value: String) -> void: _next.grab_focus())
    _refresh_button(editor.text)


func _select(value: String) -> void:
    _gender = value
    for key in _buttons:
        var active: bool = key == value
        var button: Button = _buttons[key]
        var style := Skylight.panel(Palette.primary() if active else Palette.paper(), 12)
        style.border_color = Palette.accent() if active else Palette.muted()
        style.set_border_width_all(2)
        button.add_theme_stylebox_override("normal", style)
        var hover: StyleBoxFlat = style.duplicate()
        hover.bg_color = hover.bg_color.lightened(0.10)
        button.add_theme_stylebox_override("hover", hover)
        var fg := Palette.on_primary() if active else Palette.ink()
        button.add_theme_color_override("font_color", fg)
        button.add_theme_color_override("font_hover_color", fg)
        button.add_theme_color_override("font_focus_color", fg)


func _refresh_button(value: String) -> void:
    _next.disabled = value.strip_edges().is_empty()


func _submit() -> void:
    intent.emit("register", {"name": editor.text.strip_edges(), "gender": _gender})


func _adapt(tall: bool) -> void:
    %Layout.vertical = tall
    %Seal.custom_minimum_size = Vector2(0, 390) if tall else Vector2(365, 530)
    %Pass.custom_minimum_size.x = 740 if tall else 1080
