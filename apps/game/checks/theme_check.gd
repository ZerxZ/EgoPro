extends RefCounted

# Use the actual settings, preference file, cast refresh and lobby reload.
static func run(flow: Node) -> void:
	var root := flow.get_tree().root
	await flow._press("Settings")
	await flow.capture_frame("34-sound")
	await flow._press("SoundEffects")
	await flow._press("DuelMusicSetting")
	if root.get_meta("sound_effects") or not root.get_meta("duel_music_muted"):
		flow._fail("audio settings did not turn off independently")
		return
	await flow._press("ThemePicker")
	await flow._press("Theme_tide")
	await flow._page("home","34-theme")
	await flow._press("ThemeCancel")
	if flow.failed: return
	if root.get_meta("ui_theme") != "sky" or root.gui_get_focus_owner() != flow.app.current.find_child("ThemePicker",true,false):
		flow._fail("cancel lost original theme or focus")
		return
	await flow._press("ThemePicker")
	await flow._press("Theme_dusk")
	await flow._press("ThemeApply")
	await flow._page("home","34-dusk")
	await flow._press("Reload")
	await flow._page("home")
	if root.get_meta("ui_theme") != "dusk":
		flow._fail("theme preset lost on reload")
		return
	await flow._press("Settings")
	if root.get_meta("sound_effects") or not root.get_meta("duel_music_muted"):
		flow._fail("audio settings lost on reload")
		return
	await flow._press("DuelMusicSetting")
	await flow._press("SoundEffects")
	await flow._press("ThemePicker")
	var accent := flow.app.current.find_child("ThemeAccent",true,false) as ColorPickerButton
	if not accent:
		flow._fail("missing custom palette")
		return
	await flow._press("ThemeAccent")
	if not accent.get_popup().visible or not accent.get_picker().hex_visible:
		flow._fail("HEX picker unavailable")
		return
	accent.get_popup().hide()
	await flow._settle()
	accent.color = Color("5eebc5")
	accent.color_changed.emit(accent.color)
	await flow._page("home","34-custom")
	await flow._press("ThemeApply")
	await flow._press("Reload")
	await flow._page("home","34-reload")
	if "34-table" in flow.shot_names:
		await flow._press("Watch")
		await flow._page("arena","34-table")
		await flow._press("Back")
		await flow._page("home")
	if "34-story" in flow.shot_names:
		await flow._press("New")
		await flow._page("dialogue","34-story")
		var group := flow.app.current.find_child("Group",true,false) as TextureRect
		if flow.app.current.tall and (not group or not group.visible or group.size.y < 300):
			flow._fail("portrait scene missing group illustration")
			return
		var before: int = flow.app.revision
		await flow._click(flow.app.size * Vector2(0.5,0.44))
		if flow.app.screen != "dialogue" or flow.app.revision != before + 1:
			flow._fail("one tap on the stage should advance one line")
			return
		await flow._press("Back")
		await flow._page("home")
	if root.get_meta("ui_theme") != "custom" or not str(root.get_meta("ui_custom")).to_lower().begins_with("#5eebc5,"):
		flow._fail("custom color lost on reload")
		return
	await flow._press("Settings")
	await flow._press("ThemePicker")
	await flow._press("ThemeReset")
	await flow._press("ThemeApply")
	await flow._page("home")
	if root.get_meta("ui_theme") != "sky" or root.get_meta("ui_custom").is_empty():
		flow._fail("reset should keep the saved custom palette")
		return
	if flow.failed: return
	print("GAME FLOW OK / theme preview, cancel, apply, custom, reload and reset")
	flow.get_tree().quit(0)
