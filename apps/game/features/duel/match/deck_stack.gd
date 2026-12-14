extends RefCounted
## 牌堆按席位旋转，纸边厚度随实际剩余张数变化。张数和区名由场地正向排版。

const Style := preload("res://generated/egogui/skin.gd")
const TILT := PI / 12.0
const EDGE := Color("b8c5d1")
const PAPER := Color("fff0d3")

var _shadow := Style.panel(Color("020d1e"),3)

func _init() -> void:
	_shadow.shadow_color = Color("020916b8")
	_shadow.shadow_size = 7

func paint(surface: Control, cell: Rect2, key: String, count: int, sleeve: Texture2D,
		flat: bool, lit: bool, tint: Color) -> void:
	var opposite := key.begins_with("B:")
	var main := key.ends_with(":Deck")
	var angle := PI if opposite else 0.0
	if not flat: angle += -TILT if main else TILT
	var height := minf(124.0,cell.size.y*(0.94 if flat else 0.865))
	var dim := Vector2(0.715,1.0)*height
	var layers := maxi(0,count-1)
	var depth := minf(19.0,2.4+layers*0.35)*height/100.0 if layers else 0.0
	if flat: depth *= 0.48
	var side := 1.0 if main != opposite else -1.0
	var offset := Vector2(side*(0.26 if flat else 0.63),1.0).rotated(-angle)*depth
	var face := Rect2(-(dim+offset)*0.5,dim)
	surface.draw_set_transform(cell.get_center(),angle)
	if count > 0:
		_paper(surface,face,offset,layers,sleeve)
		surface.draw_texture_rect(sleeve,face,false,Color.WHITE if lit else Color("ebf1ff"))
	else:
		surface.draw_rect(face,Color("13253e"))
	surface.draw_rect(face,tint,false,3.0 if lit else 1.5,true)
	surface.draw_set_transform(Vector2.ZERO)

func _paper(surface: Control, face: Rect2, offset: Vector2, layers: int, sleeve: Texture2D) -> void:
	var card := face
	card.position += offset
	surface.draw_style_box(_shadow,card.grow(1.0))
	# 套边与切纸面交替，一叠最多绘制九道切边，避免按卡组大小创建节点或逐张重画。
	var bands := mini(layers,clampi(ceili(offset.length()/2.0),1,9))
	for i in range(bands,0,-1):
		var t := float(i)/bands
		card.position = face.position+offset*t
		surface.draw_texture_rect(sleeve,card,false,Color("526580"))
		surface.draw_rect(card,EDGE.lerp(PAPER,1.0-t),false,1.1,true)
