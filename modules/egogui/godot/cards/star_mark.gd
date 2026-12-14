extends RefCounted
## 等级用朱红底、阶级用深蓝底。数字保持独立，缩放时由字体渲染。
const Sheet := preload("card_sheet.gd")
const Badges := preload("badge_atlas.gd")

static func badge(s: Sheet, center: Vector2, radius: float) -> void:
	if s.frame in ["spell","trap","link"] or s.data.get("level",0)<=0: return
	Badges.stamp(s.canvas,center,radius*1.17,"rank" if s.frame=="rank" else "level")
	var extent := Vector2.ONE*radius
	var box := Rect2(center-extent+Vector2.DOWN*radius*0.055,extent*2)
	s.band(str(s.data.level),box,roundi(radius*(1.12 if s.data.level<10 else 0.92)),Sheet.NIGHT)
