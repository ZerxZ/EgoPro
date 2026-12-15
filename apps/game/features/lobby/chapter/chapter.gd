extends ColorRect

const Palette := preload("res://generated/egogui/palette.gd")

signal dismiss
signal play
const Style := preload("res://generated/egogui/skin.gd")

func setup(chapter: Dictionary, words: Dictionary, profile: Dictionary) -> void:
	set_meta("previous",get_viewport().gui_get_focus_owner())
	var paper := Style.sheet()
	paper.set_content_margin_all(24)
	%Page.add_theme_stylebox_override("panel",paper)
	%Harbor.texture = load(chapter.art)
	%Header.add_child(Style.label(words["title.city"],19,Color("afe7ff")))
	%Header.add_child(Style.label(words["title.story"],36,Color.WHITE))
	%Header.add_child(Style.label(words["title.issue"],21,Palette.gold()))

	if profile.is_empty():
		var intro := Style.label(words["chapter.intro"],24,Palette.ink())
		intro.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		intro.custom_minimum_size.y = 165
		%Clues.add_child(intro)
	else:
		var status: String = words[chapter.status].format(chapter)
		if chapter.reply:
			status = words["chapter.receipt"].format(chapter)
		var heading := Style.label(profile.name + "     /     " + status,22,Palette.accent())
		heading.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		%Clues.add_child(heading)
		for lead in chapter.leads:
			_add_lead(lead,words)

	var back := _action("CloseJournal",words["common.back"],false,dismiss.emit)
	var start := _action("OpenStory",words["title.new" if profile.is_empty() else "title.continue"],true,play.emit)
	for button in [back,start]:
		var other: Button = back if button == start else start
		button.focus_next = button.get_path_to(other)
		button.focus_previous = button.focus_next
		button.focus_neighbor_right = button.focus_next
		button.focus_neighbor_left = button.focus_next
		button.focus_neighbor_top = button.get_path_to(button)
		button.focus_neighbor_bottom = button.focus_neighbor_top
	start.grab_focus.call_deferred()

func _add_lead(lead: Dictionary, words: Dictionary) -> void:
	var row := Style.row(%Clues,24)
	var tag := Style.label(words["chapter.found" if lead.found else "chapter.missing"],19,
			Style.BLUE if lead.found else Style.DIM)
	tag.custom_minimum_size = Vector2(108,37)
	tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tag.add_theme_stylebox_override("normal",Style.panel(Color("c2ecff") if lead.found else Color("e1e9f1"),8))
	row.add_child(tag)
	var title := Style.label(lead.title,21,Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.fill(title)
	row.add_child(title)

func _action(id: String, caption: String, primary: bool, run: Callable) -> Button:
	var button := Style.button(caption,primary)
	button.name = id
	button.pressed.connect(run)
	Style.fill(button)
	%Actions.add_child(button)
	return button
