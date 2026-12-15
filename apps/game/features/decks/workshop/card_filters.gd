extends "res://generated/egogui/decks/editor_sheet.gd"

signal applied(options: Dictionary)

const FIELDS := ["level","atk","def","scale"]
var _choices := {}
var _entries := {}
var _selected := {}
var _error: Label

func setup(text: Dictionary, cards: Dictionary, current: Dictionary, mounted := false) -> void:
	open_sheet(text,"workshop.filters","CloseFilters")
	var frames := {"monster":text["workshop.monsters"],"spell":text["design.spell"],"trap":text["design.trap"],
		"normal":text["design.normal"],"fusion":text["design.fusion"],"synchro":text["design.synchro"],
		"rank":text["design.rank_card"],"link":text["design.link"],"pendulum":text["design.pendulum"]}
	var attributes := {}
	var races := {}
	for card: Dictionary in cards.values():
		if card.kind!="monster" or card.get("external",false): continue
		attributes[card.attribute] = card.attribute_text
		races[card.race] = text.get("design.race."+str(card.race),card.class_text)
		if card.frame=="ritual": frames.ritual = text["design.ritual"]
	if mounted:
		frames.ritual = text["design.ritual"]
		for key: String in text:
			var id := key.get_slice(".",2)
			if not id.is_valid_int(): continue
			if key.begins_with("design.attr."): attributes[int(id)] = text[key]
			if key.begins_with("design.race."): races[int(id)] = text[key]
	_group("type",frames,current)
	_group("attr",attributes,current)
	_group("race",races,current)
	var ranges := GridContainer.new()
	ranges.columns = 4
	ranges.add_theme_constant_override("h_separation",15)
	ranges.add_theme_constant_override("v_separation",7)
	content.add_child(ranges)
	for field: String in FIELDS:
		ranges.add_child(Skylight.label(words["workshop.range_"+field],19,Ui.PAPER))
		_bound(ranges,field,"min",current)
		ranges.add_child(Skylight.label("—",20,Ui.MUTED))
		_bound(ranges,field,"max",current)
	var footer := Skylight.row(body)
	_error = Skylight.label("",19,Ui.WARNING)
	Skylight.fill(_error)
	footer.add_child(_error)
	Ui.button(footer,"ClearFilters",words["workshop.clear"]).pressed.connect(_clear)
	Ui.button(footer,"ApplyFilters",words["workshop.apply_filters"],true).pressed.connect(_apply)

func _group(key: String, labels: Dictionary, current: Dictionary) -> void:
	var row := Skylight.row(content,12)
	var title := Skylight.label(words["workshop.filter_"+key],19,Ui.CYAN)
	title.custom_minimum_size.x = 80
	row.add_child(title)
	var grid := GridContainer.new()
	Skylight.fill(grid)
	grid.columns = 5
	grid.add_theme_constant_override("v_separation",6)
	grid.add_theme_constant_override("h_separation",6)
	row.add_child(grid)
	_choices[key] = {}
	for value in labels:
		var btn := Ui.button(grid,key.capitalize()+"_"+str(value),labels[value],false,true)
		btn.pressed.connect(_pick.bind(key,value))
		_choices[key][value] = btn
		if current.get(key)==value: _selected[key] = value
		Ui.select(btn,current.get(key)==value)

func _pick(key: String, value: Variant) -> void:
	if _selected.get(key)==value: _selected.erase(key)
	else: _selected[key] = value
	for option in _choices[key]: Ui.select(_choices[key][option],_selected.get(key)==option)

func _bound(grid: Control, field: String, bound: String, current: Dictionary) -> void:
	var key := field+"_"+bound
	var field_input := Ui.entry(grid,key,words["workshop."+bound])
	field_input.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	field_input.max_length = 7
	if current.has(key): field_input.text = str(current[key])
	_entries[key] = field_input

func _clear() -> void:
	for key: String in _selected.keys(): _pick(key,_selected[key])
	for field_input: LineEdit in _entries.values(): field_input.clear()
	_error.text = ""

func _apply() -> void:
	var result := _selected.duplicate()
	for name_key: String in _entries:
		var number: String = _entries[name_key].text.strip_edges()
		if number.is_empty(): continue
		if not number.is_valid_int() or int(number)<0:
			_entries[name_key].grab_focus()
			_error.text = words["workshop.invalid_number"]
			return
		result[name_key] = int(number)
	for field: String in FIELDS:
		if result.get(field+"_min",0)>result.get(field+"_max",2147483647):
			_error.text = words["workshop.invalid_range"]
			_entries[field+"_min"].grab_focus()
			return
	applied.emit(result)

static func matches(card: Dictionary, options: Dictionary) -> bool:
	if options.is_empty(): return true
	var spell_or_trap: bool = card.kind != "monster"
	if options.has("type"):
		match options.type:
			"monster":
				if spell_or_trap: return false
			"pendulum":
				if not card.pendulum: return false
			_:
				if card.frame!=options.type: return false
	if options.has("attr") and (spell_or_trap or card.attribute!=options.attr): return false
	if options.has("race") and (spell_or_trap or card.race!=options.race): return false
	for field: String in FIELDS:
		if not options.has(field+"_min") and not options.has(field+"_max"): continue
		if spell_or_trap or (field=="def" and card.frame=="link"): return false
		var low: int = options.get(field+"_min",0)
		var high: int = options.get(field+"_max",2147483647)
		if field=="scale":
			if not card.pendulum: return false
			if not (low<=card.left_scale and card.left_scale<=high or low<=card.right_scale and card.right_scale<=high): return false
		elif card[field]<low or card[field]>high: return false
	return true
