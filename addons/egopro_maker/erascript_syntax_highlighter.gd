@tool
class_name EraScriptSyntaxHighlighter
extends EditorSyntaxHighlighter
## EraScript (.ers / .erc / .erk) 语法高亮器（支持 @ 统一口上指令、.erc 数据段与现代 C#/TS/Jai 语法）

const COL_DEFAULT := Color(0.88, 0.91, 0.96)
const COL_COMMENT := Color(0.46, 0.54, 0.62)
const COL_STRING := Color(0.62, 0.88, 0.56)
const COL_NUMBER := Color(0.95, 0.72, 0.44)
const COL_DIRECTIVE := Color(0.99, 0.56, 0.78)
const COL_KEYWORD := Color(0.50, 0.78, 1.00)
const COL_TYPE := Color(0.48, 0.90, 0.84)
const COL_ERC_BLOCK := Color(1.00, 0.84, 0.42)
const COL_FUNC := Color(0.86, 0.78, 1.00)
const COL_SYMBOL := Color(0.72, 0.78, 0.86)

const KEYWORDS: Dictionary = {
	"let": true, "const": true, "var": true, "function": true, "fn": true,
	"class": true, "struct": true, "record": true, "enum": true, "interface": true,
	"if": true, "else": true, "elif": true, "switch": true, "match": true, "case": true, "default": true,
	"for": true, "while": true, "in": true, "of": true, "break": true, "continue": true, "return": true,
	"defer": true, "using": true, "import": true, "export": true, "from": true, "as": true,
	"new": true, "this": true, "true": true, "false": true, "null": true, "void": true,
	"async": true, "await": true, "yield": true, "try": true, "catch": true, "finally": true, "throw": true,
	"and": true, "or": true, "not": true, "local": true, "then": true, "do": true, "end": true,
}

const TYPES: Dictionary = {
	"int": true, "float": true, "number": true, "bool": true, "string": true, "any": true,
	"Array": true, "List": true, "Map": true, "Dict": true, "Table": true, "Result": true, "Option": true,
	"Chara": true, "Duel": true, "World": true, "Ui": true, "Era": true, "Rng": true,
}

const ERC_BLOCKS: Dictionary = {
	"chara": true, "character": true, "talent": true, "item": true, "location": true,
	"flag": true, "ability": true, "abl": true, "base": true, "exp": true, "mark": true,
	"game": true, "defaults": true, "deck": true, "card": true, "scene": true, "mod": true,
}


func _get_name() -> String:
	return "EraScript (.ers/.erc/.erk)"


func _get_supported_languages() -> PackedStringArray:
	return PackedStringArray(["ers", "erc", "erk", "erascript", "TextFile"])


func _create() -> EditorSyntaxHighlighter:
	return EraScriptSyntaxHighlighter.new()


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

		# 1. 行注释 // 或 #（在非指令行）或 --
		if (ch == "/" and next_ch == "/") or (ch == "-" and next_ch == "-"):
			if last_col != COL_COMMENT:
				result[i] = {"color": COL_COMMENT}
			break

		# 2. 块注释 /* ... */
		if ch == "/" and next_ch == "*":
			result[i] = {"color": COL_COMMENT}
			last_col = COL_COMMENT
			var close_pos: int = line_text.find("*/", i + 2)
			if close_pos >= 0:
				i = close_pos + 2
				continue
			break

		# 3. 字符串 "..." 或 '...' 或 `...`
		if ch == "\"" or ch == "'" or ch == "`":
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

		# 4. @ 统一口上/事件指令 (@TALK, @EVENT, @KOJO, @CHOICE, @IF, @DO, @RETURN...)
		if ch == "@":
			var start_i: int = i
			i += 1
			while i < line_len and _is_ident_char(line_text[i]):
				i += 1
			if last_col != COL_DIRECTIVE:
				result[start_i] = {"color": COL_DIRECTIVE}
				last_col = COL_DIRECTIVE
			continue

		# 5. 数字字面量 (含 0x 十六进制)
		if _is_digit(ch):
			var start_i: int = i
			if ch == "0" and (next_ch == "x" or next_ch == "X"):
				i += 2
				while i < line_len and _is_hex_char(line_text[i]):
					i += 1
			else:
				while i < line_len and (_is_digit(line_text[i]) or line_text[i] == "." or line_text[i] == "_"):
					i += 1
			if last_col != COL_NUMBER:
				result[start_i] = {"color": COL_NUMBER}
				last_col = COL_NUMBER
			continue

		# 6. 标识符 / 关键字 / .erc 配置段 / 函数调用
		if _is_ident_start(ch):
			var start_i: int = i
			i += 1
			while i < line_len and _is_ident_char(line_text[i]):
				i += 1
			var word: String = line_text.substr(start_i, i - start_i)
			var col: Color = COL_DEFAULT
			if KEYWORDS.has(word):
				col = COL_KEYWORD
			elif ERC_BLOCKS.has(word):
				col = COL_ERC_BLOCK
			elif TYPES.has(word):
				col = COL_TYPE
			elif i < line_len and line_text[i] == "(":
				col = COL_FUNC
			if last_col != col:
				result[start_i] = {"color": col}
				last_col = col
			continue

		# 7. 标点符号
		if ch != " " and ch != "\t":
			if last_col != COL_SYMBOL:
				result[i] = {"color": COL_SYMBOL}
				last_col = COL_SYMBOL
		i += 1

	return result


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
