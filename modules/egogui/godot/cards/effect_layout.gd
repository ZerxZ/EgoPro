extends RefCounted
## 条件和处理共用一个效果编号。作者指定分段，标点仅用于调整换行。
const Excerpt := preload("card_excerpt.gd")
const WIDTH := 398.0
const GAP := 12.0

var condition: TextParagraph
var outcome: TextParagraph
var height: float

func _init(text: String, body: Font, bold: Font, pixels: int) -> void:
	var parts := text.split("\n",true,1)
	var lead := 0.0
	if parts.size() == 2 and not parts[0].is_empty():
		var size := clampi(pixels-3,16,18)
		var width := body.get_string_size(parts[0],HORIZONTAL_ALIGNMENT_LEFT,-1,size).x
		if width>WIDTH and width<WIDTH*size/16.0:
			size = maxi(16,floori(size*WIDTH/width))
		condition = _paragraph(parts[0],body,size)
		lead = condition.get_size().y + 3
	outcome = _paragraph(parts[-1],bold,pixels)
	height = lead+outcome.get_size().y

static func fit(texts: PackedStringArray, body: Font, bold: Font, space: float) -> Array:
	var blocks := []
	for pixels in range(22,16,-1):
		blocks.clear()
		for value in texts:
			blocks.append(new(value,body,bold,pixels))
		if measure(blocks) <= space: break
	if measure(blocks) > space*1.12:
		return _excerpts(texts,bold,space)
	return blocks

# 长卡文先为各个序号分配一行，余下的空间按顺序补给需要换行的段落。
static func _excerpts(texts: PackedStringArray, font: Font, space: float) -> Array:
	var pixels := 17
	var row_height := font.get_height(pixels)
	var count := mini(texts.size(),maxi(1,floori((space+GAP)/(row_height+GAP))))
	var rows := maxi(count,floori((space-GAP*(count-1))/row_height))
	var blocks := []
	for i in count:
		var allowed := rows-(count-i-1)
		var block := new("",font,font,pixels)
		var tail := "…" if i==count-1 and count<texts.size() else ""
		block.outcome = Excerpt.fit(texts[i]+tail,font,pixels,WIDTH,allowed)
		block.height = block.outcome.get_size().y
		rows -= block.outcome.get_line_count()
		blocks.append(block)
	return blocks

static func measure(blocks: Array) -> float:
	var used := 0.0
	for block in blocks: used += block.height+GAP
	return maxf(0,used-GAP)

static func _paragraph(text: String, font: Font, pixels: int) -> TextParagraph:
	var p := TextParagraph.new()
	p.width = WIDTH
	p.break_flags = TextServer.BREAK_MANDATORY | TextServer.BREAK_WORD_BOUND | TextServer.BREAK_ADAPTIVE
	p.add_string(text,font,pixels)
	var last := p.get_line_count()-1
	if last == 1 and not text.contains("\n"):
		# 只调整视觉断行。优先保持引用的卡名和完整语句，不能增加行数。
		var best := INF
		var split := -1
		for i in range(1,text.length()):
			if text[i] != "「" and text[i-1] not in ["。","，","；","！","？"]: continue
			var a := font.get_string_size(text.left(i),HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x
			var b := font.get_string_size(text.substr(i),HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x
			if maxf(a,b)>WIDTH or minf(a,b)<WIDTH*0.26: continue
			if absf(a-b)<best:
				best = absf(a-b)
				split = i
		if split>0:
			p.clear()
			p.add_string(text.left(split)+"\n"+text.substr(split),font,pixels)
			if p.get_line_count()==2: return p
			p.clear()
			p.add_string(text,font,pixels)
	if last > 0:
		# 避免末行只剩一两个字，保留原行数。
		for width in range(390,260,-10):
			if p.get_line_width(last) >= WIDTH*0.52: break
			var previous := p.width
			p.width = width
			if p.get_line_count() > last+1:
				p.width = previous
				break
	return p
