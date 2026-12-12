namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public static string SanitizePlayerHint(string promptType, string? rawHint)
	{
		if (string.IsNullOrWhiteSpace(rawHint))
			return "请选择操作";

		string s = rawHint.Trim();

		// 1. 剥离面向 AI Agent 的协议提示尾巴（如 "（可传 actionIndex ...）" / "（每次提交 1 个 actionIndex...）"）
		string[] cutMarkers = ["（可传", "(可传", "（每次提交", "(每次提交"];
		foreach (string m in cutMarkers)
		{
			int idx = s.IndexOf(m, StringComparison.Ordinal);
			if (idx >= 0)
				s = s[..idx].Trim();
		}

		// 2. 清理 select_unselect 裸标题
		if (promptType.Equals("select_unselect", StringComparison.OrdinalIgnoreCase) && s == "逐步选卡")
			return "请选择素材 / 目标卡片（点击增减，满足条件后点击完成）";

		// 3. 参照 Master Duel / YGOPro2：精简 select_chain 冗余连锁上下文，严禁把上一环卡片全文和 @MonsterZone 塞进提示栏
		if (promptType.Equals("select_chain", StringComparison.OrdinalIgnoreCase))
		{
			var chainMatch = System.Text.RegularExpressions.Regex.Match(
				s,
				@"上一环\s*Chain\s*(\d+)\s*为\s*(我方|对方)\s*发动\s*「([^」]+)」");
			if (chainMatch.Success)
			{
				string prevChain = chainMatch.Groups[1].Value;
				string side = chainMatch.Groups[2].Value;
				string cardName = chainMatch.Groups[3].Value.Trim();
				return $"响应 Chain {prevChain} {side}「{cardName}」发动 · 是否连锁？";
			}

			int evIdx = s.IndexOf("最近场面事件：", StringComparison.Ordinal);
			if (evIdx >= 0)
			{
				string evBody = s[(evIdx + "最近场面事件：".Length)..].TrimEnd('）', ')', '。', ' ');
				evBody = System.Text.RegularExpressions.Regex.Replace(evBody, @"\s*\[[^\]]*\]", "").Trim();
				evBody = LocalizeRawZoneTokens(evBody);
				evBody = LocalizePhaseTokens(evBody);
				return string.IsNullOrWhiteSpace(evBody) ? "可发动连锁效果 · 是否连锁？" : $"可发动连锁效果 · {evBody}";
			}
			if (s.StartsWith("自由时点", StringComparison.Ordinal) || s.StartsWith("连锁响应询问", StringComparison.Ordinal))
				return "可发动连锁效果 · 是否连锁？";
		}

		// 4. 将原始英文区域与阶段标识翻译为玩家自然中文
		s = LocalizeRawZoneTokens(s);
		s = LocalizePhaseTokens(s);

		// 5. 修复重复问号与冗余后缀
		s = s.Replace("：是否在该时点发动诱发效果？？", "？")
			.Replace("：是否在该时点发动诱发效果？", "？")
			.Replace("？？", "？")
			.Replace("??", "？");

		return string.IsNullOrWhiteSpace(s) ? "请选择操作" : s;
	}

	private static string LocalizeRawZoneTokens(string s)
	{
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?MonsterZone\[(\d+)\]", m =>
		{
			int slot = int.TryParse(m.Groups[1].Value, out int n) ? n + 1 : 1;
			string prefix = m.Value.StartsWith("我方.", StringComparison.Ordinal) ? "我方" : (m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方" : "");
			return slot > 5 ? $"{prefix}额外怪兽区" : $"{prefix}怪兽区#{slot}";
		});
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?SpellZone\[(\d+)\]", m =>
		{
			int slot = int.TryParse(m.Groups[1].Value, out int n) ? n + 1 : 1;
			string prefix = m.Value.StartsWith("我方.", StringComparison.Ordinal) ? "我方" : (m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方" : "");
			return slot == 6 ? $"{prefix}场地区" : $"{prefix}魔陷区#{slot}";
		});
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Hand\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方手牌" : "手牌");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Grave\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方墓地" : "墓地");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Removed\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方除外区" : "除外区");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Extra\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方额外卡组" : "额外卡组");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Deck\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方卡组" : "卡组");

		// 清理裸 @MonsterZone / @SpellZone 等无索引区域标记
		s = s.Replace("@MonsterZone", "（怪兽区）")
			.Replace("@SpellZone", "（魔陷区）")
			.Replace("@Hand", "（手牌）")
			.Replace("@Grave", "（墓地）")
			.Replace("@Removed", "（除外区）")
			.Replace("@Extra", "（额外卡组）")
			.Replace("@Deck", "（卡组）");
		return s;
	}

	private static string LocalizePhaseTokens(string s) =>
		s.Replace("进入阶段：Draw", "进入抽卡阶段")
			.Replace("进入阶段：Standby", "进入准备阶段")
			.Replace("进入阶段：Main1", "进入主要阶段1")
			.Replace("进入阶段：BattleStart", "进入战斗阶段")
			.Replace("进入阶段：Battle", "进入战斗阶段")
			.Replace("进入阶段：Main2", "进入主要阶段2")
			.Replace("进入阶段：End", "进入结束阶段");

	/// <summary>
	/// 参照 Master Duel / YGOPro2：仅在存在明确的卡片脚本效果标签（<c>str1..str16</c> 或同卡多效果区分）时返回短标签，
	/// 绝不把卡面全文截断后重复贴在候选卡格或弹窗里（完整卡文统一在左侧卡详面板浏览）。
	/// </summary>
	public static string SanitizeChoiceEffectTag(
		string promptType,
		int effectDescription,
		string? rawEffectText,
		string? cardName,
		string? cardDesc,
		bool multiEffectSameCard = false)
	{
		if (!promptType.Equals("select_chain", StringComparison.OrdinalIgnoreCase) &&
			!promptType.Equals("select_effect_yn", StringComparison.OrdinalIgnoreCase) &&
			!promptType.Equals("select_effectyn", StringComparison.OrdinalIgnoreCase))
			return "";

		if (effectDescription <= 0 || string.IsNullOrWhiteSpace(rawEffectText))
			return "";

		string cleaned = ExtractDistinctEffectLabel(rawEffectText, cardName, cardDesc, out string? fallbackIndexTag);
		if (!string.IsNullOrEmpty(cleaned))
		{
			cleaned = cleaned.Replace("\r", "").Replace("\n", " ").Trim();
			return cleaned.Length > 26 ? cleaned[..26] + "…" : cleaned;
		}

		// 若 cards.cdb 无自定义 str1..str16 文本，仅在同一张卡有多个可发动效果时展示「效果 #1 / #2」以供区分
		return multiEffectSameCard && !string.IsNullOrEmpty(fallbackIndexTag) ? fallbackIndexTag : "";
	}

	/// <summary>
	/// 为 <c>select_effect_yn</c> 清洗明确脚本效果文本；若仅为卡文全文回退，返回空串由面板直接展示干净卡文，避免重复。
	/// </summary>
	public static string SanitizeEffectDetailText(int effectDescription, string? rawEffectText, string? cardName, string? cardDesc)
	{
		if (effectDescription <= 0 || string.IsNullOrWhiteSpace(rawEffectText))
			return "";

		string cleaned = ExtractDistinctEffectLabel(rawEffectText, cardName, cardDesc, out _);
		return cleaned;
	}

	private static string ExtractDistinctEffectLabel(string rawEffectText, string? cardName, string? cardDesc, out string? fallbackIndexTag)
	{
		fallbackIndexTag = null;
		string txt = rawEffectText.Trim();
		if (string.IsNullOrEmpty(txt))
			return "";

		// 1. 识别 AgentDuelSession 的无 str 文本回退格式：「卡名」效果#1（卡文前80字...）
		var fallbackMatch = System.Text.RegularExpressions.Regex.Match(txt, @"^「[^」]+」\s*效果\s*#\s*(\d+)\s*[（(]");
		if (fallbackMatch.Success)
		{
			fallbackIndexTag = $"效果 #{fallbackMatch.Groups[1].Value}";
			return "";
		}

		// 2. 剥离与卡名重复的「卡名」：前缀
		if (!string.IsNullOrWhiteSpace(cardName))
		{
			string fullPrefix = $"「{cardName}」：";
			string halfPrefix = $"「{cardName}」:";
			if (txt.StartsWith(fullPrefix, StringComparison.Ordinal))
				txt = txt[fullPrefix.Length..].Trim();
			else if (txt.StartsWith(halfPrefix, StringComparison.Ordinal))
				txt = txt[halfPrefix.Length..].Trim();
		}

		// 3. 若本身就是卡面全文（或其截断前缀），视为重复内容返回空串
		if (!string.IsNullOrWhiteSpace(cardDesc))
		{
			string normDesc = cardDesc.Replace("\r", "").Replace("\n", "").Trim();
			string normTxt = txt.Replace("\r", "").Replace("\n", "").Trim().TrimEnd('.', '…');
			if (normTxt.Length >= 12 && normDesc.StartsWith(normTxt, StringComparison.Ordinal))
				return "";
		}

		return txt;
	}
}
