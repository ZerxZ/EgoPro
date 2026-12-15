extends ScrollContainer
## 手牌保持当前位置。配方按传入的构筑顺序展示，不用同名卡号合并实例。
signal inspect(card: Dictionary)

const UI := preload("../match/chrome.gd")
const Card := preload("scout_card.gd")
const GAP := 12
var _tiles := GridContainer.new()
var _empty := UI.Style.label("",23,Color("abc7dc"))
var _hand := false

func _ready() -> void:
	# 转到竖屏时，旧网格的最小宽度不能撑开整个面板。
	horizontal_scroll_mode = SCROLL_MODE_SHOW_NEVER
	mouse_force_pass_scroll_events = false
	follow_focus = true
	scroll_deadzone = 10
	var track := get_v_scroll_bar()
	track.add_theme_stylebox_override("scroll",UI.Style.panel(Color("17364b"),4))
	for state in ["grabber","grabber_highlight","grabber_pressed"]:
		var thumb := UI.Style.panel(Color("5a9fbe") if state=="grabber" else UI.LIGHT,4)
		thumb.set_content_margin_all(6)
		track.add_theme_stylebox_override(state,thumb)
	var center := CenterContainer.new()
	UI.Style.fill(center)
	UI.Style.fill(center,true)
	add_child(center)
	_tiles.add_theme_constant_override("h_separation",GAP)
	_tiles.add_theme_constant_override("v_separation",GAP)
	var margin := UI.Style.pad(center,7,7)
	margin.add_child(_tiles)
	center.add_child(_empty)
	resized.connect(_fit)

func present(cards: Array, hand: bool, empty: String, unknown: String) -> void:
	_hand = hand
	UI.empty(_tiles)
	_empty.text = empty
	_empty.visible = cards.is_empty()
	for i in cards.size():
		var tile := Card.new()
		tile.name = "ScoutCard_"+str(i)
		_tiles.add_child(tile)
		tile.inspect.connect(inspect.emit)
		tile.present(cards[i],unknown)
	scroll_vertical = 0
	_fit()

func last_button() -> Button:
	for i in range(_tiles.get_child_count()-1,-1,-1):
		var tile := _tiles.get_child(i) as Button
		if not tile.disabled: return tile
	return null

func _fit() -> void:
	if not _tiles.get_child_count() or size.x<64: return
	# 预留滚动条和焦点描边，以免出现滚动条后改变列数。
	var w := size.x-32
	var target := 172 if _hand else 110
	var capacity := maxi(1,floori((w+GAP)/(target+GAP)))
	_tiles.columns = mini(capacity,_tiles.get_child_count())
	var width := minf(216 if _hand else 140,floorf((w+GAP)/_tiles.columns)-GAP)
	for tile: Button in _tiles.get_children():
		tile.custom_minimum_size = Vector2(width,roundf(width*1.4))
