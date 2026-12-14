extends RefCounted
## 带效果的两种版式共用同一读序。图注、攻守与正文之间预留固定间距。
const Pendulum := preload("pendulum.gd")
const Sheet := preload("card_sheet.gd")
const Legend := preload("card_legend.gd")
const Rules := preload("printed_effects.gd")

static func boundary(s: Sheet) -> float:
	var count: int = s.data.get("printed",[]).size()
	if s.frame in ["spell","trap"]: return 418 if count>1 else 485
	if count>=3 or (s.pendulum and count>1): return 393
	if s.pendulum or count>1: return 419
	return 455

static func paint(s: Sheet, art_end: float, edge: Color) -> void:
	var support := s.frame in ["spell","trap"]
	var y := art_end+5
	if s.pendulum:
		Pendulum.panel(s,art_end-7)
		y += 62
	if s.frame=="link": y += 14
	Legend.caption(s,y,edge,22)
	if not support:
		Legend.figures(s,y+37,38,Color.WHITE,edge if s.frame=="link" else s.spark)
	Rules.paint(s,y+(28 if support else 69),650)
