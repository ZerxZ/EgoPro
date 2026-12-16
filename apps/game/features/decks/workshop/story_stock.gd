extends "res://generated/egogui/decks/editor_sheet.gd"

signal inspect(code: int)
signal choose(code: int)
signal shop
signal locate(kind: String, id: String)

var _available: PackedInt32Array

func setup(text: Dictionary, cards: Dictionary, draft: Dictionary, pulls: PackedInt32Array,
		available: PackedInt32Array) -> void:
	_available = available
	open_sheet(text,"personal.stock","StockBack")
	var used := {}
	for zone in ["main","extra","side"]:
		for code in draft[zone]:
			used[code] = used.get(code,0)+1
	var seen := {}
	if draft.get("unavailable",0):
		var warning := Skylight.label(words["trial.unavailable"].format({"count":draft.unavailable}),21,Ui.WARNING)
		warning.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		content.add_child(warning)
		for code: int in used:
			if not cards[code].get("unavailable",false): continue
			content.add_child(Skylight.label(cards[code].name+"  ×"+str(used[code]),19,Ui.MUTED))
	if draft.shortage:
		var bar := Skylight.row(content)
		var heading := Skylight.label(words["personal.lack"].format(draft),22,Ui.WARNING)
		Skylight.fill(heading)
		bar.add_child(heading)
		var stocked := false
		for id in draft.missing:
			if not cards.has(id) or cards[id].get("external",false): continue
			var zones := PackedStringArray()
			for zone in ["main","extra","side"]:
				if draft[zone].has(id): zones.append(words["workshop."+zone])
			if pulls.has(id): zones.append(words["personal.last"])
			_row(cards[id],used[id]," · ".join(zones))
			seen[id] = true
			if not cards[id].sources.is_empty(): stocked = true
		if stocked:
			Ui.button(bar,"StockShop",words["workshop.shop"],true).pressed.connect(shop.emit)
	var first := true
	for id in pulls:
		if seen.has(id) or not cards.has(id) or cards[id].get("external",false): continue
		if first: content.add_child(Skylight.label(words["personal.last"],22,Ui.GOLD))
		first = false
		_row(cards[id],used.get(id,0))
		seen[id] = true
	content.add_child(Skylight.label(words["personal.own"],22,Ui.CYAN))
	for id in cards:
		if seen.has(id) or cards[id].get("external",false) or cards[id].owned == 0: continue
		_row(cards[id],used.get(id,0))

func _row(card: Dictionary, used: int, zones := "") -> void:
	var missing := not zones.is_empty()
	var group := Skylight.column(Ui.plate(content,Ui.Palette.night(),10),8)
	var row := Skylight.row(group,16)
	var art := TextureRect.new()
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.custom_minimum_size = Vector2(76,84)
	art.texture = load(card.art)
	row.add_child(art)
	var body_text := Skylight.column(row,2)
	Skylight.fill(body_text)
	var heading := Skylight.label(card.name,22,Ui.PAPER)
	heading.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body_text.add_child(heading)
	var note: String = words["personal.count"].format({"used":used,"owned":card.owned})
	if missing: note += "   ·   "+zones
	body_text.add_child(Skylight.label(note,18,Ui.WARNING if missing else Ui.MUTED))
	var view := Ui.button(row,"StockView_"+str(card.id),words["workshop.inspect"])
	view.pressed.connect(inspect.emit.bind(card.id))
	if missing:
		if card.sources.is_empty(): body_text.add_child(Skylight.label(words["personal.unavailable"],17,Ui.GOLD))
		for offer in card.sources: _offer(group,card.id,offer)
	else:
		var button := Ui.button(row,"StockAdd_"+str(card.id),words["personal.add"],true)
		button.disabled = not _available.has(card.id)
		button.pressed.connect(choose.emit.bind(card.id))

func _offer(group: VBoxContainer, code: int, offer: Dictionary) -> void:
	var fixed: bool = offer.kind != "pack"
	var price: String = words["personal.sealed" if offer.quantity else "personal.price"].format(offer)
	var label: String = {"box":"personal.fixed","single":"singles.direct","pack":"personal.random"}[offer.kind]
	var caption: String = words[label].format(offer)
	var button := Ui.button(group,"Source_"+offer.kind+"_"+offer.id+"_"+str(code),caption+"    ·    "+price,fixed)
	button.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	button.tooltip_text = button.text
	button.pressed.connect(locate.emit.bind(offer.kind,offer.id))
