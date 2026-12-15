extends RefCounted
## 同一块石板按命中多边形投影，切角和格间空隙始终留在牌区外。
const TextureCache := preload("res://generated/egogui/cards/card_texture.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")
const Swords := preload("res://generated/starcity/art/icons/swords.svg")
const Spell := preload("res://generated/starcity/art/icons/zap.svg")
const Compass := preload("res://generated/starcity/art/icons/compass.svg")
const UVS := [Vector2(0.10,0),Vector2(0.90,0),Vector2(1,0.10),Vector2(1,0.90),
	Vector2(0.90,1),Vector2(0.10,1),Vector2(0,0.90),Vector2(0,0.10)]
const SKY := Color("78e1ff")
const RED := Color("ff98ae")
const GOLD := Color("ffde83")
const LILAC := Color("e49dff")
const SEA := Color("97dcff")

var _slate := TextureCache.read("res://generated/starcity/art/scenes/tide_slate.png",true)
var _well := TextureCache.read("res://generated/starcity/art/scenes/tide_well.png",true)
var _uvs := PackedVector2Array(UVS)

func zone(canvas: Control, tag: String, cell: Rect2, shape: PackedVector2Array,
		occupied: bool, active: bool, hover: bool) -> void:
	var special := tag.begins_with("EM:")
	var home := tag.begins_with("A:")
	var field := tag.ends_with("SpellZone:5")
	var monster := tag.contains("MonsterZone")
	var hue := SKY if home else RED
	# 对侧采用暖紫岩面。图案同时区分怪兽、魔陷和额外区。
	var stone := Color(0.84,1.0,1.12) if home else Color(1.34,0.82,1.02)
	if special:
		hue = GOLD
		stone = Color(1.54,1.12,0.86)
	elif field:
		stone = Color(0.78,1.20,0.94)
	elif not monster:
		stone = stone.darkened(0.21)
	if occupied: stone = stone.darkened(0.28)
	var lip := Transform2D(0.0,Vector2(0,3.0)) * shape
	canvas.draw_colored_polygon(lip,Color("020d1cbe"))
	canvas.draw_colored_polygon(shape,stone,_uvs,_slate)
	if active or hover:
		hue = GOLD if active else hue.lightened(0.32)
		var loop := shape + PackedVector2Array([shape[0]])
		canvas.draw_colored_polygon(shape,Color(hue,0.22 if active else 0.12))
		canvas.draw_polyline(loop,Color(hue,0.19),8.0,true)
		canvas.draw_polyline(loop,hue,2.7 if active else 1.8,true)
	if occupied: return
	var icon: Texture2D = Gem if special else Compass if field else Swords if monster else Spell
	var extent := Vector2.ONE * minf(cell.size.x,cell.size.y) * (0.32 if special or field else 0.24)
	var at := cell.get_center() - extent*0.5
	if field: at.y -= 7
	canvas.draw_texture_rect(icon,Rect2(at+Vector2.DOWN*1.6,extent),false,Color("02091688"))
	canvas.draw_texture_rect(icon,Rect2(at,extent),false,Color(hue,1.0 if active or hover else 0.52))

func well(canvas: Control, cell: Rect2, grave: bool, lit: bool) -> Color:
	var tint := SEA if grave else LILAC
	var edge := Color("69caff") if grave else Color("f37dff")
	var dim := Vector2.ONE * minf(cell.size.y,cell.size.x) * (0.97 if grave else 0.90)
	var well_rect := Rect2(cell.get_center()-dim*0.5,dim)
	canvas.draw_texture_rect(_well,Rect2(well_rect.position+Vector2.DOWN*4,dim),false,Color("020918dd"))
	canvas.draw_texture_rect(_well,well_rect,false,GOLD if lit else edge)
	return GOLD if lit else tint
