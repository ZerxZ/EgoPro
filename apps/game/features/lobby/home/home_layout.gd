extends RefCounted

static func position_controls(size: Vector2, tall: bool, put: Callable, stage: Control, saved: bool, speaker: bool) -> void:
	var w := size.x
	var h := size.y
	var primary := "Resume" if saved else "New"
	put.call("Profile",24,22,350,72)
	var x := w-680
	if tall:
		put.call("Count",w-301,30,128,56)
		put.call("Decks",w-164,30,140,56)
		put.call("Reload",w-424,106,120,54)
		put.call("Settings",w-294,106,114,54)
		put.call("About",w-170,106,146,54)
	else:
		put.call("Count",x-20,28,125,56)
		put.call("Decks",x+115,28,138,56)
		put.call("Reload",x+269,28,112,56)
		put.call("Settings",x+393,28,110,56)
		put.call("About",x+515,28,141,56)
	put.call("Swap",24,114,82,86)
	var menu_w := minf(480,w*0.324) if not tall else w-48
	var menu_x := w-menu_w-24
	var base := h-24-(105 if tall else 0)
	var dock_w := minf(menu_x-52,836) if not tall else w-48
	var step := (dock_w+6)/4.0
	for i in 4:
		put.call(["DeckHub","Draw","Arena","Cast"][i],24+i*step,h-113,step-6,89)
	put.call("Loadout",menu_x,base-343,menu_w,63)
	put.call("Watch",menu_x,base-269,menu_w/2-6,68)
	put.call("Duel",menu_x+menu_w/2+6,base-269,menu_w/2-6,68)
	put.call(primary,menu_x,base-187,menu_w,108)
	if saved: put.call("New",menu_x,base-65,menu_w/2-6,65)
	put.call("Profiles",menu_x+(menu_w/2+6 if saved else 0.0),base-65,menu_w/2-6 if saved else menu_w,65)
	var summary_w := 258.0
	var banner_y := base-454 if tall else h-215
	var banner_h := 96 if tall else 88
	put.call("Chapter",24,banner_y,summary_w,banner_h)
	if speaker:
		put.call("Greet",36+summary_w,banner_y,dock_w-summary_w-12,banner_h)
	if tall:
		stage.position = Vector2(18,190)
		stage.size = Vector2(w-36,base-548)
	else:
		stage.position = Vector2(0,94)
		stage.size = Vector2(menu_x+68,h-94)
