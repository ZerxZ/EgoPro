extends AtlasTexture
## 整卡只借用原纹理的插画区域。缩图和详情各自复用同一张底图，不回读 GPU 或另存图片。

const WHOLE := Rect2(0,0,1,1)
static var _windows: Dictionary = {}

var uv := Transform2D.IDENTITY

## 每次创建外部图片流时绑定宿主已读取的偏好。缩略图复用只查卡号。
static func bind_windows(windows: Dictionary) -> void:
	_windows = windows

static func saved(code: int) -> Rect2:
	return _windows.get(str(code),Rect2())

static func viewers(code: int) -> StringName:
	return StringName("external_art_"+str(code))

static func remember(code: int, area: Rect2) -> void:
	if area.has_area(): _windows[str(code)] = area
	else: _windows.erase(str(code))

static func automatic(size: Vector2, pendulum: bool) -> Rect2:
	var ratio := size.x/size.y
	# 常见印刷图约 59:86 至 5:7。方形插画、2:3 的竖幅立绘和宽幅 DIY 图直接进画窗。
	if ratio<0.68 or ratio>0.735: return WHOLE
	# 留出印刷框内沿。灵摆插画偏宽，下方是刻度与效果栏。
	if pendulum: return Rect2(0.09,0.203,0.82,0.385)
	var extent := Vector2.ONE*minf(0.73*size.x,0.51*size.y)/size
	return Rect2(Vector2((1.0-extent.x)*0.5,0.203),extent)

static func illustration(image: Texture2D, card: Dictionary) -> Texture2D:
	if not image or not card.get("external",false) or image is AtlasTexture: return image
	var area := saved(card.id)
	if not area.has_area(): area = automatic(image.get_size(),card.get("pendulum",false))
	if area==WHOLE: return image
	var key := &"_ego_art"
	if image.has_meta(key):
		var existing: AtlasTexture = image.get_meta(key).get_ref()
		if existing and existing.region==Rect2(area.position*image.get_size(),area.size*image.get_size()):
			return existing
	var window := new()
	window.atlas = image
	window.frame(area)
	# 卡池复用时同图多处引用，不能让图集和原图强引用成环。
	image.set_meta(key,weakref(window))
	return window

func frame(area: Rect2) -> void:
	region = Rect2(area.position*atlas.get_size(),area.size*atlas.get_size())
	filter_clip = true
	uv = Transform2D(Vector2.RIGHT*area.size.x,Vector2.DOWN*area.size.y,area.position)

static func original(art: Texture2D) -> Texture2D:
	return art.atlas if art is AtlasTexture else art
