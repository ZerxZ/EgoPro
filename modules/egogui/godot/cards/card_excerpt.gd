extends RefCounted
## 卡面空间不足时按实际字宽截取。原文留给检视器，省略号也参与排版。

static func fit(text: String, face: Font, pixels: int, width: float, rows: int) -> TextParagraph:
	var flat := text.replace("\n","　").strip_edges()
	var p := TextParagraph.new()
	p.width = width
	p.break_flags = TextServer.BREAK_WORD_BOUND | TextServer.BREAK_ADAPTIVE
	p.add_string(flat,face,pixels)
	if p.get_line_count() <= rows: return p
	var end := p.get_line_range(rows-1).y
	# 只回退末行需要让给省略号的字，保留其余行。
	while end > 0:
		end -= 1
		p.clear()
		p.add_string(flat.left(end).strip_edges()+"…",face,pixels)
		if p.get_line_count() <= rows: break
	return p
