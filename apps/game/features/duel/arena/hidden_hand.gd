extends Control
## 观众只收到手牌数，画面最多展开十二张。精确数量始终见队伍栏。
var sleeve: Texture2D
var _count := 0

func present(count: int) -> void:
	if _count == count: return
	_count = count
	queue_redraw()

func _draw() -> void:
	var n := mini(12,_count)
	if n<=0: return
	var width := minf(94,size.y*0.70)
	var step := minf(width*0.92,(size.x-width)/maxi(1,n-1))
	for i in n:
		var x := i - (n-1)*0.5
		var ratio := x/maxf(1,(n-1)*0.5)
		var origin := size*0.5 + Vector2(x*step,ratio*ratio*10)
		var dim := Vector2(width,width*1.5)
		draw_set_transform(origin,ratio*0.09)
		draw_texture_rect(sleeve,Rect2(-dim/2,dim),false)
	draw_set_transform(Vector2.ZERO)
