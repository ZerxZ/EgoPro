extends PanelContainer
## 货架速览按卡表分区逐种显示。角标为配方所需张数，缺卡数量只在明细里注明。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Product := preload("goods_product.gd")

func setup(words: Dictionary, item: Dictionary) -> void:
	add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	var box := Skylight.column(Skylight.pad(self,14,14),10)
	var header := Skylight.row(box)
	var totals := {"main":0,"extra":0,"side":0}
	for card in item.cards: totals[card.zone] += card.count
	var caption := Skylight.label(words["goods.part_count"].format(totals),21,Color.WHITE)
	Skylight.fill(caption)
	header.add_child(caption)
	if item.current and not item.external:
		var low: bool = item.missing > 0
		var text: String = words["goods.restock_gap" if low else "goods.ready"].format(item)
		header.add_child(Skylight.label(text,20,Palette.gold() if low else Palette.glow()))
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size.y = 239
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	box.add_child(scroll)
	var grid := GridContainer.new()
	grid.add_theme_constant_override("h_separation",5)
	grid.add_theme_constant_override("v_separation",5)
	scroll.add_child(grid)
	scroll.resized.connect(func(): grid.columns = maxi(1,int((scroll.size.x-9)/58)))
	for card in item.cards:
		var frame := PanelContainer.new()
		var style := Skylight.panel(Palette.deep(),4)
		style.set_border_width_all(2)
		style.border_color = Palette.gold() if card.missing else Color(Palette.glow(),0.55)
		frame.add_theme_stylebox_override("panel",style)
		frame.custom_minimum_size = Vector2(53,76)
		frame.tooltip_text = words["goods."+card.zone]+"  ·  "+card.name+"  × "+str(card.count)
		grid.add_child(frame)
		var art := Product.thumbnail(card.art)
		art.mouse_filter = MOUSE_FILTER_IGNORE
		frame.add_child(art)
		var badge := Skylight.label(" ×"+str(card.count)+" ",16,Palette.gold() if card.missing else Color.WHITE)
		badge.add_theme_stylebox_override("normal",Skylight.panel(Color(Palette.night(),0.92),3))
		badge.size_flags_horizontal = SIZE_SHRINK_END
		badge.size_flags_vertical = SIZE_SHRINK_END
		frame.add_child(badge)
