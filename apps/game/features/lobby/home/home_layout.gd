extends RefCounted

const Dock := preload("home_dock.gd")

static func position_controls(size: Vector2, tall: bool, put: Callable, stage: Control, saved: bool, speaker: bool) -> void:
	var w := size.x
	var h := size.y
	put.call("Profile",28,22,336,76)
	var top := 111 if tall else 27
	var tools := w-371
	var count_x := w-324 if tall else tools-324
	put.call("Count",count_x,27,135,58)
	put.call("Decks",count_x+148,27,150,58)
	put.call("Reload",tools,top,104,58)
	put.call("About",tools+115,top,104,58)
	put.call("Settings",tools+230,top,114,58)

	var dock_width := minf(w-32,1730)
	var step := dock_width/Dock.ITEMS.size()
	put.call("Dock",0,h-174,w,174)
	for i in Dock.ITEMS.size():
		put.call(Dock.ITEMS[i],(w-dock_width)*0.5+i*step,h-132,step,132)
	var primary := "Resume" if saved else "New"
	var cta_width := 324 if tall else 370
	var y := h-285
	put.call(primary,w-cta_width-36,y,cta_width,110)
	if saved: put.call("New",w-182,y-70,148,55)
	put.call("Chapter",36,y+3,328,104)
	if speaker:
		put.call("Greet",w-385,201 if tall else h*0.415,352,126)
	stage.position = Vector2(0,maxf(340,h-1090) if tall else 78)
	stage.size = Vector2(w if tall else w*0.765,h-stage.position.y)
