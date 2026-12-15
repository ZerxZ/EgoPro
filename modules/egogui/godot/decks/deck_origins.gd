extends RefCounted
## 来源由宿主确认，筛选项和牌盒共用同一份显示名。未启用的电脑客户端提供直接设置入口。

signal filtered
signal configure

const Ui := preload("editor_style.gd")
const KINDS := {"all":"library.all","personal":"library.mine","base":"library.base","mod":"library.mod",
	"mdpro":"workshop.local_mdpro","ygopro":"workshop.local_ygopro","ygopro2":"workshop.local_ygopro2"}
const CLIENTS := ["mdpro","ygopro","ygopro2"]

var selected := "all"
var _words: Dictionary
var _buttons := {}
var _counts := {}
var _manage := true

func setup(parent: HBoxContainer, words: Dictionary, desktop: bool, manage := true) -> void:
	_words = words
	_manage = manage
	for key: String in KINDS:
		if not desktop and key in CLIENTS: continue
		var button := Ui.button(parent,"Origin_"+key,"",false,true)
		button.pressed.connect(_pick.bind(key))
		_buttons[key] = button
	adapt(parent)

func adapt(parent: HBoxContainer) -> void:
	var compact := parent.size.x<1010
	parent.add_theme_constant_override("separation",7 if compact else 12)
	for button: Button in _buttons.values():
		button.add_theme_font_size_override("font_size",16 if compact else 20)

static func caption(item: Dictionary, words: Dictionary) -> String:
	var origin: String = words[KINDS[item.source]]
	if item.source=="mod": origin = words["library.addon"].format({"name":item.addon})
	if item.get("bot",false): origin = words["library.bot"].format({"source":origin})
	return origin

func update(items: Array, loading: bool) -> void:
	_counts.clear()
	for item: Dictionary in items:
		_counts[item.source] = _counts.get(item.source,0)+1
		item.origin = caption(item,_words)
	if not loading and selected in CLIENTS and not _counts.has(selected): selected = "all"
	for key: String in _buttons:
		var btn: Button = _buttons[key]
		var client := key in CLIENTS
		var count: int = _counts.get(key,0)
		btn.visible = _manage or count>0 or key=="all"
		var absent := client and count==0
		btn.disabled = loading and client
		btn.tooltip_text = _words["library.origin_hint"] if absent else ""
		btn.text = _words[KINDS[key]]
		if key!="all":
			var suffix := ("…" if loading else "＋") if absent else str(count)
			btn.text += "  "+suffix
		Ui.select(btn,selected==key)

func _pick(key: String) -> void:
	if key in CLIENTS and not _counts.has(key):
		configure.emit()
		return
	if selected==key: return
	selected = key
	for kind: String in _buttons: Ui.select(_buttons[kind],kind==selected)
	filtered.emit()
