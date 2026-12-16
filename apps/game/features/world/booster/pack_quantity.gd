extends VBoxContainer
## 只在本次报价中选择，数量、张数和余额均来自同一项。

signal selected(count: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const MIST := Color("a6dcff")

var count := 1
var _words: Dictionary
var _quote: Dictionary
var _less: Button
var _more: Button
var _amount: Label
var _fee: Label
var _balance: Label

func setup(words: Dictionary, quote: Dictionary, preferred := 1) -> void:
	_words = words
	_quote = quote
	add_theme_constant_override("separation",16)
	var stepper := Skylight.row(self,14)
	_less = _button(stepper,"PackLess","−",_step.bind(-1))
	_amount = Skylight.label("",32,Color.WHITE)
	_amount.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_amount)
	stepper.add_child(_amount)
	_more = _button(stepper,"PackMore","＋",_step.bind(1))
	var quick := Skylight.row(self,12)
	var limit: Dictionary = quote.options.back()
	for n in [1,5]:
		if n >= limit.count: continue
		var btn := _button(quick,"Pack"+str(n),"× "+str(n),_select.bind(n))
		Skylight.fill(btn)
	Skylight.fill(_button(quick,"PackMax",words["booster.limit"].format(limit),_select.bind(limit.count),true))
	quick.visible = limit.count > 1
	_less.visible = quick.visible
	_more.visible = quick.visible
	var strip := PanelContainer.new()
	strip.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	add_child(strip)
	var change := Skylight.column(Skylight.pad(strip,24,16),4)
	_fee = Skylight.label("",23,MIST)
	_balance = Skylight.label("",32,Palette.gold())
	change.add_child(_fee)
	change.add_child(_balance)
	_select(clampi(preferred,1,limit.count))

func _button(row: Control, id: String, caption: String, callback: Callable, primary := false) -> Button:
	var btn := Skylight.button(caption,primary)
	btn.name = id
	btn.pressed.connect(callback)
	row.add_child(btn)
	return btn

func _step(delta: int) -> void:
	_select(count+delta)

func _select(next: int) -> void:
	if next < 1 or next > _quote.options.size(): return
	count = next
	var offer: Dictionary = _quote.options[count-1]
	_amount.text = _words["booster.batch"].format(offer)
	_fee.text = _words["booster.consume" if _quote.stock else "booster.fee"].format(offer)
	_balance.text = _words["booster.after"].format(offer)
	if count == 1 and _less.has_focus(): _more.grab_focus()
	if count == _quote.options.size() and _more.has_focus(): _less.grab_focus()
	_less.disabled = count == 1
	_more.disabled = count == _quote.options.size()
	selected.emit(count)
