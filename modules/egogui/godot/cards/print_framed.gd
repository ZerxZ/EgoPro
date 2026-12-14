extends RefCounted
## 框卡使用连续的画窗底色，按效果数量给卡文和留白分配空间。
const Arrows := preload("link_arrows.gd")
const Sheet := preload("card_sheet.gd")
const Stock := preload("card_stock.gd")
const Legend := preload("card_legend.gd")
const Band := preload("card_rules_band.gd")

static func paint(s: Sheet) -> void:
	Stock.paper(s)
	Legend.heading(s,Color.WHITE if s.dark else Sheet.NIGHT)
	var art := Rect2(22,81,456,Band.boundary(s)-81)
	var ink := Sheet.NIGHT.lerp(s.lower.darkened(0.65),0.33)
	var edge := s.lower.lightened(0.58)
	Stock.art(s,art,ink)
	Arrows.paint(s,art)
	Band.paint(s,art.end.y,edge)
