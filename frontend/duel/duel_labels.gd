extends RefCounted
## 无状态的决斗表现标签。每次渲染时向桥接层获取当前语言的译文。

static func session_title(session: Dictionary, player: String, go_first: bool, engine: String) -> String:
	var engine_tag: String = BackendBridge.format_ui_text("duel.engine.session_tag", {
		"engine": BackendBridge.get_ocg_engine_label(engine),
	})
	if session.get("solitaire_hand_test", false):
		var fixed_order := bool(session.get("no_shuffle_deck", false))
		return BackendBridge.format_ui_text("duel.launch.practice", {
			"shuffle": BackendBridge.ui_text("duel.launch.unshuffled" if fixed_order else "duel.launch.shuffled"),
			"order": BackendBridge.ui_text("duel.launch.first" if go_first else "duel.launch.second"),
			"count": session.get("start_hand", "—"),
		}) + engine_tag
	if session.get("is_tag", false):
		return BackendBridge.format_ui_text("duel.launch.tag", {
			"engine": engine_tag,
			"lp": session.get("start_lp", "—"),
			"player": player,
			"partner": session.get("partner_name", BackendBridge.ui_text("duel.players.partner")),
			"opponent": session.get("opponent_name", BackendBridge.ui_text("duel.players.opponent")),
			"opponent_partner": session.get("opponent2_name", BackendBridge.ui_text("duel.players.opponent_partner")),
		})
	var key := "duel.launch.match" if session.get("is_match", false) else "duel.launch.versus"
	return BackendBridge.format_ui_text(key, {
		"player": session.get("player_deck", ""),
		"opponent": session.get("bot_deck", ""),
		"engine": engine_tag,
	})


static func summon_log_label(cat: String) -> String:
	match cat:
		"fusion": return BackendBridge.ui_text("duel.summon.fusion")
		"synchro": return BackendBridge.ui_text("duel.summon.synchro")
		"xyz": return BackendBridge.ui_text("duel.summon.xyz")
		"link": return BackendBridge.ui_text("duel.summon.link")
		"ritual": return BackendBridge.ui_text("duel.summon.ritual")
		"pendulum": return BackendBridge.ui_text("duel.summon.pendulum")
		"tribute_high", "tribute_mid": return BackendBridge.ui_text("duel.summon.tribute")
		"flip": return BackendBridge.ui_text("duel.summon.flip")
		"special", "special_high": return BackendBridge.ui_text("duel.summon.special")
		_: return BackendBridge.ui_text("duel.summon.normal")


static func log_zone_tag(zk: String) -> String:
	if zk == "": return ""
	if zk == "shared:EMZ_L": return BackendBridge.ui_text("duel.zone.extra_left")
	if zk == "shared:EMZ_R": return BackendBridge.ui_text("duel.zone.extra_right")
	if zk.begins_with("self:"): return BackendBridge.format_ui_text("duel.zone.player_short", {"zone": zk.substr(5)})
	if zk.begins_with("oppo:"): return BackendBridge.format_ui_text("duel.zone.opponent_short", {"zone": zk.substr(5)})
	return zk


static func sanitize_player_hint(raw: String) -> String:
	var s := raw.strip_edges()
	return s if s != "" else BackendBridge.ui_text("duel.prompt.pick_target")


static func inspector_location_badge(card_data: Dictionary, loc_str: String) -> String:
	if loc_str == "":
		return ""
	var side_str: String = String(card_data.get("side", "")).to_lower()
	var is_opp: bool = side_str == "oppo" or side_str == "opponent" or int(card_data.get("controller", 0)) == 1
	return _location_badge(loc_str, is_opp)


static func _location_badge(loc_str: String, is_opponent: bool) -> String:
	var location: String
	if loc_str.contains("hand"): location = BackendBridge.ui_text("duel.zone.hand")
	elif loc_str.contains("monster"): location = BackendBridge.ui_text("duel.zone.monster")
	elif loc_str.contains("spell") or loc_str.contains("field"): location = BackendBridge.ui_text("duel.zone.spell")
	elif loc_str.contains("grave"): location = BackendBridge.ui_text("duel.zone.grave")
	elif loc_str.contains("removed") or loc_str.contains("banish"): location = BackendBridge.ui_text("duel.zone.removed")
	elif loc_str.contains("extra"): location = BackendBridge.ui_text("duel.zone.extra")
	elif loc_str.contains("deck"): location = BackendBridge.ui_text("duel.zone.deck")
	else: return ""
	return BackendBridge.format_ui_text("duel.zone.badge", {"side": BackendBridge.ui_text("duel.players.opponent") if is_opponent else BackendBridge.ui_text("duel.players.self"), "location": location})


static func short_verb(kind: String, full_label: String) -> String:
	match kind:
		"summon": return BackendBridge.ui_text("duel.summon.normal")
		"spsummon": return BackendBridge.ui_text("duel.summon.special")
		"flipsummon": return BackendBridge.ui_text("duel.summon.flip")
		"set_monster": return BackendBridge.ui_text("duel.verb.set_monster")
		"set_spell": return BackendBridge.ui_text("duel.verb.set_spell")
		"repos": return BackendBridge.ui_text("duel.verb.repos")
		"attack": return BackendBridge.ui_text("duel.log.attack")
		"activate": return BackendBridge.ui_text("duel.verb.activate")
		_:
			var clean := full_label.strip_edges()
			var dash := clean.find("—")
			if dash > 0:
				clean = clean.substr(0, dash).strip_edges()
			return clean.substr(0, 6) if clean.length() > 6 else clean


static func short_modal_title(ptype: String, hint: String) -> String:
	match ptype:
		"select_chain": return BackendBridge.ui_text("duel.decision.chain")
		"select_effect_yn", "select_effectyn": return BackendBridge.ui_text("duel.decision.effect")
		"select_yes_no", "select_yesno": return BackendBridge.ui_text("duel.decision.confirm")
		"select_card": return hint if hint.length() <= 34 else BackendBridge.ui_text("duel.decision.card")
		"select_tribute": return BackendBridge.ui_text("duel.decision.tribute")
		"select_unselect": return BackendBridge.ui_text("duel.decision.material")
		"select_sum": return BackendBridge.ui_text("duel.decision.sum")
		"sort_card": return BackendBridge.ui_text("duel.decision.sort_card")
		"sort_chain": return BackendBridge.ui_text("duel.decision.sort_chain")
		"select_counter": return BackendBridge.ui_text("duel.decision.counter")
		"announce_card", "announce_card_filter": return BackendBridge.ui_text("duel.decision.announce_card")
		"announce_attrib": return BackendBridge.ui_text("duel.decision.announce_attribute")
		"announce_race": return BackendBridge.ui_text("duel.decision.announce_race")
		"announce_number": return BackendBridge.ui_text("duel.decision.announce_number")
		"select_position": return BackendBridge.ui_text("duel.decision.position")
		"select_option": return BackendBridge.ui_text("duel.decision.option")
		"rock_paper_scissors": return BackendBridge.ui_text("duel.decision.rps")
		"select_turn_order": return BackendBridge.ui_text("duel.decision.turn_order")
		_: return hint.substr(0, 34)


static func zone_badge(kind: String, zone: String, is_opponent: bool) -> String:
	var loc := _location_badge(zone.to_lower(), is_opponent)
	if kind == "chain_activate" or kind == "activate":
		return (BackendBridge.format_ui_text("duel.zone.activate", {"location": loc})) if loc != "" else BackendBridge.ui_text("duel.verb.activate")
	return loc if loc != "" else BackendBridge.ui_text("duel.prompt.option")


static func phase_label(phase: String) -> String:
	match phase:
		"Draw": return BackendBridge.ui_text("duel.phase.draw")
		"Standby": return BackendBridge.ui_text("duel.phase.standby")
		"Main1": return BackendBridge.ui_text("duel.phase.main_one")
		"Battle", "BattleStart": return BackendBridge.ui_text("duel.phase.battle")
		"BattleStep": return BackendBridge.ui_text("duel.phase.battle_step")
		"Damage": return BackendBridge.ui_text("duel.phase.damage")
		"DamageCal": return BackendBridge.ui_text("duel.phase.calculation")
		"Main2": return BackendBridge.ui_text("duel.phase.main_two")
		"End": return BackendBridge.ui_text("duel.phase.end")
		_: return phase


static func turn_label(actor: String, teammate: bool, player: bool, tag: bool) -> String:
	if teammate:
		return BackendBridge.format_ui_text("duel.log.teammate_turn", {"actor": actor})
	if player:
		return BackendBridge.ui_text("duel.log.your_turn")
	if tag and actor != "":
		return BackendBridge.format_ui_text("duel.log.named_opponent_turn", {"actor": actor})
	return BackendBridge.ui_text("duel.log.opponent_turn")


static func turn_hint(actor: String, teammate: bool, player: bool) -> String:
	if teammate:
		return BackendBridge.format_ui_text("duel.log.teammate_acting", {"actor": actor})
	return BackendBridge.ui_text("duel.log.ready") if player else BackendBridge.ui_text("duel.log.thinking")


static func enabled(value: bool) -> String:
	return BackendBridge.ui_text("duel.settings.enabled") if value else BackendBridge.ui_text("duel.settings.disabled")


static func catalog_scripts(directories: int, archives: int) -> String:
	if directories > 0 and archives > 0:
		return BackendBridge.format_ui_text("duel.launch.script_both", {"directories": directories, "archives": archives})
	if directories > 0:
		return BackendBridge.format_ui_text("duel.launch.script_directories", {"count": directories})
	return BackendBridge.format_ui_text("duel.launch.script_archives", {"count": archives})


static func catalog_art(directories: int, fields: int, packed: int) -> String:
	var extra: String = ""
	if fields > 0:
		extra = BackendBridge.ui_text("duel.launch.field_art")
	elif packed > 0:
		extra = BackendBridge.format_ui_text("duel.launch.pack_art", {"count": packed})
	return BackendBridge.format_ui_text("duel.launch.art", {"count": directories, "extra": extra})
