extends "res://generated/egogui/page.gd"

var _identity: PanelContainer
var _agenda: PanelContainer
var _home: Button
var _shop: Button
var _saved: Label

func setup(model: Dictionary) -> void:
	mount(model)
	_home = action(canvas, "Back", "city.return", "back")
	if model.has("pack_name"):
		_shop = action(canvas,"CardShop","booster.shop","shop",true)
		_shop.icon = preload("res://generated/starcity/art/icons/store.svg")
		if model.sealed_count > 0: _shop.text = words["booster.entry"].format(model)
	_saved = Skylight.label(words["city.saved"], 23, Color.WHITE)
	_saved.add_theme_color_override("font_shadow_color", Color("072042"))
	canvas.add_child(_saved)
	_identity = $Workspace/Passport
	_agenda = $Workspace/Agenda
	for child in [_identity, _agenda]:
		child.intent.connect(intent.emit)
		child.setup(model)
	adapt()

func refresh_story_cards(model: Dictionary) -> void:
	_identity.refresh_story_cards(model)

func adapt() -> void:
	if not _agenda: return
	var sheet := canvas.size
	var center := sheet/2
	_home.position = Vector2(48, 34)
	if _shop: _shop.position = _home.position+Vector2(_home.get_combined_minimum_size().x+18,0)
	_saved.position = Vector2(sheet.x-200, 46)
	if tall:
		var top := maxf(120,center.y-609)
		_identity.size = Vector2(770,610)
		_identity.position = Vector2(center.x-385,top)
		_agenda.size = Vector2(770,610)
		_agenda.position = Vector2(center.x-385,_identity.position.y+_identity.size.y+22)
	else:
		var y := center.y-276
		_identity.size = Vector2(508,650)
		_agenda.size = Vector2(645,650)
		_identity.position = Vector2(center.x-620,y)
		_agenda.position = Vector2(center.x-26,y)
