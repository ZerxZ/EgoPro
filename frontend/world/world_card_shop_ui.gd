class_name WorldCardShopUi
extends Control
## WorldCardShopUi — 开放世界「玩家星辉卡店」经营管理界面（纯 View + Input，权威逻辑在纯 C# PlayerCardShopService）：
## - 柜台营业：展示货架（真卡图 via CardTextureCache）、到店访客队列、成交 / +15% 抬价 / 以牌促单 / 婉拒；
## - 进货拆包 & 仓库：3 档卡包拆包开卡展示、持有库存按推荐价一键上架或自动满架；
## - 扩张升级 & 蓝图：店铺升星解锁更多货架、修改招牌店名、一键展开 3D 玩家卡店蓝图。

signal closed
signal launch_customer_duel(customer_id: String, customer_name: String)
signal equip_shop_blueprint(blueprint_id: String)
signal toast_requested(title: String, subtitle: String)

var _snapshot: Dictionary = {}
var _active_tab: int = 0 # 0=柜台营业, 1=进货拆包&仓库, 2=扩张升级&蓝图
var _last_pulled_cards: Array = []
var _portrait_builder: Callable = Callable()

# Root widgets
var _title_lbl: Label = null
var _tier_lbl: Label = null
var _stats_lbl: Label = null
var _staff_lbl: Label = null
var _open_toggle_btn: Button = null
var _tab_btns: Array[Button] = []
var _tab_pages: Array[Control] = []

# Tab 0: Shelves & Customers
var _shelves_grid: GridContainer = null
var _customers_box: VBoxContainer = null
var _counter_log_lbl: Label = null

# Tab 1: Packs & Inventory
var _packs_box: HBoxContainer = null
var _pull_panel: PanelContainer = null
var _pull_cards_box: HBoxContainer = null
var _inventory_box: VBoxContainer = null

# Tab 2: Upgrades & Rename
var _upgrade_info_lbl: Label = null
var _upgrade_btn: Button = null
var _rename_input: LineEdit = null
var _full_log_lbl: Label = null


func setup(portrait_builder: Callable) -> void:
	_portrait_builder = portrait_builder
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	visible = false
	_build_ui()


func open_with_snapshot(snap: Dictionary) -> void:
	_snapshot = snap
	visible = true
	_refresh_all()


func update_snapshot(snap: Dictionary) -> void:
	_snapshot = snap
	if visible:
		_refresh_all()


func close_panel() -> void:
	visible = false
	closed.emit()


func _build_ui() -> void:
	# Translucent backdrop dimmer
	var dim := ColorRect.new()
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.02, 0.04, 0.09, 0.66)
	add_child(dim)

	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var card := _make_panel(Color(0.05, 0.08, 0.14, 0.96), Color(0.96, 0.78, 0.24, 0.86), 14)
	card.custom_minimum_size = Vector2(1060, 650)
	center.add_child(card)

	var root_vb := VBoxContainer.new()
	root_vb.add_theme_constant_override("separation", 10)
	card.add_child(root_vb)

	# 1. Header Bar
	var hdr := HBoxContainer.new()
	hdr.add_theme_constant_override("separation", 12)
	root_vb.add_child(hdr)

	var title_vb := VBoxContainer.new()
	title_vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title_vb.add_theme_constant_override("separation", 2)
	hdr.add_child(title_vb)

	var title_row := HBoxContainer.new()
	title_row.add_theme_constant_override("separation", 10)
	title_vb.add_child(title_row)

	_title_lbl = Label.new()
	_title_lbl.text = "🏪 玩家星辉卡店"
	_title_lbl.add_theme_font_size_override("font_size", 21)
	_title_lbl.add_theme_color_override("font_color", Color(0.99, 0.87, 0.34))
	title_row.add_child(_title_lbl)

	_tier_lbl = Label.new()
	_tier_lbl.text = "Lv.1 街角星辉卡摊"
	_tier_lbl.add_theme_font_size_override("font_size", 13)
	_tier_lbl.add_theme_color_override("font_color", Color(0.45, 0.88, 1.0))
	title_row.add_child(_tier_lbl)

	_stats_lbl = Label.new()
	_stats_lbl.text = "💰 420 星币  ·  ★ 口碑 10  ·  累计成交 0  ·  今日营收 0"
	_stats_lbl.add_theme_font_size_override("font_size", 13)
	_stats_lbl.add_theme_color_override("font_color", Color(0.88, 0.94, 1.0))
	title_vb.add_child(_stats_lbl)

	_staff_lbl = Label.new()
	_staff_lbl.text = "🏪 驻店店员：0/2（可在探索「角色情报 → 卡灵与店员」派遣伙伴或卡灵驻店）"
	_staff_lbl.add_theme_font_size_override("font_size", 12)
	_staff_lbl.add_theme_color_override("font_color", Color(0.42, 0.92, 0.78))
	title_vb.add_child(_staff_lbl)

	_open_toggle_btn = _make_btn("▶ 开门营业！", func() -> void: _on_toggle_open(), Color(0.10, 0.42, 0.24, 0.95), Color(0.32, 0.95, 0.56, 0.95))
	hdr.add_child(_open_toggle_btn)

	var close_btn := _make_btn("✕ 关闭 [K/Esc]", func() -> void: close_panel(), Color(0.22, 0.10, 0.14, 0.92), Color(0.96, 0.45, 0.52, 0.85))
	hdr.add_child(close_btn)

	# 2. Tab Strip
	var tabs := HBoxContainer.new()
	tabs.add_theme_constant_override("separation", 8)
	root_vb.add_child(tabs)

	var tab_names: Array[String] = ["柜台营业 & 牌客", "进货拆包 & 仓库", "店铺升级 & 据点"]
	for i in tab_names.size():
		var idx: int = i
		var tb := _make_btn(tab_names[i], func() -> void: _switch_tab(idx))
		tabs.add_child(tb)
		_tab_btns.append(tb)

	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tabs.add_child(spacer)

	var auto_btn := _make_btn("✨ 一键自动满架", func() -> void: _on_auto_stock(), Color(0.10, 0.24, 0.38, 0.95), Color(0.38, 0.88, 1.0, 0.95))
	tabs.add_child(auto_btn)

	# 3. Pages Body Container
	var body := Control.new()
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	body.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	root_vb.add_child(body)

	_tab_pages.append(_build_counter_page())
	_tab_pages.append(_build_stock_page())
	_tab_pages.append(_build_upgrade_page())
	for page in _tab_pages:
		page.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		body.add_child(page)

	_switch_tab(0)


func _build_counter_page() -> Control:
	var hbox := HBoxContainer.new()
	hbox.add_theme_constant_override("separation", 14)

	# Left: Display Shelves (55%)
	var left_panel := _make_panel(Color(0.06, 0.10, 0.17, 0.88), Color(0.26, 0.62, 0.92, 0.55), 10)
	left_panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	left_panel.size_flags_stretch_ratio = 1.15
	hbox.add_child(left_panel)

	var lvb := VBoxContainer.new()
	lvb.add_theme_constant_override("separation", 8)
	left_panel.add_child(lvb)

	var lhdr := Label.new()
	lhdr.text = "卡店展示货架（上架单卡吸引星辉城牌手上门选购）"
	lhdr.add_theme_font_size_override("font_size", 14)
	lhdr.add_theme_color_override("font_color", Color(0.54, 0.88, 1.0))
	lvb.add_child(lhdr)

	var shelf_scroll := ScrollContainer.new()
	shelf_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	lvb.add_child(shelf_scroll)

	_shelves_grid = GridContainer.new()
	_shelves_grid.columns = 2
	_shelves_grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_shelves_grid.add_theme_constant_override("h_separation", 8)
	_shelves_grid.add_theme_constant_override("v_separation", 8)
	shelf_scroll.add_child(_shelves_grid)

	# Right: Live Customer Queue (45%)
	var right_panel := _make_panel(Color(0.06, 0.10, 0.17, 0.88), Color(0.96, 0.78, 0.24, 0.60), 10)
	right_panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right_panel.size_flags_stretch_ratio = 1.0
	hbox.add_child(right_panel)

	var rvb := VBoxContainer.new()
	rvb.add_theme_constant_override("separation", 8)
	right_panel.add_child(rvb)

	var rhdr := Label.new()
	rhdr.text = "🛎️ 收银台顾客队列（成交 / 抬价博弈 / 以牌促单 +25%）"
	rhdr.add_theme_font_size_override("font_size", 14)
	rhdr.add_theme_color_override("font_color", Color(0.99, 0.85, 0.35))
	rvb.add_child(rhdr)

	var cust_scroll := ScrollContainer.new()
	cust_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rvb.add_child(cust_scroll)

	_customers_box = VBoxContainer.new()
	_customers_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_customers_box.add_theme_constant_override("separation", 8)
	cust_scroll.add_child(_customers_box)

	_counter_log_lbl = Label.new()
	_counter_log_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_counter_log_lbl.add_theme_font_size_override("font_size", 12)
	_counter_log_lbl.add_theme_color_override("font_color", Color(0.72, 0.86, 0.98))
	rvb.add_child(_counter_log_lbl)

	return hbox


func _build_stock_page() -> Control:
	var vb := VBoxContainer.new()
	vb.add_theme_constant_override("separation", 10)

	# Wholesale Booster Packs Header + Manual Express Box Restock Button
	var phdr_row := HBoxContainer.new()
	phdr_row.add_theme_constant_override("separation", 10)
	vb.add_child(phdr_row)

	var phdr := Label.new()
	phdr.text = "🎁 卡包箱柜进货（拆包立得 5 张可售单卡，高罕度有概率触发卡灵灵魂共鸣！）"
	phdr.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	phdr.add_theme_font_size_override("font_size", 14)
	phdr.add_theme_color_override("font_color", Color(0.99, 0.85, 0.35))
	phdr_row.add_child(phdr)

	var restock_btn := _make_btn("📦 批量补货进箱 (-40 星币)", func() -> void: _on_restock_boxes(), Color(0.14, 0.24, 0.38, 0.95), Color(0.38, 0.88, 1.0, 0.95))
	phdr_row.add_child(restock_btn)

	_packs_box = HBoxContainer.new()
	_packs_box.add_theme_constant_override("separation", 10)
	vb.add_child(_packs_box)

	# Latest Pack Pull Result Showcase (hidden until a pack is opened)
	_pull_panel = _make_panel(Color(0.08, 0.12, 0.22, 0.95), Color(0.84, 0.98, 0.28, 0.88), 8)
	_pull_panel.visible = false
	vb.add_child(_pull_panel)

	var pull_vb := VBoxContainer.new()
	pull_vb.add_theme_constant_override("separation", 6)
	_pull_panel.add_child(pull_vb)

	var pull_hdr := Label.new()
	pull_hdr.text = "✨ 刚刚拆出的全新卡牌（已自动存入下方仓库）"
	pull_hdr.add_theme_font_size_override("font_size", 13)
	pull_hdr.add_theme_color_override("font_color", Color(0.86, 1.0, 0.35))
	pull_vb.add_child(pull_hdr)

	_pull_cards_box = HBoxContainer.new()
	_pull_cards_box.add_theme_constant_override("separation", 8)
	pull_vb.add_child(_pull_cards_box)

	# Inventory Scroll List
	var ihdr := Label.new()
	ihdr.text = "🗂️ 我的待售单卡库存（点击右侧档位一键上架至空货架）"
	ihdr.add_theme_font_size_override("font_size", 14)
	ihdr.add_theme_color_override("font_color", Color(0.52, 0.88, 1.0))
	vb.add_child(ihdr)

	var inv_scroll := ScrollContainer.new()
	inv_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	vb.add_child(inv_scroll)

	_inventory_box = VBoxContainer.new()
	_inventory_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_inventory_box.add_theme_constant_override("separation", 6)
	inv_scroll.add_child(_inventory_box)

	return vb


func _build_upgrade_page() -> Control:
	var hbox := HBoxContainer.new()
	hbox.add_theme_constant_override("separation", 14)

	# Left: Shop Upgrades & Blueprint
	var left := _make_panel(Color(0.06, 0.10, 0.17, 0.90), Color(0.96, 0.78, 0.24, 0.70), 12)
	left.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	hbox.add_child(left)

	var lvb := VBoxContainer.new()
	lvb.add_theme_constant_override("separation", 12)
	left.add_child(lvb)

	var uhdr := Label.new()
	uhdr.text = "店铺规模扩张升级与据点管理"
	uhdr.add_theme_font_size_override("font_size", 16)
	uhdr.add_theme_color_override("font_color", Color(0.99, 0.86, 0.34))
	lvb.add_child(uhdr)

	_upgrade_info_lbl = Label.new()
	_upgrade_info_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_upgrade_info_lbl.add_theme_font_size_override("font_size", 14)
	_upgrade_info_lbl.add_theme_color_override("font_color", Color(0.92, 0.96, 1.0))
	lvb.add_child(_upgrade_info_lbl)

	_upgrade_btn = _make_btn("⬆ 立即升级店铺", func() -> void: _on_upgrade_tier(), Color(0.18, 0.34, 0.14, 0.95), Color(0.84, 0.98, 0.28, 0.95))
	lvb.add_child(_upgrade_btn)

	# Rename shop row
	var ren_hdr := Label.new()
	ren_hdr.text = "🪧 自定义卡店招牌名称"
	ren_hdr.add_theme_font_size_override("font_size", 14)
	ren_hdr.add_theme_color_override("font_color", Color(0.54, 0.88, 1.0))
	lvb.add_child(ren_hdr)

	var ren_row := HBoxContainer.new()
	ren_row.add_theme_constant_override("separation", 8)
	lvb.add_child(ren_row)

	_rename_input = LineEdit.new()
	_rename_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_rename_input.placeholder_text = "输入新店名（2~18 字）..."
	ren_row.add_child(_rename_input)

	ren_row.add_child(_make_btn("保存店名", func() -> void: _on_rename_shop()))

	# Home Shop quick-return CTA
	var bp_hdr := Label.new()
	bp_hdr.text = "🏪 玩家旗舰卡店据点"
	bp_hdr.add_theme_font_size_override("font_size", 14)
	bp_hdr.add_theme_color_override("font_color", Color(0.45, 0.92, 1.0))
	lvb.add_child(bp_hdr)

	var bp_desc := Label.new()
	bp_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	bp_desc.text = "点击下方按钮可立刻返回「玩家卡店据点」营业厅，接待来访牌手、试牌对战或回卧室就寝刷新次日行情！"
	bp_desc.add_theme_font_size_override("font_size", 13)
	bp_desc.add_theme_color_override("font_color", Color(0.82, 0.90, 0.98))
	lvb.add_child(bp_desc)

	lvb.add_child(_make_btn("🚆 快速返回「玩家卡店据点」", func() -> void:
		close_panel()
		equip_shop_blueprint.emit("dist_home_shop")
	, Color(0.08, 0.24, 0.36, 0.95), Color(0.32, 0.92, 1.0, 0.95)))

	# Right: Business Activity Log
	var right := _make_panel(Color(0.06, 0.10, 0.17, 0.90), Color(0.28, 0.64, 0.92, 0.55), 12)
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	hbox.add_child(right)

	var rvb := VBoxContainer.new()
	rvb.add_theme_constant_override("separation", 8)
	right.add_child(rvb)

	var log_hdr := Label.new()
	log_hdr.text = "📜 卡店经营流水账本"
	log_hdr.add_theme_font_size_override("font_size", 15)
	log_hdr.add_theme_color_override("font_color", Color(0.54, 0.88, 1.0))
	rvb.add_child(log_hdr)

	var log_scroll := ScrollContainer.new()
	log_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rvb.add_child(log_scroll)

	_full_log_lbl = Label.new()
	_full_log_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_full_log_lbl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_full_log_lbl.add_theme_font_size_override("font_size", 13)
	_full_log_lbl.add_theme_color_override("font_color", Color(0.88, 0.94, 1.0))
	log_scroll.add_child(_full_log_lbl)

	return hbox


func _switch_tab(idx: int) -> void:
	_active_tab = clampi(idx, 0, _tab_pages.size() - 1)
	for i in _tab_pages.size():
		_tab_pages[i].visible = (i == _active_tab)
		if i < _tab_btns.size():
			_tab_btns[i].modulate = Color(1.0, 1.0, 1.0) if i == _active_tab else Color(0.76, 0.82, 0.90)


func _refresh_all() -> void:
	if _snapshot.is_empty():
		return

	var shop_name: String = String(_snapshot.get("shop_name", "玩家星辉卡店"))
	var is_open: bool = bool(_snapshot.get("is_open", false))
	var coins: int = int(_snapshot.get("coins", 0))
	var rep: int = int(_snapshot.get("reputation", 0))
	var sales: int = int(_snapshot.get("total_sales", 0))
	var today_rev: int = int(_snapshot.get("today_revenue", 0))
	var pool_cnt: int = int(_snapshot.get("playable_card_pool_count", 0))

	_title_lbl.text = "🏪 " + shop_name
	_tier_lbl.text = "· %s（已连通 %d 张卡池）" % [String(_snapshot.get("tier_title", "")), pool_cnt]
	_stats_lbl.text = "💰 %d 星辉币   ·   ★ 口碑 %d   ·   📦 累计成交 %d 张   ·   今日营收 %d 星币" % [coins, rep, sales, today_rev]
	if _staff_lbl != null:
		var staff_label: String = String(_snapshot.get("staff_bonus_label", ""))
		var staff_arr: Variant = _snapshot.get("assigned_staff", [])
		var names_txt: String = ""
		if staff_arr is Array and not (staff_arr as Array).is_empty():
			var nlist: PackedStringArray = PackedStringArray()
			for s_raw in (staff_arr as Array):
				if s_raw is Dictionary:
					nlist.append(String((s_raw as Dictionary).get("name", "")))
			names_txt = " [" + "、".join(nlist) + "]"
		_staff_lbl.text = "🏪 " + staff_label + names_txt

	if is_open:
		_open_toggle_btn.text = "🟢 正在营业中（点击打烊）"
	else:
		_open_toggle_btn.text = "▶ 开门营业！"

	_refresh_shelves()
	_refresh_customers(is_open)
	_refresh_packs()
	_refresh_pull_showcase()
	_refresh_inventory()
	_refresh_upgrades()
	_refresh_logs()


func _refresh_shelves() -> void:
	for child in _shelves_grid.get_children():
		child.queue_free()

	var shelves_raw: Variant = _snapshot.get("shelves", [])
	if not (shelves_raw is Array):
		return
	var shelves: Array = shelves_raw as Array
	for item_raw in shelves:
		if not (item_raw is Dictionary):
			continue
		var s: Dictionary = item_raw as Dictionary
		var slot_idx: int = int(s.get("slot_index", 0))
		var occupied: bool = bool(s.get("occupied", false))

		var card_box := _make_panel(
			Color(0.08, 0.13, 0.22, 0.92) if occupied else Color(0.05, 0.08, 0.13, 0.72),
			_rarity_color(String(s.get("rarity", "N"))) if occupied else Color(0.24, 0.34, 0.48, 0.45),
			8
		)
		card_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_shelves_grid.add_child(card_box)

		if not occupied:
			var empty_vb := VBoxContainer.new()
			empty_vb.alignment = BoxContainer.ALIGNMENT_CENTER
			empty_vb.custom_minimum_size = Vector2(0, 92)
			card_box.add_child(empty_vb)
			var el := Label.new()
			el.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			el.text = "空展示格 #%d\n前往【进货/仓库】上架或点【一键自动满架】" % (slot_idx + 1)
			el.add_theme_font_size_override("font_size", 12)
			el.add_theme_color_override("font_color", Color(0.56, 0.68, 0.82))
			empty_vb.add_child(el)
			continue

		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		card_box.add_child(row)

		var art := TextureRect.new()
		art.custom_minimum_size = Vector2(58, 84)
		art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		art.texture = CardTextureCache.get_card_art(
			int(s.get("code", 0)),
			String(s.get("art_path", "")),
			int(s.get("card_type", 0)),
			int(s.get("attribute", 0))
		)
		row.add_child(art)

		var info := VBoxContainer.new()
		info.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		info.add_theme_constant_override("separation", 3)
		row.add_child(info)

		var badge := Label.new()
		badge.text = "#%d · %s" % [slot_idx + 1, String(s.get("rarity_label", "N"))]
		badge.add_theme_font_size_override("font_size", 11)
		badge.add_theme_color_override("font_color", _rarity_color(String(s.get("rarity", "N"))))
		info.add_child(badge)

		var nm := Label.new()
		nm.text = String(s.get("name", "卡牌"))
		nm.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		nm.add_theme_font_size_override("font_size", 14)
		nm.add_theme_color_override("font_color", Color(0.96, 0.98, 1.0))
		info.add_child(nm)

		var ask_p: int = int(s.get("ask_price", 0))
		var mkt_p: int = int(s.get("market_price", 0))
		var pr := Label.new()
		pr.text = "标价: %d 星币  (市价 %d)" % [ask_p, mkt_p]
		pr.add_theme_font_size_override("font_size", 12)
		pr.add_theme_color_override("font_color", Color(0.98, 0.86, 0.36))
		info.add_child(pr)

		var idx_copy: int = slot_idx
		var rm_btn := _make_btn("↩ 下架收回", func() -> void: _on_remove_shelf(idx_copy), Color(0.16, 0.14, 0.22, 0.90), Color(0.58, 0.68, 0.88, 0.70))
		info.add_child(rm_btn)


func _refresh_customers(is_open: bool) -> void:
	for child in _customers_box.get_children():
		child.queue_free()

	var custs_raw: Variant = _snapshot.get("customers", [])
	var custs: Array = custs_raw as Array if custs_raw is Array else []

	if not is_open:
		var tip := Label.new()
		tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		tip.text = "当前处于打烊状态。\n在左侧摆满卡牌后，点击下方【立刻开门营业】，星辉城的牌手顾客就会陆续来到柜台选购卡牌！"
		tip.add_theme_font_size_override("font_size", 13)
		tip.add_theme_color_override("font_color", Color(0.78, 0.88, 0.98))
		_customers_box.add_child(tip)
		_customers_box.add_child(_make_btn("▶ 立刻开门营业！", func() -> void: _on_toggle_open(), Color(0.10, 0.42, 0.24, 0.95), Color(0.32, 0.95, 0.56, 0.95)))
		return

	if custs.is_empty():
		var wait_lbl := Label.new()
		wait_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		wait_lbl.text = "卡店营业中！\n星辉城牌手正陆续前往柜台（关掉面板继续探索城区，顶部卡店胶囊会实时提示进店人数）……"
		wait_lbl.add_theme_font_size_override("font_size", 13)
		wait_lbl.add_theme_color_override("font_color", Color(0.58, 0.95, 0.74))
		_customers_box.add_child(wait_lbl)
		return

	for c_raw in custs:
		if not (c_raw is Dictionary):
			continue
		var c: Dictionary = c_raw as Dictionary
		var cid: String = String(c.get("customer_id", ""))
		var cname: String = String(c.get("name", "顾客"))
		var accent := Color.from_string(String(c.get("accent_hex", "#38BDF8")), Color(0.22, 0.74, 0.97))
		var offer: int = int(c.get("offer_price", 0))
		var ask: int = int(c.get("ask_price", 0))
		var pat: float = float(c.get("patience", 1.0))

		var cpanel := _make_panel(Color(0.08, 0.12, 0.21, 0.95), accent, 10)
		_customers_box.add_child(cpanel)

		var cvb := VBoxContainer.new()
		cvb.add_theme_constant_override("separation", 6)
		cpanel.add_child(cvb)

		var top_r := HBoxContainer.new()
		top_r.add_theme_constant_override("separation", 10)
		cvb.add_child(top_r)

		# Crisp JRPG pixel character bust portrait cropped from 64x64 LPC sprite sheet (or 4x4 fallback)!
		if _portrait_builder.is_valid():
			var tex_raw: Variant = _portrait_builder.call(
				String(c.get("archetype_id", "collector")),
				String(c.get("hair_hex", "#60A5FA")),
				String(c.get("cloak_hex", "#1D4ED8")),
				String(c.get("accent_hex", "#38BDF8"))
			)
			if tex_raw is Texture2D:
				var tex: Texture2D = tex_raw as Texture2D
				var at := AtlasTexture.new()
				at.atlas = tex
				if tex.get_width() >= 512:
					at.region = Rect2(12.0, 6.0, 40.0, 44.0)
				else:
					at.region = Rect2(0.0, 0.0, float(tex.get_width()) * 0.25, float(tex.get_height()) * 0.25)
				var pr := TextureRect.new()
				pr.custom_minimum_size = Vector2(52, 54)
				pr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
				pr.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
				pr.texture = at
				top_r.add_child(pr)
			else:
				var crest := _make_panel(Color(0.11, 0.10, 0.16, 0.95), accent, 6)
				crest.custom_minimum_size = Vector2(48, 48)
				var gl := Label.new()
				var short_c: String = cname.split("·")[-1].strip_edges()
				gl.text = short_c.substr(0, 1) if short_c.length() > 0 else "客"
				gl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
				gl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
				gl.add_theme_font_size_override("font_size", 20)
				gl.add_theme_color_override("font_color", accent)
				crest.add_child(gl)
				top_r.add_child(crest)

		var meta_vb := VBoxContainer.new()
		meta_vb.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		meta_vb.add_theme_constant_override("separation", 2)
		top_r.add_child(meta_vb)

		var nl := Label.new()
		nl.text = "%s  [%s]   耐心 %d%%" % [cname, String(c.get("archetype_label", "")), int(round(pat * 100.0))]
		nl.add_theme_font_size_override("font_size", 13)
		nl.add_theme_color_override("font_color", accent)
		meta_vb.add_child(nl)

		var want := Label.new()
		want.text = "想买：%s %s   ·   出价 %d 星币（标价 %d）" % [
			String(c.get("rarity_label", "")),
			String(c.get("card_name", "")),
			offer,
			ask
		]
		want.add_theme_font_size_override("font_size", 12)
		want.add_theme_color_override("font_color", Color(0.99, 0.89, 0.42))
		meta_vb.add_child(want)

		var sp := Label.new()
		sp.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		sp.text = "「%s」" % String(c.get("speech", ""))
		sp.add_theme_font_size_override("font_size", 12)
		sp.add_theme_color_override("font_color", Color(0.92, 0.95, 1.0))
		cvb.add_child(sp)

		var acts := HBoxContainer.new()
		acts.add_theme_constant_override("separation", 6)
		cvb.add_child(acts)

		var cid_copy: String = cid
		var cname_copy: String = cname
		acts.add_child(_make_btn("✅ 成交 +%d" % offer, func() -> void: _on_serve(cid_copy, "accept", cname_copy), Color(0.10, 0.38, 0.22, 0.95), Color(0.32, 0.95, 0.56, 0.92)))
		acts.add_child(_make_btn("💬 抬价 +15%", func() -> void: _on_serve(cid_copy, "haggle", cname_copy), Color(0.14, 0.22, 0.36, 0.95), Color(0.38, 0.84, 1.0, 0.90)))
		acts.add_child(_make_btn("⚔ 以牌促单", func() -> void: _on_serve(cid_copy, "duel", cname_copy), Color(0.34, 0.16, 0.24, 0.95), Color(0.98, 0.54, 0.68, 0.92)))
		acts.add_child(_make_btn("✖ 婉拒", func() -> void: _on_serve(cid_copy, "refuse", cname_copy), Color(0.16, 0.14, 0.18, 0.90), Color(0.62, 0.66, 0.74, 0.70)))


func _refresh_packs() -> void:
	for child in _packs_box.get_children():
		child.queue_free()

	var packs_raw: Variant = _snapshot.get("packs", [])
	if not (packs_raw is Array):
		return
	var coins: int = int(_snapshot.get("coins", 0))
	for p_raw in (packs_raw as Array):
		if not (p_raw is Dictionary):
			continue
		var p: Dictionary = p_raw as Dictionary
		var pid: String = String(p.get("id", ""))
		var cost: int = int(p.get("cost", 80))
		var accent := Color.from_string(String(p.get("accent_hex", "#38BDF8")), Color(0.22, 0.74, 0.97))

		var card := _make_panel(Color(0.07, 0.11, 0.19, 0.94), accent, 10)
		card.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_packs_box.add_child(card)

		var vb := VBoxContainer.new()
		vb.add_theme_constant_override("separation", 5)
		card.add_child(vb)

		var t := Label.new()
		t.text = "🎁 %s" % String(p.get("name", "卡包"))
		t.add_theme_font_size_override("font_size", 15)
		t.add_theme_color_override("font_color", accent)
		vb.add_child(t)

		var sub := Label.new()
		sub.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		sub.text = String(p.get("subtitle", ""))
		sub.add_theme_font_size_override("font_size", 12)
		sub.add_theme_color_override("font_color", Color(0.84, 0.90, 0.98))
		vb.add_child(sub)

		var box_stock: int = int(p.get("box_stock", 6))
		var restock_quota: int = int(p.get("restock_quota", 6))
		var stock_lbl := Label.new()
		stock_lbl.text = "📦 箱柜库存：%d / %d 包（次日自动免费补满）" % [box_stock, restock_quota]
		stock_lbl.add_theme_font_size_override("font_size", 11)
		stock_lbl.add_theme_color_override("font_color", Color(0.42, 0.92, 0.78) if box_stock > 0 else Color(0.96, 0.46, 0.52))
		vb.add_child(stock_lbl)

		var pid_copy: String = pid
		var btn_txt: String = ("🛒 %d 星币拆包！" % cost) if box_stock > 0 else "📦 已售罄（点击上方补货）"
		var btn := _make_btn(
			btn_txt,
			func() -> void: _on_buy_pack(pid_copy),
			Color(0.14, 0.24, 0.38, 0.95) if (coins >= cost and box_stock > 0) else Color(0.14, 0.14, 0.18, 0.75),
			accent
		)
		btn.disabled = (box_stock <= 0)
		vb.add_child(btn)


func _refresh_pull_showcase() -> void:
	_pull_panel.visible = not _last_pulled_cards.is_empty()
	if not _pull_panel.visible:
		return
	for child in _pull_cards_box.get_children():
		child.queue_free()

	for c_raw in _last_pulled_cards:
		if not (c_raw is Dictionary):
			continue
		var c: Dictionary = c_raw as Dictionary
		var r_str: String = String(c.get("rarity", "N"))
		var item_p := _make_panel(Color(0.06, 0.09, 0.16, 0.95), _rarity_color(r_str), 6)
		item_p.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_pull_cards_box.add_child(item_p)

		var vb := VBoxContainer.new()
		vb.alignment = BoxContainer.ALIGNMENT_CENTER
		vb.add_theme_constant_override("separation", 2)
		item_p.add_child(vb)

		var art := TextureRect.new()
		art.custom_minimum_size = Vector2(48, 68)
		art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		art.texture = CardTextureCache.get_card_art(
			int(c.get("code", 0)),
			String(c.get("art_path", "")),
			int(c.get("card_type", 0)),
			int(c.get("attribute", 0))
		)
		vb.add_child(art)

		var rl := Label.new()
		rl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		rl.text = String(c.get("rarity_label", r_str))
		rl.add_theme_font_size_override("font_size", 11)
		rl.add_theme_color_override("font_color", _rarity_color(r_str))
		vb.add_child(rl)

		var nl := Label.new()
		nl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		nl.text = String(c.get("name", ""))
		nl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		nl.add_theme_font_size_override("font_size", 11)
		nl.add_theme_color_override("font_color", Color(0.95, 0.98, 1.0))
		vb.add_child(nl)


func _refresh_inventory() -> void:
	for child in _inventory_box.get_children():
		child.queue_free()

	var inv_raw: Variant = _snapshot.get("inventory", [])
	var inv: Array = inv_raw as Array if inv_raw is Array else []
	if inv.is_empty():
		var empty := Label.new()
		empty.text = "仓库暂无余卡。点上方卡包【🛒 拆包进货】，或打一场决斗赚取星币补货！"
		empty.add_theme_font_size_override("font_size", 13)
		empty.add_theme_color_override("font_color", Color(0.68, 0.78, 0.90))
		_inventory_box.add_child(empty)
		return

	var first_empty_slot: int = _find_first_empty_shelf()
	for it_raw in inv:
		if not (it_raw is Dictionary):
			continue
		var it: Dictionary = it_raw as Dictionary
		var code: int = int(it.get("code", 0))
		var r_str: String = String(it.get("rarity", "N"))
		var qty: int = int(it.get("quantity", 1))
		var mkt: int = int(it.get("market_price", 30))

		var row_panel := _make_panel(Color(0.07, 0.11, 0.19, 0.92), _rarity_color(r_str) * Color(1, 1, 1, 0.55), 6)
		_inventory_box.add_child(row_panel)

		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		row_panel.add_child(row)

		var art := TextureRect.new()
		art.custom_minimum_size = Vector2(36, 52)
		art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		art.texture = CardTextureCache.get_card_art(code, String(it.get("art_path", "")), int(it.get("card_type", 0)), int(it.get("attribute", 0)))
		row.add_child(art)

		var info := VBoxContainer.new()
		info.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		info.add_theme_constant_override("separation", 2)
		row.add_child(info)

		var l1 := Label.new()
		l1.text = "%s  %s   ×%d" % [String(it.get("rarity_label", r_str)), String(it.get("name", "卡牌")), qty]
		l1.add_theme_font_size_override("font_size", 13)
		l1.add_theme_color_override("font_color", _rarity_color(r_str))
		info.add_child(l1)

		var l2 := Label.new()
		l2.text = "参考市价：%d 星币" % mkt
		l2.add_theme_font_size_override("font_size", 12)
		l2.add_theme_color_override("font_color", Color(0.84, 0.92, 1.0))
		info.add_child(l2)

		var target_slot: int = first_empty_slot if first_empty_slot >= 0 else 0
		var p_fair: int = mkt
		var p_hi: int = maxi(15, int(round(float(mkt) * 1.15 / 5.0)) * 5)
		var p_vip: int = maxi(20, int(round(float(mkt) * 1.30 / 5.0)) * 5)

		var code_c: int = code
		var r_c: String = r_str
		row.add_child(_make_btn("市价 %d" % p_fair, func() -> void: _on_list_card(target_slot, code_c, r_c, p_fair)))
		row.add_child(_make_btn("+15%% (%d)" % p_hi, func() -> void: _on_list_card(target_slot, code_c, r_c, p_hi), Color(0.10, 0.24, 0.36, 0.95), Color(0.38, 0.88, 1.0, 0.90)))
		row.add_child(_make_btn("+30%% (%d)" % p_vip, func() -> void: _on_list_card(target_slot, code_c, r_c, p_vip), Color(0.28, 0.20, 0.08, 0.95), Color(0.98, 0.82, 0.28, 0.92)))


func _refresh_upgrades() -> void:
	var has_next: bool = bool(_snapshot.get("has_next_tier", false))
	var cur_title: String = String(_snapshot.get("tier_title", ""))
	var cur_perk: String = String(_snapshot.get("tier_perk", ""))
	if has_next:
		_upgrade_info_lbl.text = "当前等级：%s\n当前特权：%s\n\n下一等级：%s\n升级特权：%s\n升级条件：%d 星辉币 · %d 店铺口碑" % [
			cur_title,
			cur_perk,
			String(_snapshot.get("next_tier_title", "")),
			String(_snapshot.get("next_tier_perk", "")),
			int(_snapshot.get("next_tier_cost", 0)),
			int(_snapshot.get("next_tier_rep", 0))
		]
		_upgrade_btn.disabled = false
		_upgrade_btn.text = "⬆ 支付 %d 星币升级为「%s」" % [int(_snapshot.get("next_tier_cost", 0)), String(_snapshot.get("next_tier_title", ""))]
	else:
		_upgrade_info_lbl.text = "当前等级：%s\n★ 已达成星辉城传说级旗舰卡店！\n%s" % [cur_title, cur_perk]
		_upgrade_btn.disabled = true
		_upgrade_btn.text = "★ 已满级"

	if _rename_input != null and _rename_input.text.is_empty():
		_rename_input.text = String(_snapshot.get("shop_name", "玩家星辉卡店"))


func _refresh_logs() -> void:
	var logs_raw: Variant = _snapshot.get("logs", [])
	var logs: Array = logs_raw as Array if logs_raw is Array else []
	var lines: PackedStringArray = PackedStringArray()
	for entry in logs:
		lines.append("· " + String(entry))
	var joined: String = "\n".join(lines)
	if _full_log_lbl != null:
		_full_log_lbl.text = joined
	if _counter_log_lbl != null:
		_counter_log_lbl.text = lines[0] if lines.size() > 0 else ""


func _find_first_empty_shelf() -> int:
	var shelves_raw: Variant = _snapshot.get("shelves", [])
	if not (shelves_raw is Array):
		return -1
	for item_raw in (shelves_raw as Array):
		if item_raw is Dictionary and not bool((item_raw as Dictionary).get("occupied", false)):
			return int((item_raw as Dictionary).get("slot_index", 0))
	return -1


# =============================================================================
# User Actions -> Pure C# Backend via BackendBridge
# =============================================================================

func _on_toggle_open() -> void:
	var want_open: bool = not bool(_snapshot.get("is_open", false))
	var res: Dictionary = BackendBridge.shop_set_open(want_open)
	_apply_action_result(res)


func _on_auto_stock() -> void:
	var res: Dictionary = BackendBridge.shop_auto_stock_shelves()
	_apply_action_result(res)


func _on_remove_shelf(slot_idx: int) -> void:
	var res: Dictionary = BackendBridge.shop_remove_shelf(slot_idx)
	_apply_action_result(res)


func _on_buy_pack(pack_id: String) -> void:
	var res: Dictionary = BackendBridge.shop_buy_and_open_pack(pack_id)
	var pulled: Variant = res.get("pulled_cards", [])
	if pulled is Array and not (pulled as Array).is_empty():
		_last_pulled_cards = pulled as Array
	_apply_action_result(res)


func _on_restock_boxes() -> void:
	var res: Dictionary = BackendBridge.shop_restock_boxes()
	_apply_action_result(res)


func _on_list_card(slot_idx: int, card_code: int, rarity: String, ask_price: int) -> void:
	var res: Dictionary = BackendBridge.shop_list_card(slot_idx, card_code, rarity, ask_price)
	_apply_action_result(res)


func _on_serve(customer_id: String, action: String, customer_name: String) -> void:
	var res: Dictionary = BackendBridge.shop_serve_customer(customer_id, action)
	_apply_action_result(res)
	if bool(res.get("launch_duel", false)):
		close_panel()
		launch_customer_duel.emit(customer_id, customer_name)


func _on_upgrade_tier() -> void:
	var res: Dictionary = BackendBridge.shop_upgrade_tier()
	_apply_action_result(res)


func _on_rename_shop() -> void:
	if _rename_input == null:
		return
	var res: Dictionary = BackendBridge.shop_rename(_rename_input.text)
	_apply_action_result(res)


func _apply_action_result(res: Dictionary) -> void:
	var snap_raw: Variant = res.get("snapshot", null)
	if snap_raw is Dictionary:
		_snapshot = snap_raw as Dictionary
		_refresh_all()
	var msg: String = String(res.get("message", ""))
	if msg != "":
		toast_requested.emit("🏪 " + String(_snapshot.get("shop_name", "星辉卡店")), msg)


# =============================================================================
# Styling Helpers
# =============================================================================

func _rarity_color(r: String) -> Color:
	match r:
		"SER":
			return Color(1.0, 0.42, 0.62)
		"UR":
			return Color(1.0, 0.84, 0.24)
		"SR":
			return Color(0.78, 0.56, 1.0)
		"R":
			return Color(0.36, 0.84, 1.0)
		_:
			return Color(0.76, 0.84, 0.92)


func _make_panel(bg: Color, border: Color, pad: int = 10) -> PanelContainer:
	var pc := PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = bg
	sb.border_color = border
	sb.set_border_width_all(1)
	sb.set_corner_radius_all(10)
	sb.content_margin_left = pad
	sb.content_margin_right = pad
	sb.content_margin_top = pad
	sb.content_margin_bottom = pad
	pc.add_theme_stylebox_override("panel", sb)
	return pc


func _make_btn(label: String, on_click: Callable, bg: Color = Color(0.08, 0.13, 0.22, 0.92), border: Color = Color(0.34, 0.76, 0.98, 0.82)) -> Button:
	var btn := Button.new()
	btn.text = label
	btn.focus_mode = Control.FOCUS_NONE
	btn.add_theme_font_size_override("font_size", 12)
	btn.add_theme_color_override("font_color", Color(0.96, 0.98, 1.0))

	var norm := StyleBoxFlat.new()
	norm.bg_color = bg
	norm.border_color = border
	norm.set_border_width_all(1)
	norm.set_corner_radius_all(8)
	norm.content_margin_left = 10
	norm.content_margin_right = 10
	norm.content_margin_top = 5
	norm.content_margin_bottom = 5
	btn.add_theme_stylebox_override("normal", norm)

	var hov := norm.duplicate() as StyleBoxFlat
	hov.bg_color = bg.lightened(0.14)
	hov.border_color = Color(0.88, 0.99, 0.34, 0.95)
	btn.add_theme_stylebox_override("hover", hov)
	btn.add_theme_stylebox_override("pressed", hov)
	btn.pressed.connect(on_click)
	return btn
