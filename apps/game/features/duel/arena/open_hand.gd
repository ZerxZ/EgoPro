extends Control
## 明牌按当前持牌席展示，双方卡面都朝向观众。多出的卡片仍可在看牌窗口逐张查看。
signal inspect(card: Dictionary)

const Card := preload("../scout/scout_card.gd")
const UI := preload("../match/chrome.gd")
const LIMIT := 12
var _snapshot: Array = []
var _upper := false

func setup(upper: bool) -> void:
	_upper = upper
	mouse_filter = MOUSE_FILTER_IGNORE
	resized.connect(_fit)

func present(cards: Array, unknown: String) -> void:
	if _snapshot==cards: return
	_snapshot = cards
	var count := mini(LIMIT,cards.size())
	while get_child_count()>count:
		var old := get_child(-1)
		remove_child(old)
		old.queue_free()
	for i in count:
		var tile: Card
		if i<get_child_count():
			tile = get_child(i)
		else:
			tile = Card.new()
			tile.name = ("WatchB_" if _upper else "WatchA_")+str(i)
			tile.inspect.connect(inspect.emit)
			add_child(tile)
		tile.present(cards[i],unknown)
	_fit()

func clear() -> void:
	_snapshot = []
	UI.empty(self)

func _fit() -> void:
	var count := get_child_count()
	if count==0 or size.y<=0: return
	var width := floorf((size.y-20)/1.4)
	var dim := Vector2(width,roundf(width*1.4))
	var step := minf(width+6.0,(size.x-width)/maxi(1,count-1))
	var axis := -1.0 if _upper else 1.0
	for i in count:
		var tile := get_child(i) as Card
		var x := i-(count-1)*0.5
		var ratio := x/maxf(1,(count-1)*0.5)
		tile.size = dim
		tile.pivot_offset = dim*0.5
		tile.rotation = ratio*0.10*axis
		tile.position = (size-dim)*0.5+Vector2(x*step,(ratio*ratio-0.5)*9*axis)
