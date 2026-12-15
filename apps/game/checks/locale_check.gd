extends SceneTree

var _model: Dictionary = {}


func _initialize() -> void:
	_check.call_deferred()


func _check() -> void:
	if OS.get_environment("EGOPRO_GAME_SLOTS").strip_edges().is_empty():
		push_error("Locale check requires isolated game profiles.")
		quit(1)
		return
	var backend = preload("res://bridge/BackendBridge.cs").new()
	root.add_child(backend)
	backend.Changed.connect(func(view: Dictionary) -> void: _model = view)
	backend.Rejected.connect(func(reason: String) -> void: push_error(reason))
	for locale in ["ja_JP", "fr_FR"]:
		TranslationServer.set_locale(locale)
		_model = {}
		backend.Boot()
		var texts: Dictionary = _model.get("text", {})
		var title := "潮風の便り" if locale == "ja_JP" else "潮汐来信"
		var letter := "姿を消した店主から、今日、一通の手紙が届いた。" if locale == "ja_JP" else "失踪的店主，在今天寄来了一封信。"
		if texts.get("title.story") != title or texts.get("title.line") != letter:
			push_error("Unexpected title text for " + locale)
			quit(1)
			return
		if _model.get("screen") == "title":
			backend.Dispatch(_model.revision, "enter", {})
		var expected := "竜宮青璃" if locale == "ja_JP" else "龙宫青璃"
		var resident: Dictionary = {}
		for person in _model.get("residents", []):
			if person.id == "ryugu_aori":
				resident = person
		var monster: Dictionary = resident.get("monster", {})
		if resident.get("name") != expected or monster.get("name") != expected:
			push_error("Unexpected resident or card name for " + locale)
			quit(1)
			return
		var effect := "③：自分フィールドに青音" if locale == "ja_JP" else "③：青音"
		if not monster.get("description", "").contains(effect):
			push_error("Unexpected card effect for " + locale)
			quit(1)
			return
	print("LOCALE OK")
	quit(0)
