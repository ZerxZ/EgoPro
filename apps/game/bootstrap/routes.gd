extends RefCounted

# 页面 ID 来自应用流程。只有宿主知道功能场景的挂载位置。
const PAGES := {
	"home": "lobby/home/home",
	"arena": "duel/arena/arena",
	"duel": "duel/match/match",
	"title": "lobby/title/title",
	"profiles": "profiles/slots/slots",
	"registration": "profiles/registration/registration",
	"draft": "decks/draft/draft",
	"workshop": "decks/workshop/workshop",
	"practice": "decks/practice/practice",
	"city": "world/city/city",
	"rest": "world/rest/rest",
	"dialogue": "story/dialogue/dialogue",
	"letter": "story/letter/letter"
}

static func instantiate(page: String) -> Control:
	var scene := load("res://features/%s.tscn" % PAGES[page]) as PackedScene
	return scene.instantiate()
