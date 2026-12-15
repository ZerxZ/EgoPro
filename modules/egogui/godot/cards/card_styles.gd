extends RefCounted
## Ego 保留原来的偏好值。更换系列时保留版式，切换版式时保留系列。

const EGO := ["framed", "full", "full_rules"]
const RD := ["rd_framed", "rd_full", "rd_full_rules"]


static func is_rd(mode: String) -> bool:
	return mode in RD


static func base(mode: String) -> String:
	return mode.trim_prefix("rd_")


static func next(mode: String) -> String:
	var series := RD if is_rd(mode) else EGO
	return series[(series.find(mode) + 1) % series.size()]


static func other(mode: String) -> String:
	return base(mode) if is_rd(mode) else "rd_" + mode


static func series_key(mode: String) -> String:
	return "design.rd" if is_rd(mode) else "design.ego"


static func series_caption(mode: String, words: Dictionary) -> String:
	return words["design.series"].format({"series": words[series_key(mode)]})


static func series_hint(mode: String, words: Dictionary) -> String:
	return words["design.switch_series"].format({
		"current": words[series_key(mode)], "target": words[series_key(other(mode))]})
