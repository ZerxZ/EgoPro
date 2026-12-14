using System.Globalization;
using System.Text.RegularExpressions;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public enum CardFrameFilter
{
	All = 0,
	Monster = 1,
	Spell = 2,
	Trap = 3,
	MainDeckOnly = 4,
	ExtraDeckOnly = 5,
}

public enum SpellTrapSubtypeFilter
{
	All = 0,
	NormalSpell = 1,
	QuickPlaySpell = 2,
	ContinuousSpell = 3,
	EquipSpell = 4,
	FieldSpell = 5,
	RitualSpell = 6,
	NormalTrap = 7,
	ContinuousTrap = 8,
	CounterTrap = 9,
}

public enum CardPoolFilter
{
	All = 0,
	Ocg = 1,
	Tcg = 2,
	OcgAndTcg = 3,
	CustomDiy = 4,
	OriginalBuiltIn = 5,
}

public enum CardSortMode
{
	DefaultAsc = 0,
	DefaultDesc = 1,
	LevelDesc = 2,
	LevelAsc = 3,
	AtkDesc = 4,
	AtkAsc = 5,
	DefDesc = 6,
	DefAsc = 7,
	NameAsc = 8,
	NameDesc = 9,
	IdAsc = 10,
	IdDesc = 11,
}

/// <summary>
/// 卡片检索与 14 维过滤查询条件（纯不可变值对象，供后端与 UI 共享）。
/// </summary>
public sealed record CardSearchQuery
{
	public const int UnsetInt = int.MinValue;

	public string Keyword { get; init; } = "";
	public bool UseRegex { get; init; }
	public CardFrameFilter Frame { get; init; } = CardFrameFilter.All;

	/// <summary>怪兽子类型位掩码（多选 OR 匹配；含合成位 <see cref="NonEffectSubtypeBit"/> 表示非效果怪兽）。</summary>
	public uint MonsterSubtypesMask { get; init; }

	public SpellTrapSubtypeFilter SpellTrapSubtype { get; init; } = SpellTrapSubtypeFilter.All;

	/// <summary>属性位掩码（地/水/炎/风/光/暗/神，多选 OR）。</summary>
	public int AttributeMask { get; init; }

	/// <summary>种族位掩码（26 种族，多选 OR）。</summary>
	public int RaceMask { get; init; }

	/// <summary>星级/阶级/连接值范围（采用 YGOPro2/MDPro3 智能语义：只填一项 = 精确等于，两项均填 = 闭区间 [Min, Max]）。</summary>
	public int LevelMin { get; init; } = UnsetInt;
	public int LevelMax { get; init; } = UnsetInt;

	public int ScaleMin { get; init; } = UnsetInt;
	public int ScaleMax { get; init; } = UnsetInt;

	/// <summary>攻守范围（支持 <c>-2</c> 匹配「?」原本攻守；DEF 筛选自动排除连接怪兽，绝不误匹配 LinkMarker）。</summary>
	public int AtkMin { get; init; } = UnsetInt;
	public int AtkMax { get; init; } = UnsetInt;
	public int DefMin { get; init; } = UnsetInt;
	public int DefMax { get; init; } = UnsetInt;

	/// <summary>8 向连接箭头位掩码（严格子集 AND：连接怪兽必须包含所有勾选的箭头）。</summary>
	public int LinkMarkerMask { get; init; }

	/// <summary>32 位效果分类位掩码（<c>datas.category</c>，多选 AND 匹配）。</summary>
	public uint CategoryMask { get; init; }

	/// <summary>禁限状态位掩码：bit0=禁止(0), bit1=限制(1), bit2=准限(2), bit3=无限制(3)；0 = 不过滤。</summary>
	public int BanlistLimitMask { get; init; }

	public string? BanlistId { get; init; }
	public CardPoolFilter Pool { get; init; } = CardPoolFilter.All;

	/// <summary>Era 四性别过滤（null = 全部）。</summary>
	public EraGender? Gender { get; init; }

	/// <summary>是否折叠同卡异画条目（<see cref="NamedCard.IsAltartAlias"/>）。</summary>
	public bool HideAltArts { get; init; }

	/// <summary>可选允许卡密子集（非 null 时仅检索该集合内卡片，用于多列表收藏夹 / 历史联合筛选）。</summary>
	public IReadOnlySet<int>? AllowedCodes { get; init; }

	public CardSortMode SortMode { get; init; } = CardSortMode.DefaultAsc;

	public const uint NonEffectSubtypeBit = 0x80000000U;

	public bool HasAnyStructuredFilter =>
		Frame != CardFrameFilter.All ||
		MonsterSubtypesMask != 0 ||
		SpellTrapSubtype != SpellTrapSubtypeFilter.All ||
		AttributeMask != 0 ||
		RaceMask != 0 ||
		LevelMin != UnsetInt || LevelMax != UnsetInt ||
		ScaleMin != UnsetInt || ScaleMax != UnsetInt ||
		AtkMin != UnsetInt || AtkMax != UnsetInt ||
		DefMin != UnsetInt || DefMax != UnsetInt ||
		LinkMarkerMask != 0 ||
		CategoryMask != 0 ||
		BanlistLimitMask != 0 ||
		Pool != CardPoolFilter.All ||
		Gender.HasValue ||
		HideAltArts;

	public int CountActiveStructuredFilters()
	{
		int c = 0;
		if (Frame != CardFrameFilter.All) c++;
		if (MonsterSubtypesMask != 0) c++;
		if (SpellTrapSubtype != SpellTrapSubtypeFilter.All) c++;
		if (AttributeMask != 0) c++;
		if (RaceMask != 0) c++;
		if (LevelMin != UnsetInt || LevelMax != UnsetInt) c++;
		if (ScaleMin != UnsetInt || ScaleMax != UnsetInt) c++;
		if (AtkMin != UnsetInt || AtkMax != UnsetInt) c++;
		if (DefMin != UnsetInt || DefMax != UnsetInt) c++;
		if (LinkMarkerMask != 0) c++;
		if (CategoryMask != 0) c++;
		if (BanlistLimitMask != 0) c++;
		if (Pool != CardPoolFilter.All) c++;
		if (Gender.HasValue) c++;
		if (HideAltArts) c++;
		return c;
	}

	/// <summary>解析数值输入框文本：空返回 <see cref="UnsetInt"/>，<c>?</c>/<c>？</c> 返回 <c>-2</c>，合法整数返回其值。</summary>
	public static int ParseStatInput(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return UnsetInt;
		string t = raw.Trim();
		if (t == "?" || t == "？")
			return -2;
		return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val)
			? val
			: UnsetInt;
	}
}

public sealed record CardCatalogEntry(
	NamedCard Card,
	int Code,
	int Alias,
	bool IsExtra,
	bool IsOriginal,
	bool IsAltArt,
	EraGender Gender,
	IReadOnlyList<string> SetcodeNames,
	string SearchableSetcodes,
	int BanlistLimit);

public sealed record CardSearchResult(
	int TotalCount,
	IReadOnlyList<CardCatalogEntry> Items);

/// <summary>
/// 高性能内存全卡库检索引擎（纯 C# 零 Godot 依赖）：
/// - 预索引 14,000+ 卡片（跳过衍生物 Token），单次检索 &lt; 5ms；
/// - 融合 MDPro3（多词空格/全角空格 AND、`@系列` 前缀、宽容全半角/假名匹配、安全正则、8 向连接箭头、12 种排序预设）
///   与 YGOPro2（<c>JudgeInt</c> 单值精确/双值区间、`?` = `-2` 匹配、精确卡名置顶）；
/// - 严格满足 .NET <see cref="Comparison{T}"/> 传递性（相等必返回 0），无排序异常。
/// </summary>
public sealed class CardCatalogSearchService
{
	private static readonly CompareInfo s_compare = CultureInfo.InvariantCulture.CompareInfo;
	private const CompareOptions s_searchCompareOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;

	private sealed record IndexedCard(
		NamedCard Card,
		uint Category,
		bool IsExtra,
		bool IsOriginal,
		bool IsAltArt,
		EraGender Gender,
		IReadOnlyList<string> SetcodeNames,
		string SearchableSetcodes,
		string IdString,
		int SortPrimaryType,
		int SortSubtypeBucket);

	private readonly IndexedCard[] _allCards;
	private readonly BanlistCatalog _banlists;

	public CardCatalogSearchService(
		INamedCardRepository repository,
		SetcodeCatalog? setcodes = null,
		BanlistCatalog? banlists = null,
		EraMonsterGenderRegistry? monsterGenders = null,
		IReadOnlyDictionary<int, uint>? cardCategories = null)
	{
		ArgumentNullException.ThrowIfNull(repository);
		_banlists = banlists ?? new BanlistCatalog();
		SetcodeCatalog sc = setcodes ?? SetcodeCatalog.Empty;

		IReadOnlyCollection<NamedCard> rawCards = repository.GetAllCards();
		var list = new List<IndexedCard>(rawCards.Count);
		foreach (NamedCard card in rawCards)
		{
			if (card.Id <= 0 || card.HasType(CardType.Token))
				continue;

			IReadOnlyList<string> setNames = sc.ResolveSetcodeNames(card.Setcode);
			string searchableSet = setNames.Count == 0 ? "" : string.Join('|', setNames);
			bool isMonster = card.HasType(CardType.Monster);
			EraGender gender = isMonster && monsterGenders is not null
				? monsterGenders.GetMonsterGender(card.Id)
				: EraGenderRules.DefaultMonsterGender;
			uint catMask = cardCategories is not null && cardCategories.TryGetValue(card.Id, out uint cm) ? cm : 0U;

			list.Add(new IndexedCard(
				card,
				catMask,
				card.IsExtraCard(),
				IsOriginal: card.Id >= 90000000 && card.Id < 91000000,
				IsAltArt: NamedCard.IsAltartAlias(card.Id, card.Alias),
				gender,
				setNames,
				searchableSet,
				card.Id.ToString(CultureInfo.InvariantCulture),
				ComputeSortPrimaryType(card.Type),
				ComputeSortSubtypeBucket(card.Type)));
		}

		// 默认按规范序预排序一次，使空查询直接 O(N) 线性切片即可
		list.Sort(static (a, b) => CompareDefault(a, b));
		_allCards = list.ToArray();
	}

	public int TotalIndexedCount => _allCards.Length;

	public CardSearchResult Search(CardSearchQuery? query = null, int maxResults = int.MaxValue)
	{
		query ??= new CardSearchQuery();
		Banlist? banlist = _banlists.ResolveBanlist(query.BanlistId);

		// 切分多词 AND（兼容半角空格与全角空格 \u3000）
		string rawKeyword = (query.Keyword ?? "").Trim();
		string[] tokens = rawKeyword.Length == 0
			? []
			: rawKeyword.Split([' ', '\u3000', '\t'], StringSplitOptions.RemoveEmptyEntries);

		Regex?[]? compiledRegexes = null;
		if (query.UseRegex && tokens.Length > 0)
		{
			compiledRegexes = new Regex?[tokens.Length];
			for (int i = 0; i < tokens.Length; i++)
			{
				string pattern = tokens[i].StartsWith('@') ? tokens[i][1..] : tokens[i];
				if (pattern.Length == 0) continue;
				try { compiledRegexes[i] = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(25)); }
				catch (ArgumentException) { compiledRegexes[i] = null; }
			}
		}

		var matched = new List<(IndexedCard Card, int Limit)>(Math.Min(_allCards.Length, 256));
		for (int i = 0; i < _allCards.Length; i++)
		{
			IndexedCard ic = _allCards[i];
			NamedCard c = ic.Card;

			if (query.AllowedCodes is not null && !query.AllowedCodes.Contains(c.Id))
				continue;

			if (query.HideAltArts && ic.IsAltArt)
				continue;

			if (!MatchesFrame(c, ic.IsExtra, query.Frame))
				continue;

			if (query.MonsterSubtypesMask != 0 && !MatchesMonsterSubtypes(c, query.MonsterSubtypesMask))
				continue;

			if (query.SpellTrapSubtype != SpellTrapSubtypeFilter.All && !MatchesSpellTrapSubtype(c, query.SpellTrapSubtype))
				continue;

			if (query.AttributeMask != 0 && (!c.HasType(CardType.Monster) || (c.Attribute & query.AttributeMask) == 0))
				continue;

			if (query.RaceMask != 0 && (!c.HasType(CardType.Monster) || (c.Race & query.RaceMask) == 0))
				continue;

			if (query.LevelMin != CardSearchQuery.UnsetInt || query.LevelMax != CardSearchQuery.UnsetInt)
			{
				if (!c.HasType(CardType.Monster) || !JudgeInt(query.LevelMin, query.LevelMax, c.Level))
					continue;
			}

			if (query.ScaleMin != CardSearchQuery.UnsetInt || query.ScaleMax != CardSearchQuery.UnsetInt)
			{
				if (!c.HasType(CardType.Pendulum) || !JudgeInt(query.ScaleMin, query.ScaleMax, c.LScale))
					continue;
			}

			if (query.AtkMin != CardSearchQuery.UnsetInt || query.AtkMax != CardSearchQuery.UnsetInt)
			{
				if (!c.HasType(CardType.Monster) || !JudgeInt(query.AtkMin, query.AtkMax, c.Attack))
					continue;
			}

			if (query.DefMin != CardSearchQuery.UnsetInt || query.DefMax != CardSearchQuery.UnsetInt)
			{
				// 关键防坑：排除 Link 怪兽（其 datas.def 实际存的是 LinkMarker 位掩码！）
				if (!c.HasType(CardType.Monster) || c.HasType(CardType.Link) || !JudgeInt(query.DefMin, query.DefMax, c.Defense))
					continue;
			}

			if (query.LinkMarkerMask != 0)
			{
				if (!c.HasType(CardType.Link) || (c.LinkMarker & query.LinkMarkerMask) != query.LinkMarkerMask)
					continue;
			}

			if (query.CategoryMask != 0 && (ic.Category & query.CategoryMask) != query.CategoryMask)
				continue;

			if (query.Pool != CardPoolFilter.All && !MatchesPool(c, ic.IsOriginal, query.Pool))
				continue;

			if (query.Gender.HasValue && (!c.HasType(CardType.Monster) || ic.Gender != query.Gender.Value))
				continue;

			int limit = BanlistCatalog.GetStrictQuantity(banlist, c.Id, c.Alias);
			if (query.BanlistLimitMask != 0)
			{
				int bit = limit switch { 0 => 1, 1 => 2, 2 => 4, _ => 8 };
				if ((query.BanlistLimitMask & bit) == 0)
					continue;
			}

			if (tokens.Length > 0 && !MatchesTokens(ic, tokens, compiledRegexes))
				continue;

			matched.Add((ic, limit));
		}

		// 若非默认升序或包含关键词（需将精确卡名置顶），执行严格弱序排序
		if (query.SortMode != CardSortMode.DefaultAsc || rawKeyword.Length > 0)
		{
			string exactTarget = rawKeyword;
			CardSortMode mode = query.SortMode;
			matched.Sort((x, y) => CompareWithMode(x.Card, y.Card, mode, exactTarget));
		}

		int total = matched.Count;
		int take = Math.Min(total, Math.Max(0, maxResults));
		var items = new List<CardCatalogEntry>(take);
		for (int i = 0; i < take; i++)
		{
			(IndexedCard ic, int limit) = matched[i];
			items.Add(new CardCatalogEntry(
				ic.Card,
				ic.Card.Id,
				ic.Card.Alias,
				ic.IsExtra,
				ic.IsOriginal,
				ic.IsAltArt,
				ic.Gender,
				ic.SetcodeNames,
				ic.SearchableSetcodes,
				limit));
		}

		return new CardSearchResult(total, items);
	}

	/// <summary>
	/// 智能数值范围判定（融合 YGOPro2/MDPro3 <c>JudgeInt</c>）：
	/// - 双空：不限制；
	/// - 仅填其一：精确等于；
	/// - 两项均填：闭区间 <c>[min, max]</c>（自动容错反向输入）。
	/// </summary>
	public static bool JudgeInt(int min, int max, int value)
	{
		bool hasMin = min != CardSearchQuery.UnsetInt;
		bool hasMax = max != CardSearchQuery.UnsetInt;
		if (!hasMin && !hasMax) return true;
		if (hasMin && !hasMax) return value == min;
		if (!hasMin && hasMax) return value == max;
		int lo = Math.Min(min, max);
		int hi = Math.Max(min, max);
		return value >= lo && value <= hi;
	}

	private static bool MatchesFrame(NamedCard c, bool isExtra, CardFrameFilter frame) => frame switch
	{
		CardFrameFilter.Monster => c.HasType(CardType.Monster),
		CardFrameFilter.Spell => c.HasType(CardType.Spell),
		CardFrameFilter.Trap => c.HasType(CardType.Trap),
		CardFrameFilter.MainDeckOnly => !isExtra,
		CardFrameFilter.ExtraDeckOnly => isExtra,
		_ => true,
	};

	private static bool MatchesMonsterSubtypes(NamedCard c, uint mask)
	{
		if (!c.HasType(CardType.Monster))
			return false;
		bool wantNonEffect = (mask & CardSearchQuery.NonEffectSubtypeBit) != 0;
		uint realBits = mask & ~CardSearchQuery.NonEffectSubtypeBit;
		if (wantNonEffect && !c.HasType(CardType.Effect))
			return true;
		if (realBits != 0 && ((uint)c.Type & realBits) != 0)
			return true;
		return false;
	}

	private static bool MatchesSpellTrapSubtype(NamedCard c, SpellTrapSubtypeFilter st) => st switch
	{
		SpellTrapSubtypeFilter.NormalSpell => c.Type == (int)CardType.Spell,
		SpellTrapSubtypeFilter.QuickPlaySpell => c.HasType(CardType.Spell) && c.HasType(CardType.QuickPlay),
		SpellTrapSubtypeFilter.ContinuousSpell => c.HasType(CardType.Spell) && c.HasType(CardType.Continuous),
		SpellTrapSubtypeFilter.EquipSpell => c.HasType(CardType.Spell) && c.HasType(CardType.Equip),
		SpellTrapSubtypeFilter.FieldSpell => c.HasType(CardType.Spell) && c.HasType(CardType.Field),
		SpellTrapSubtypeFilter.RitualSpell => c.HasType(CardType.Spell) && c.HasType(CardType.Ritual),
		SpellTrapSubtypeFilter.NormalTrap => c.Type == (int)CardType.Trap,
		SpellTrapSubtypeFilter.ContinuousTrap => c.HasType(CardType.Trap) && c.HasType(CardType.Continuous),
		SpellTrapSubtypeFilter.CounterTrap => c.HasType(CardType.Trap) && c.HasType(CardType.Counter),
		_ => true,
	};

	private static bool MatchesPool(NamedCard c, bool isOriginal, CardPoolFilter pool) => pool switch
	{
		CardPoolFilter.Ocg => (c.Ot & 1) != 0,
		CardPoolFilter.Tcg => (c.Ot & 2) != 0,
		CardPoolFilter.OcgAndTcg => (c.Ot & 3) == 3,
		CardPoolFilter.CustomDiy => (c.Ot & 4) != 0 || (c.Ot & 0x20) != 0 || isOriginal,
		CardPoolFilter.OriginalBuiltIn => isOriginal,
		_ => true,
	};

	private static bool MatchesTokens(IndexedCard ic, string[] tokens, Regex?[]? regexes)
	{
		NamedCard c = ic.Card;
		for (int i = 0; i < tokens.Length; i++)
		{
			string tok = tokens[i];
			Regex? rx = regexes is not null ? regexes[i] : null;
			bool setcodeOnly = tok.StartsWith('@');
			string term = setcodeOnly ? tok[1..] : tok;
			if (term.Length == 0)
				continue;

			if (setcodeOnly)
			{
				if (!TextMatches(ic.SearchableSetcodes, term, rx))
					return false;
			}
			else
			{
				bool hit =
					TextMatches(c.Name, term, rx) ||
					TextMatches(c.Description, term, rx) ||
					TextMatches(ic.SearchableSetcodes, term, rx) ||
					string.Equals(ic.IdString, term, StringComparison.Ordinal);
				if (!hit)
					return false;
			}
		}
		return true;
	}

	private static bool TextMatches(string haystack, string needle, Regex? rx)
	{
		if (string.IsNullOrEmpty(haystack))
			return false;
		if (rx is not null)
		{
			try { return rx.IsMatch(haystack); }
			catch (RegexMatchTimeoutException) { }
		}
		return s_compare.IndexOf(haystack, needle, s_searchCompareOptions) >= 0;
	}

	private static int CompareWithMode(IndexedCard a, IndexedCard b, CardSortMode mode, string exactKeyword)
	{
		if (exactKeyword.Length > 0)
		{
			bool aExact = string.Equals(a.Card.Name, exactKeyword, StringComparison.OrdinalIgnoreCase);
			bool bExact = string.Equals(b.Card.Name, exactKeyword, StringComparison.OrdinalIgnoreCase);
			if (aExact != bExact)
				return aExact ? -1 : 1;
		}

		int cmp = mode switch
		{
			CardSortMode.DefaultAsc => CompareDefault(a, b),
			CardSortMode.DefaultDesc => CompareDefault(b, a),
			CardSortMode.LevelDesc => CompareMonsterFirst(a, b, static (x, y) => y.Card.Level.CompareTo(x.Card.Level)),
			CardSortMode.LevelAsc => CompareMonsterFirst(a, b, static (x, y) => x.Card.Level.CompareTo(y.Card.Level)),
			CardSortMode.AtkDesc => CompareMonsterFirst(a, b, static (x, y) => NormalizeSortStat(y.Card.Attack).CompareTo(NormalizeSortStat(x.Card.Attack))),
			CardSortMode.AtkAsc => CompareMonsterFirst(a, b, static (x, y) => NormalizeSortStat(x.Card.Attack).CompareTo(NormalizeSortStat(y.Card.Attack))),
			CardSortMode.DefDesc => CompareMonsterWithDefFirst(a, b, desc: true),
			CardSortMode.DefAsc => CompareMonsterWithDefFirst(a, b, desc: false),
			CardSortMode.NameAsc => string.Compare(a.Card.Name, b.Card.Name, StringComparison.OrdinalIgnoreCase),
			CardSortMode.NameDesc => string.Compare(b.Card.Name, a.Card.Name, StringComparison.OrdinalIgnoreCase),
			CardSortMode.IdAsc => a.Card.Id.CompareTo(b.Card.Id),
			CardSortMode.IdDesc => b.Card.Id.CompareTo(a.Card.Id),
			_ => CompareDefault(a, b),
		};

		return cmp != 0 ? cmp : CompareDefault(a, b);
	}

	private static int NormalizeSortStat(int stat) => stat < 0 ? -1 : stat;

	private static int CompareMonsterFirst(IndexedCard a, IndexedCard b, Func<IndexedCard, IndexedCard, int> monsterCmp)
	{
		if (a.SortPrimaryType != b.SortPrimaryType)
			return a.SortPrimaryType.CompareTo(b.SortPrimaryType);
		if (a.SortPrimaryType == 0)
			return monsterCmp(a, b);
		return 0;
	}

	private static int CompareMonsterWithDefFirst(IndexedCard a, IndexedCard b, bool desc)
	{
		if (a.SortPrimaryType != b.SortPrimaryType)
			return a.SortPrimaryType.CompareTo(b.SortPrimaryType);
		if (a.SortPrimaryType != 0)
			return 0;

		bool aLink = a.Card.HasType(CardType.Link);
		bool bLink = b.Card.HasType(CardType.Link);
		if (aLink != bLink)
			return aLink ? 1 : -1;
		if (aLink)
			return 0;

		int sa = NormalizeSortStat(a.Card.Defense);
		int sb = NormalizeSortStat(b.Card.Defense);
		return desc ? sb.CompareTo(sa) : sa.CompareTo(sb);
	}

	private static int CompareDefault(IndexedCard a, IndexedCard b)
	{
		int c = a.SortPrimaryType.CompareTo(b.SortPrimaryType);
		if (c != 0) return c;
		c = a.SortSubtypeBucket.CompareTo(b.SortSubtypeBucket);
		if (c != 0) return c;
		if (a.SortPrimaryType == 0)
		{
			c = b.Card.Level.CompareTo(a.Card.Level);
			if (c != 0) return c;
			c = NormalizeSortStat(b.Card.Attack).CompareTo(NormalizeSortStat(a.Card.Attack));
			if (c != 0) return c;
			int da = a.Card.HasType(CardType.Link) ? -2 : NormalizeSortStat(a.Card.Defense);
			int db = b.Card.HasType(CardType.Link) ? -2 : NormalizeSortStat(b.Card.Defense);
			c = db.CompareTo(da);
			if (c != 0) return c;
			c = a.Card.Attribute.CompareTo(b.Card.Attribute);
			if (c != 0) return c;
			c = a.Card.Race.CompareTo(b.Card.Race);
			if (c != 0) return c;
		}
		return a.Card.Id.CompareTo(b.Card.Id);
	}

	internal static int CompareCardsCanonical(Card a, Card b)
	{
		int pa = ComputeSortPrimaryType(a.Type);
		int pb = ComputeSortPrimaryType(b.Type);
		int c = pa.CompareTo(pb);
		if (c != 0) return c;

		c = ComputeSortSubtypeBucket(a.Type).CompareTo(ComputeSortSubtypeBucket(b.Type));
		if (c != 0) return c;

		if (pa == 0)
		{
			c = b.Level.CompareTo(a.Level);
			if (c != 0) return c;
			c = NormalizeSortStat(b.Attack).CompareTo(NormalizeSortStat(a.Attack));
			if (c != 0) return c;
			int da = a.HasType(CardType.Link) ? -2 : NormalizeSortStat(a.Defense);
			int db = b.HasType(CardType.Link) ? -2 : NormalizeSortStat(b.Defense);
			c = db.CompareTo(da);
			if (c != 0) return c;
			c = a.Attribute.CompareTo(b.Attribute);
			if (c != 0) return c;
			c = a.Race.CompareTo(b.Race);
			if (c != 0) return c;
		}

		return a.Id.CompareTo(b.Id);
	}

	private static int ComputeSortPrimaryType(int type)
	{
		if ((type & (int)CardType.Monster) != 0) return 0;
		if ((type & (int)CardType.Spell) != 0) return 1;
		if ((type & (int)CardType.Trap) != 0) return 2;
		return 3;
	}

	private static int ComputeSortSubtypeBucket(int type)
	{
		if ((type & (int)CardType.Monster) != 0)
		{
			if ((type & (int)CardType.Link) != 0) return 7;
			if ((type & (int)CardType.Xyz) != 0) return 6;
			if ((type & (int)CardType.Synchro) != 0) return 5;
			if ((type & (int)CardType.Fusion) != 0) return 4;
			if ((type & (int)CardType.Ritual) != 0) return 3;
			if ((type & (int)CardType.Pendulum) != 0) return 2;
			if ((type & (int)CardType.Effect) != 0) return 1;
			return 0; // Normal
		}
		if ((type & (int)CardType.Spell) != 0)
		{
			if ((type & (int)CardType.QuickPlay) != 0) return 1;
			if ((type & (int)CardType.Continuous) != 0) return 2;
			if ((type & (int)CardType.Equip) != 0) return 3;
			if ((type & (int)CardType.Field) != 0) return 4;
			if ((type & (int)CardType.Ritual) != 0) return 5;
			return 0; // Normal Spell
		}
		if ((type & (int)CardType.Trap) != 0)
		{
			if ((type & (int)CardType.Continuous) != 0) return 1;
			if ((type & (int)CardType.Counter) != 0) return 2;
			return 0; // Normal Trap
		}
		return 0;
	}
}
