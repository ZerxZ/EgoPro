extends RefCounted
## 底印中的八位卡号、署名与收录号各自独立，收录号不参与规则或卡组查重。
const Sheet := preload("card_sheet.gd")

static func paint(s: Sheet) -> void:
	var paper := Color("dbe4ed")
	var hairline := s.lower.lightened(0.46)
	s.canvas.draw_line(Vector2(36,656),Vector2(464,656),Color(hairline,0.42),1.2,true)
	s.band("%08d" % s.data.id, Rect2(35,659,90,25),16,paper,HORIZONTAL_ALIGNMENT_LEFT,s.body)
	var edition: String = s.data.get("print","")
	var credit := Rect2(125,659,320 if edition.is_empty() else 228,25)
	s.band(s.data.get("credit",""),credit,15,paper,HORIZONTAL_ALIGNMENT_CENTER,s.body)
	s.band(edition,Rect2(355,659,90,25),16,paper,HORIZONTAL_ALIGNMENT_RIGHT,s.body)
	var point := Vector2(458,672)
	s.gradient(Rect2(point-Vector2(7,7),Vector2(14,14)),s.spark,Color.WHITE,s.accent,s.spark)
	s.canvas.draw_line(point+Vector2(-6,6),point+Vector2(6,-6),Sheet.NIGHT,1.2,true)
