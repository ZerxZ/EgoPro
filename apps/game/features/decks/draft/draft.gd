extends "res://generated/egogui/onboarding_frame.gd"

const Choice = preload("res://features/decks/draft/deck_choice.tscn")

var _decks: Array
var _count_template: String
var _selected: int
var _count: Label
var _detail: Label
var _confirm: Button


func setup(model: Dictionary) -> void:
    var text: Dictionary = model.text
    _decks = model.decks
    _count_template = text["draft.count"]
    var first := 0
    for i in _decks.size():
        var deck: Dictionary = _decks[i]
        var item := Choice.instantiate()
        item.name = "Choice_%d" % i
        %Choices.add_child(item)
        item.setup(deck, i)
        item.pressed.connect(_pick.bind(i))
        if deck.id == model.deck_id:
            first = i
    if model.get("free", false):
        text = text.duplicate()
        for key in ["title", "subtitle", "confirm"]:
            text["draft." + key] = text["loadout." + key]
    _make_footer(text)
    var header := configure_header(text["draft.title"], text["draft.back"], 0 if model.get("free",false) else 2)
    if model.get("free", false):
        var edit := Skylight.button(text["workshop.edit"])
        edit.name = "EditDeck"
        edit.pressed.connect(func(): intent.emit("edit", {"deck_id": _decks[_selected].id}))
        header.add_child(edit)
    _pick(first)
    %Choices.get_child(first).grab_focus.call_deferred()
    _restore_choice(first)


func _restore_choice(first: int) -> void:
    await get_tree().process_frame
    if is_inside_tree():
        %Browse.ensure_control_visible.call_deferred(%Choices.get_child(first))


func _make_footer(text: Dictionary) -> void:
    var bg := Skylight.panel(Color("f3fbfffa"), 16)
    bg.content_margin_left = 28
    bg.content_margin_right = 28
    bg.content_margin_top = 18
    bg.content_margin_bottom = 20
    bg.border_width_left = 8
    bg.border_color = Color("38bdf8")
    %Summary.add_theme_stylebox_override("panel", bg)
    var head := HBoxContainer.new()
    head.add_theme_constant_override("separation", 20)
    %Brief.add_child(head)
    _count = Skylight.label("", 23, Color("056196"))
    head.add_child(_count)
    var guide := Skylight.label(text["draft.subtitle"], 21, Color("3e627d"))
    guide.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    guide.size_flags_horizontal = SIZE_EXPAND_FILL
    head.add_child(guide)
    _detail = Skylight.label("", 25)
    _detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    _detail.custom_minimum_size.y = 76
    %Brief.add_child(_detail)
    _confirm = Skylight.button(text["draft.confirm"], true)
    _confirm.name = "ConfirmDeck"
    _confirm.custom_minimum_size = Vector2(250, 80)
    _confirm.size_flags_vertical = SIZE_SHRINK_CENTER
    _confirm.pressed.connect(_submit)
    %Layout.add_child(_confirm)


func _pick(index: int) -> void:
    _selected = index
    for i in _decks.size():
        %Choices.get_child(i).select(i == _selected)
    var deck: Dictionary = _decks[index]
    _count.text = _count_template.format({"main": deck.main_count, "extra": deck.extra_count})
    _detail.text = deck.description
    var style := %Summary.get_theme_stylebox("panel") as StyleBoxFlat
    style.border_color = Color.from_string(deck.accent, Color("69a5d3"))


func _submit() -> void:
    intent.emit("choose", {"deck_id": _decks[_selected].id})


func _adapt(tall: bool) -> void:
    %Choices.columns = (2 if _decks.size() > 3 else 1) if tall else (4 if _decks.size() > 6 else 3)
    %Layout.vertical = tall
    for item in %Choices.get_children():
        item.custom_minimum_size.y = (210 if tall else 178) if _decks.size() > 3 else 0
        item.set_vertical_list(tall and _decks.size() <= 3)
