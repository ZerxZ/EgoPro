extends Control
## 共用可见快照。背光只在卡面后方绘制，不接管按钮输入。

signal illustration_loaded(texture: Texture2D)

const Keepsake := preload("keepsake/keepsake.gd")
const Sheet := preload("card_sheet.gd")
const Compact := preload("print_compact.gd")
const Full := preload("print_full.gd")
const Thumbnail := preload("full_thumbnail.gd")
const CardTexture := preload("card_texture.gd")
const LocalPrint := preload("local_print.gd")
const Framed := preload("print_framed.gd")
const Styles := preload("card_styles.gd")
const RDPrint := preload("rd_print.gd")
const RDThumbnail := preload("rd_thumbnail.gd")
const Backlight := preload("backlight.gd")
const FRAMED := "framed"
const FULL := "full"
const FULL_RULES := "full_rules"
const Imprint := preload("imprint.gd")

var _card := {}
var _texture: Texture2D
var _request: CardTexture.Request
var _placeholder := false
var _viewers := StringName()
var _figure: Texture2D
var _trim: Texture2D
var _compact := false
var compact_border := 0.0
var thumbnail_caption := true
var min_caption_width := 0.0
var on_board := false
var style_override := ""
var _light: Backlight
var _featured := false
var _portrait: Keepsake
var _portrait_mode := ""
var _active := PackedInt32Array()


static func next_style(root: Window) -> String:
	return Styles.next(root.get_meta("card_frame", FULL))


static func showcase_style(root: Window) -> String:
	# 登场和发动时效果已在旁边展示，保留系列，给插画让出卡文区域。
	return Styles.other(FULL) if Styles.is_rd(root.get_meta("card_frame",FULL)) else FULL


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	set_process_input(false)


func setup(card: Dictionary, compact := false, artwork: Texture2D = null) -> void:
	_clear_portrait()
	_figure = null
	_compact = compact
	if _request and _request.pending: _request.finished.disconnect(_finish_art)
	_request = null
	_card = {} if card.get("hidden", false) or card.get("id", 0) <= 0 else card
	var group := LocalPrint.viewers(_card.id) if _card.get("external",false) else StringName()
	if group!=_viewers:
		if not _viewers.is_empty(): remove_from_group(_viewers)
		_viewers = group
		if not _viewers.is_empty(): add_to_group(_viewers)
	if _card.has("read_art") and not artwork:
		_request = _card.read_art.call(compact)
		if _request.pending: _request.finished.connect(_finish_art,CONNECT_ONE_SHOT)
		_set_art(_request.texture)
	else:
		_set_art(artwork if artwork and not _card.is_empty() else CardTexture.read(_card.get("art",""),compact))


func illustration() -> Texture2D:
	return null if _placeholder else _texture


func preview_window(view: LocalPrint) -> void:
	_texture = view
	queue_redraw()


func refresh_art_window() -> void:
	if _placeholder or not _texture or loading_art(): return
	var updated := LocalPrint.illustration(LocalPrint.original(_texture),_card)
	if updated==_texture: return
	_texture = updated
	queue_redraw()
	illustration_loaded.emit(_texture)


func loading_art() -> bool:
	return _request != null and _request.pending


func _finish_art() -> void:
	# 原图暂时不可用时保留同卡缩图，不能据此开放原图按钮。
	if _request.texture: _set_art(_request.texture)
	illustration_loaded.emit(illustration() if _request.texture else null)


func _set_art(image: Texture2D) -> void:
	_texture = LocalPrint.illustration(image,_card)
	_placeholder = not _texture and _card.has("placeholder")
	if _placeholder: _texture = CardTexture.read(_card.placeholder,true)
	queue_redraw()


func refresh_style() -> void:
	queue_redraw()


func _image(path: String, existing: Texture2D) -> Texture2D:
	if path.is_empty(): return null
	if existing and existing.resource_path == path: return existing
	return load(path) as Texture2D if ResourceLoader.exists(path) else null


func highlight(active: PackedInt32Array) -> void:
	if _active == active: return
	_active = active
	queue_redraw()


func feature(active: bool) -> void:
	_featured = active
	queue_redraw()


func _input(event: InputEvent) -> void:
	if not _light or not is_visible_in_tree(): return
	if event is InputEventScreenTouch and not event.pressed:
		_light.steer(Vector2.ZERO)
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag or event is InputEventScreenTouch:
		var point: Vector2 = _light.get_global_transform_with_canvas().affine_inverse() * event.position
		var in_card := Rect2(Vector2.ZERO, _light.size).has_point(point)
		_light.steer(point/_light.size - Vector2(0.5, 0.5) if in_card else Vector2.ZERO)


func _clear_portrait() -> void:
	if not _portrait: return
	_portrait.hide()
	_portrait.set_process(false)
	_portrait.queue_free()
	_portrait = null


func _show_portrait(page: Sheet, mode: String, animate: bool) -> void:
	if _portrait_mode != mode: _clear_portrait()
	if not _portrait:
		_portrait = Keepsake.new()
		_portrait_mode = mode
		add_child(_portrait)
		_portrait.setup({"keepsake": _card.full_art, "monster": _card}, {}, animate, true, mode)
	_portrait.position = page.bounds.position
	_portrait.scale = page.bounds.size / Sheet.SIZE
	_portrait.highlight(_active)
	_portrait.set_process(animate)
	_portrait.show()


func _draw() -> void:
	set_process_input(false)
	if _light: _light.hide()
	if _portrait:
		_portrait.hide()
		_portrait.set_process(false)
	if minf(size.x, size.y) < 4: return
	var root := get_tree().root
	var mode: String = style_override if style_override else root.get_meta("card_frame", FULL)
	var path: String = root.get_meta("card_trim", "") if _card.is_empty() else _card.get("trim", "")
	_trim = _image(path, _trim) if _card.is_empty() else null
	var page := Sheet.new(self, _card, _texture, _trim)
	if not _card.get("external",false): page.active = _active
	if _card.is_empty():
		Compact.back(page)
		return

	var small := _compact or page.bounds.size.x < 155
	var rd := Styles.is_rd(mode)
	var layout := Styles.base(mode)
	if (small or on_board) and (rd or layout!=FRAMED):
		if layout!=FRAMED and _card.has("full_art") and not _figure:
			_figure = CardTexture.read(_card.full_art.portrait,true)
		if rd:
			var caption := thumbnail_caption and page.bounds.size.x >= min_caption_width
			RDThumbnail.paint(page,layout==FRAMED,on_board,null if layout==FRAMED else _figure,compact_border,caption)
		else:
			Thumbnail.paint(page,on_board,_figure,compact_border,thumbnail_caption)
	elif on_board:
		Compact.field(page,Rect2(Vector2.ZERO,size),_card.get("opponent",false))
	elif small:
		Compact.paint(page)
	elif layout!=FRAMED and _card.has("full_art"):
		var animate: bool = _featured and root.get_meta("card_foil", true) and not root.get_meta("reduce_motion", false)
		_show_portrait(page, mode, animate)
		return
	elif rd:
		RDPrint.paint(page,layout)
	elif layout!=FRAMED:
		Full.paint(page,layout == FULL_RULES)
	else:
		Framed.paint(page)
	if _placeholder:
		page.band(_card.name.left(2),Rect2(44,210,412,140),124 if small else 80,Color("d4eef5"))
	if small or on_board: return
	Imprint.paint(page)
	if not _featured or not _texture or _placeholder: return
	if not root.get_meta("card_foil", true) or root.get_meta("reduce_motion", false): return
	if not _light:
		_light = Backlight.new()
		add_child(_light)
	_light.project(page)
	set_process_input(true)
