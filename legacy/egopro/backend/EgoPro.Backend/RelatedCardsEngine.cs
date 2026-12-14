using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed record RelatedCardEntry(
	NamedCard Card,
	int Score,
	string Reason);

/// <summary>
/// 零版权内置数据的双层「相关卡片」发现引擎（纯 C# 零 Godot 依赖）：
/// <list type="number">
/// <item>Tier 1（惰性 BYOD Lua 脚本解析）：按需读取用户外部挂载的 <c>c&lt;code&gt;.lua</c>（散文件或 <c>.ypk/.zip</c>），解析 <c>aux.AddCodeList</c>、<c>IsCode</c>、<c>IsSetCard</c> 与融合/同调/超量/连接素材指定；</item>
/// <item>Tier 2（全卡库双向卡文 + 系列字段）：提取锚点卡文中的 <c>「卡名」</c> 正向点名、全卡库对锚点卡名的反向点名、异画同名卡，以及共享 16 位子系列 / 12 位基础系列。</item>
/// </list>
/// </summary>
public sealed partial class RelatedCardsEngine
{
	private const int MaxCachedAnchors = 64;

	private readonly INamedCardRepository _namedCards;
	private readonly ExternalDataMount? _mount;
	private readonly SetcodeCatalog _setcodes;
	private readonly object _cacheGate = new();
	private readonly Dictionary<int, IReadOnlyList<RelatedCardEntry>> _resultCache = new();
	private readonly LinkedList<int> _lruOrder = new();
	private readonly ConcurrentDictionary<string, int> _exactNameToCode = new(StringComparer.OrdinalIgnoreCase);
	private readonly Lazy<IReadOnlyList<NamedCard>> _searchableCards;

	public RelatedCardsEngine(
		INamedCardRepository namedCards,
		ExternalDataMount? mount = null,
		SetcodeCatalog? setcodes = null)
	{
		_namedCards = namedCards;
		_mount = mount;
		_setcodes = setcodes ?? SetcodeCatalog.Empty;
		_searchableCards = new Lazy<IReadOnlyList<NamedCard>>(BuildSearchableIndex);
	}

	private IReadOnlyList<NamedCard> BuildSearchableIndex()
	{
		IReadOnlyCollection<NamedCard> all = _namedCards.GetAllCards();
		var list = new List<NamedCard>(all.Count);
		foreach (NamedCard c in all)
		{
			if (c.HasType(CardType.Token))
				continue;
			list.Add(c);
			if (!string.IsNullOrWhiteSpace(c.Name) && !NamedCard.IsAltartAlias(c.Id, c.Alias))
				_exactNameToCode.TryAdd(c.Name.Trim(), c.Id);
		}
		return list;
	}

	public IReadOnlyList<RelatedCardEntry> FindRelatedCards(int anchorCode, int maxResults = 96)
	{
		if (anchorCode <= 0 || !_namedCards.TryGetCard(anchorCode, out NamedCard? anchor) || anchor is null)
			return [];

		lock (_cacheGate)
		{
			if (_resultCache.TryGetValue(anchorCode, out IReadOnlyList<RelatedCardEntry>? cached))
				return maxResults >= cached.Count ? cached : cached.Take(maxResults).ToArray();
		}

		IReadOnlyList<NamedCard> allCards = _searchableCards.Value;
		var scored = new Dictionary<int, (NamedCard Card, int Score, string Reason)>();

		void AddHit(NamedCard candidate, int addScore, string reason)
		{
			if (candidate.Id == anchor.Id || candidate.HasType(CardType.Token))
				return;

			if (scored.TryGetValue(candidate.Id, out (NamedCard Card, int Score, string Reason) prev))
			{
				int nextScore = prev.Score + addScore;
				string mergedReason = prev.Reason == reason
					? prev.Reason
					: (prev.Reason.Contains("双向", StringComparison.Ordinal) ? prev.Reason
						: ((prev.Reason == "卡文点名" && reason == "提及此卡") || (prev.Reason == "提及此卡" && reason == "卡文点名"))
							? "双向关联"
							: (addScore > prev.Score ? reason : prev.Reason));
				scored[candidate.Id] = (candidate, nextScore, mergedReason);
			}
			else
			{
				scored[candidate.Id] = (candidate, addScore, reason);
			}
		}

		int anchorCanonical = anchor.Alias > 0 ? anchor.Alias : anchor.Id;
		string anchorName = (anchor.Name ?? "").Trim();
		string anchorDesc = anchor.Description ?? "";

		// 1. 解析锚点卡自身及 Lua 脚本提取的卡密 & Setcode
		var scriptMentionedCodes = new HashSet<int>();
		var scriptSetcodes = new HashSet<int>();
		string? luaSource = TryLoadCardLuaScript(anchor.Id) ?? (anchor.Alias > 0 ? TryLoadCardLuaScript(anchor.Alias) : null);
		if (!string.IsNullOrWhiteSpace(luaSource))
			ExtractLuaReferences(luaSource, scriptMentionedCodes, scriptSetcodes);

		foreach (int refCode in scriptMentionedCodes)
		{
			if (refCode > 0 && refCode != anchor.Id && _namedCards.TryGetCard(refCode, out NamedCard? refCard) && refCard is not null)
				AddHit(refCard, 95, "脚本指定");
		}

		// 2. 提取锚点卡文中的「...」 / "..." 直接点名（匹配具体卡名或系列名）
		var textMentionedNames = ExtractQuotedTerms(anchorDesc);
		var textMentionedSetcodes = new HashSet<int>();
		foreach (string term in textMentionedNames)
		{
			if (term.Length < 2)
				continue;
			if (_exactNameToCode.TryGetValue(term, out int exactCode) &&
				exactCode != anchor.Id &&
				_namedCards.TryGetCard(exactCode, out NamedCard? targetCard) &&
				targetCard is not null)
			{
				AddHit(targetCard, 90, "卡文点名");
			}
			else
			{
				// 若引号内为系列名（存在于 SetcodeCatalog），则纳入目标系列集合
				foreach (KeyValuePair<int, string> kv in _setcodes.Setnames)
				{
					if (string.Equals(kv.Value, term, StringComparison.OrdinalIgnoreCase))
						textMentionedSetcodes.Add(kv.Key);
				}
			}
		}

		// 3. 收集锚点卡自身的 16 位精确系列码与 12 位基础系列码
		var anchorExactSetcodes = new HashSet<int>();
		var anchorBaseSetcodes = new HashSet<int>();
		ExtractPackedSetcodes(anchor.Setcode, anchorExactSetcodes, anchorBaseSetcodes);
		foreach (int sc in scriptSetcodes)
		{
			if (sc > 0)
			{
				anchorExactSetcodes.Add(sc);
				anchorBaseSetcodes.Add(sc & 0x0FFF);
			}
		}
		foreach (int sc in textMentionedSetcodes)
		{
			if (sc > 0)
			{
				anchorExactSetcodes.Add(sc);
				anchorBaseSetcodes.Add(sc & 0x0FFF);
			}
		}

		string bracketAnchorZh = anchorName.Length >= 2 ? $"「{anchorName}」" : "";
		string quoteAnchorEn = anchorName.Length >= 3 ? $"\"{anchorName}\"" : "";

		// 4. 单次遍历全卡库：匹配异画/规则同名、反向点名、共享系列字段
		for (int i = 0; i < allCards.Count; i++)
		{
			NamedCard c = allCards[i];
			if (c.Id == anchor.Id)
				continue;

			int candCanonical = c.Alias > 0 ? c.Alias : c.Id;
			if (candCanonical == anchorCanonical)
			{
				AddHit(c, 120, NamedCard.IsAltartAlias(c.Id, c.Alias) || NamedCard.IsAltartAlias(anchor.Id, anchor.Alias)
					? "异画同名"
					: "规则同名");
				continue;
			}

			// 过滤其他卡的异画副本，避免结果被 3 张不同插画刷屏（仅保留原画）
			if (NamedCard.IsAltartAlias(c.Id, c.Alias))
				continue;

			// 反向点名：其他卡的描述明确提到锚点卡名
			string desc = c.Description ?? "";
			if ((bracketAnchorZh.Length > 0 && desc.Contains(bracketAnchorZh, StringComparison.OrdinalIgnoreCase)) ||
				(quoteAnchorEn.Length > 0 && desc.Contains(quoteAnchorEn, StringComparison.OrdinalIgnoreCase)))
			{
				AddHit(c, 85, "提及此卡");
			}

			// 共享系列字段（精确 16 位子系列优先级高于 12 位大系列）
			if (c.Setcode != 0 && (anchorExactSetcodes.Count > 0 || anchorBaseSetcodes.Count > 0))
			{
				int matchTier = MatchSetcodeTier(c.Setcode, anchorExactSetcodes, anchorBaseSetcodes);
				if (matchTier == 2)
					AddHit(c, 50, "同子系列");
				else if (matchTier == 1)
					AddHit(c, 35, "同系列");
			}
		}

		RelatedCardEntry[] ordered = scored.Values
			.OrderByDescending(static x => x.Score)
			.ThenBy(static x => x.Card, Comparer<NamedCard>.Create(CardCatalogSearchService.CompareCardsCanonical))
			.Select(static x => new RelatedCardEntry(x.Card, x.Score, x.Reason))
			.ToArray();

		lock (_cacheGate)
		{
			if (!_resultCache.ContainsKey(anchorCode))
			{
				_resultCache[anchorCode] = ordered;
				_lruOrder.AddLast(anchorCode);
				while (_lruOrder.Count > MaxCachedAnchors && _lruOrder.First is not null)
				{
					int evict = _lruOrder.First.Value;
					_lruOrder.RemoveFirst();
					_resultCache.Remove(evict);
				}
			}
		}

		return maxResults >= ordered.Length ? ordered : ordered.Take(maxResults).ToArray();
	}

	private string? TryLoadCardLuaScript(int code)
	{
		if (code <= 0 || _mount is null)
			return null;

		string fileName = $"c{code}.lua";
		foreach (string dir in _mount.ScriptDirectories)
		{
			if (string.IsNullOrWhiteSpace(dir))
				continue;
			string direct = Path.Combine(dir, fileName);
			if (File.Exists(direct))
			{
				try { return File.ReadAllText(direct, Encoding.UTF8); }
				catch { }
			}
		}

		// 仅扫描用户挂载的 .ypk/.zip 归档（按需查找单个条目，毫秒级）
		foreach (string archivePath in _mount.ScriptArchives)
		{
			if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
				continue;
			try
			{
				using ZipArchive zip = ZipFile.OpenRead(archivePath);
				ZipArchiveEntry? entry = zip.GetEntry($"script/{fileName}")
					?? zip.GetEntry(fileName)
					?? zip.Entries.FirstOrDefault(e => e.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase));
				if (entry is not null)
				{
					using StreamReader sr = new(entry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
					return sr.ReadToEnd();
				}
			}
			catch
			{
			}
		}

		return null;
	}

	public static void ExtractLuaReferences(string luaSource, HashSet<int> codes, HashSet<int> setcodes)
	{
		if (string.IsNullOrWhiteSpace(luaSource))
			return;

		foreach (Match m in AddCodeListRegex().Matches(luaSource))
		{
			string args = m.Groups[1].Value;
			foreach (Match num in IntegerRegex().Matches(args))
			{
				if (int.TryParse(num.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) && c >= 10000)
					codes.Add(c);
			}
		}

		foreach (Match m in IsCodeRegex().Matches(luaSource))
		{
			string args = m.Groups[1].Value;
			foreach (Match num in IntegerRegex().Matches(args))
			{
				if (int.TryParse(num.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) && c >= 10000)
					codes.Add(c);
			}
		}

		foreach (Match m in FusionProcCodeRegex().Matches(luaSource))
		{
			string args = m.Groups[1].Value;
			foreach (Match num in IntegerRegex().Matches(args))
			{
				if (int.TryParse(num.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) && c >= 10000)
					codes.Add(c);
			}
		}

		foreach (Match m in SetCardRegex().Matches(luaSource))
		{
			string hex = m.Groups[1].Value;
			if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int sc) && sc > 0 && sc <= 0xFFFF)
				setcodes.Add(sc);
		}
	}

	private static List<string> ExtractQuotedTerms(string desc)
	{
		var terms = new List<string>();
		if (string.IsNullOrWhiteSpace(desc))
			return terms;

		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match m in QuotedTermRegex().Matches(desc))
		{
			string t = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
			if (t.Length is >= 2 and <= 48 && seen.Add(t))
				terms.Add(t);
		}
		return terms;
	}

	private static void ExtractPackedSetcodes(long packed, HashSet<int> exact, HashSet<int> baseSet)
	{
		if (packed == 0)
			return;
		ulong raw = unchecked((ulong)packed);
		for (int slot = 0; slot < 4; slot++)
		{
			int sc = (int)((raw >> (slot * 16)) & 0xFFFFUL);
			if (sc == 0)
				continue;
			exact.Add(sc);
			baseSet.Add(sc & 0x0FFF);
		}
	}

	private static int MatchSetcodeTier(long packed, HashSet<int> anchorExact, HashSet<int> anchorBase)
	{
		int best = 0;
		ulong raw = unchecked((ulong)packed);
		for (int slot = 0; slot < 4; slot++)
		{
			int sc = (int)((raw >> (slot * 16)) & 0xFFFFUL);
			if (sc == 0)
				continue;
			if (anchorExact.Contains(sc))
				return 2;
			if (anchorBase.Contains(sc & 0x0FFF))
				best = 1;
		}
		return best;
	}

	[GeneratedRegex(@"(?:aux|Auxiliary)\.AddCodeList\s*\(\s*[^,]+,\s*([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex AddCodeListRegex();

	[GeneratedRegex(@":Is(?:Original)?Code(?:Rule)?\s*\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex IsCodeRegex();

	[GeneratedRegex(@"AddFusionProcCode\w*\s*\(\s*[^,]+,\s*([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex FusionProcCodeRegex();

	[GeneratedRegex(@":Is(?:Original|Fusion|Link|Synchro|Xyz)?SetCard\s*\(\s*0x([0-9a-fA-F]{1,4})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex SetCardRegex();

	[GeneratedRegex(@"\b\d{5,9}\b", RegexOptions.CultureInvariant)]
	private static partial Regex IntegerRegex();

	[GeneratedRegex(@"「([^「」]{2,48})」|""([^""\r\n]{3,48})""", RegexOptions.CultureInvariant)]
	private static partial Regex QuotedTermRegex();
}
