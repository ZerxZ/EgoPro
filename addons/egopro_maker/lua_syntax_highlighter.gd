@tool
class_name LuaSyntaxHighlighter
extends EditorSyntaxHighlighter
## Lua / OCGCore 卡牌脚本 (.lua) 语法高亮器

const COL_DEFAULT := Color(0.88, 0.91, 0.96)
const COL_COMMENT := Color(0.45, 0.55, 0.62)
const COL_STRING := Color(0.62, 0.88, 0.56)
const COL_NUMBER := Color(0.96, 0.72, 0.44)
const COL_KEYWORD := Color(0.50, 0.78, 1.00)
const COL_OCG_API := Color(0.44, 0.92, 0.84)
const COL_OCG_CONST := Color(1.00, 0.82, 0.44)
const COL_FUNC := Color(0.86, 0.78, 1.00)
const COL_SYMBOL := Color(0.72, 0.78, 0.86)

const LUA_KEYWORDS: Dictionary = {
	"and": true, "break": true, "do": true, "else": true, "elseif": true, "end": true,
	"false": true, "for": true, "function": true, "goto": true, "if": true, "in": true,
	"local": true, "nil": true, "not": true, "or": true, "repeat": true, "return": true,
	"then": true, "true": true, "until": true, "while": true,
}

const OCG_GLOBALS: Dictionary = {
	"Duel": true, "Card": true, "Effect": true, "Group": true, "Auxiliary": true, "aux": true,
	"Debug": true, "GetID": true, "bit": true, "math": true, "table": true, "string": true,
	"pairs": true, "ipairs": true, "tonumber": true, "tostring": true, "type": true,
}


func _get_name() -> String:
	return "Lua (OCGCore Card Script)"


func _get_supported_languages() -> PackedStringArray:
	return PackedStringArray(["lua", "Lua", "TextFile"])


func _create() -> EditorSyntaxHighlighter:
	return LuaSyntaxHighlighter.new()


func _get_line_syntax_highlighting(line_idx: int) -> Dictionary:
	var result: Dictionary = {}
	var te: TextEdit = get_text_edit()
	if te == null:
		return result

	var line_text: String = te.get_line(line_idx)
	var line_len: int = line_text.length()
	if line_len == 0:
		return result

	var i: int = 0
	var last_col: Color = Color(-1.0, -1.0, -1.0, -1.0)

	while i < line_len:
		var ch: String = line_text[i]
		var next_ch: String = line_text[i + 1] if i + 1 < line_len else ""

		# 1. Lua 注释 --
		if ch == "-" and next_ch == "-":
			if last_col != COL_COMMENT:
				result[i] = {"color": COL_COMMENT}
			break

		# 2. 字符串 "..." 或 '...'
		if ch == "\"" or ch == "'":
			var quote: String = ch
			if last_col != COL_STRING:
				result[i] = {"color": COL_STRING}
				last_col = COL_STRING
			i += 1
			while i < line_len:
				var sc: String = line_text[i]
				if sc == "\\" and i + 1 < line_len:
					i += 2
					continue
				if sc == quote:
					i += 1
					break
				i += 1
			continue

		# 3. 数字（含 0x 十六进制常量）
		if _is_digit(ch):
			var start_i: int = i
			if ch == "0" and (next_ch == "x" or next_ch == "X"):
				i += 2
				while i < line_len and _is_hex_char(line_text[i]):
					i += 1
			else:
				while i < line_len and (_is_digit(line_text[i]) or line_text[i] == "."):
					i += 1
			if last_col != COL_NUMBER:
				result[start_i] = {"color": COL_NUMBER}
				last_col = COL_NUMBER
			continue

		# 4. 标识符 / Lua 关键字 / OCG API / OCG 全大写常量 (EFFECT_*, LOCATION_*, EVENT_*, CATEGORY_*)
		if _is_ident_start(ch):
			var start_i: int = i
			i += 1
			while i < line_len and _is_ident_char(line_text[i]):
				i += 1
			var word: String = line_text.substr(start_i, i - start_i)
			var col: Color = COL_DEFAULT
			if LUA_KEYWORDS.has(word):
				col = COL_KEYWORD
			elif OCG_GLOBALS.has(word):
				col = COL_OCG_API
			elif _is_ocg_constant(word):
				col = COL_OCG_CONST
			elif i < line_len and line_text[i] == "(":
				col = COL_FUNC
			if last_col != col:
				result[start_i] = {"color": col}
				last_col = col
			continue

		if ch != " " and ch != "\t":
			if last_col != COL_SYMBOL:
				result[i] = {"color": COL_SYMBOL}
				last_col = COL_SYMBOL
		i += 1

	return result


func _is_ocg_constant(word: String) -> bool:
	if word.length() < 4:
		return false
	return (
		word.begins_with("EFFECT_")
		or word.begins_with("LOCATION_")
		or word.begins_with("EVENT_")
		or word.begins_with("CATEGORY_")
		or word.begins_with("PHASE_")
		or word.begins_with("POS_")
		or word.begins_with("REASON_")
		or word.begins_with("TYPE_")
		or word.begins_with("RACE_")
		or word.begins_with("ATTRIBUTE_")
		or word.begins_with("RESET_")
		or word.begins_with("HINT_")
		or word.begins_with("TIMING_")
	)


func _is_digit(ch: String) -> bool:
	var code: int = ch.unicode_at(0)
	return code >= 48 and code <= 57


func _is_hex_char(ch: String) -> bool:
	var code: int = ch.unicode_at(0)
	return (code >= 48 and code <= 57) or (code >= 65 and code <= 70) or (code >= 97 and code <= 102)


func _is_ident_start(ch: String) -> bool:
	var code: int = ch.unicode_at(0)
	return (code >= 65 and code <= 90) or (code >= 97 and code <= 122) or ch == "_"


func _is_ident_char(ch: String) -> bool:
	return _is_ident_start(ch) or _is_digit(ch)
