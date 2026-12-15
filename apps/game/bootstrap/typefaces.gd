extends RefCounted

const Sans := preload("res://fonts/NotoSansSC.ttf")
const Serif := preload("res://fonts/NotoSerifSC.ttf")
const WenKai := preload("res://fonts/LXGWWenKaiGBScreen.ttf")
const Figures := preload("res://fonts/BarlowSemiCondensed-Bold.ttf")

static func install(root: Window, fallback: Font) -> Font:
	var digits := FontVariation.new()
	digits.base_font = Figures
	digits.spacing_glyph = 1
	root.set_meta("card_numbers",digits)
	# 对战卡与检视页共用字形，字重按用途分级。手写题词只用于人物纪念卡。
	var inscription := FontVariation.new()
	inscription.base_font = WenKai
	inscription.fallbacks = [Sans,fallback]
	root.set_meta("album_inscription",inscription)
	root.set_meta("album_title",_weight(760, fallback, Serif))
	root.set_meta("card_print",_weight(550, fallback))
	root.set_meta("card_emphasis",_weight(640, fallback))
	root.set_meta("card_heading",_weight(700, fallback))
	root.set_meta("card_body",_weight(480, fallback))
	return _weight(560, fallback)

static func _weight(value: int, fallback: Font, base: Font = Sans) -> FontVariation:
	var face := FontVariation.new()
	face.base_font = base
	face.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"):value}
	face.fallbacks = [fallback]
	return face
