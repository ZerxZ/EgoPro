extends RefCounted

## 布置预览、房间缩略图与墙上的画共用同一份纪念内容。
const Postcard := preload("family_postcard.gd")
const Issue := preload("paper_issue.gd")
const ASPECT := {"memory.postcard":360.0/262, "memory.cover":264.0/336, "memory.spread":264.0/336}

static func create(info: Dictionary) -> Control:
	match info.section:
		"album":
			var paper := Postcard.new()
			paper.miniature = true
			paper.choice = info.choice
			paper.together = info.together
			return paper
		"club","spread":
			var issue := Issue.new()
			issue.configure(info.topic,info.inside,info.title,info.caption)
			return issue
		"card":
			var card := TextureRect.new()
			card.texture = load(info.art)
			card.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			card.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			return card
	return Control.new()
