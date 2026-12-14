using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed record CardOpeningOddsEntry(
	int Code,
	string Name,
	int Copies,
	bool IsMonster,
	bool IsSpell,
	bool IsTrap,
	double Prob5AtLeast1,
	double Prob6AtLeast1,
	double Prob5AtLeast2);

public sealed record CustomGroupOdds(
	int DeckSize,
	int GroupCopies,
	double Prob5AtLeast1,
	double Prob5AtLeast2,
	double Prob5Zero,
	double Prob6AtLeast1,
	double Prob6AtLeast2,
	double Prob6Zero);

public sealed record CurveBucket(
	string Label,
	int Count,
	bool IsExtra);

public sealed record DeckAnalyticsReport(
	DeckBreakdownStats Breakdown,
	IReadOnlyList<CurveBucket> MainLevelCurve,
	IReadOnlyList<CardOpeningOddsEntry> MainCardOdds,
	IReadOnlyList<(string Name, int Count)> TopArchetypes,
	IReadOnlyList<(string Tag, int Count)> EffectProfileTags);

/// <summary>
/// 卡组深度数据分析、超几何起手概率计算器与轻量洗牌试手引擎（纯 C# 零 Godot 依赖）：
/// 使用对数阶乘精确计算先手 5 张 / 后手 6 张起手上手率（零溢出、精度达 1e-12），并输出等级曲线、系列分布与效果职能画像。
/// </summary>
public static class DeckAnalyticsService
{
	private const int MaxFactorialTable = 160;
	private static readonly double[] s_logFact = BuildLogFactorialTable();

	private static double[] BuildLogFactorialTable()
	{
		var t = new double[MaxFactorialTable + 1];
		t[0] = 0.0;
		for (int i = 1; i <= MaxFactorialTable; i++)
			t[i] = t[i - 1] + Math.Log(i);
		return t;
	}

	private static double LogFact(int n)
	{
		if (n <= 1) return 0.0;
		if (n <= MaxFactorialTable) return s_logFact[n];
		// Stirling 近似兜底（实际 OCG 卡组 <= 60 张永远命中查表）
		double x = n;
		return x * Math.Log(x) - x + 0.5 * Math.Log(2.0 * Math.PI * x) + 1.0 / (12.0 * x);
	}

	private static double LogChoose(int n, int k)
	{
		if (k < 0 || k > n) return double.NegativeInfinity;
		if (k == 0 || k == n) return 0.0;
		return LogFact(n) - LogFact(k) - LogFact(n - k);
	}

	/// <summary>
	/// 精确超几何分布 P(X = k)：总卡组 <paramref name="deckSize"/> 张，目标卡共 <paramref name="copiesInDeck"/> 张，抽 <paramref name="drawCount"/> 张恰抽到 <paramref name="exactSuccesses"/> 张的概率。
	/// </summary>
	public static double HypergeometricExact(int deckSize, int copiesInDeck, int drawCount, int exactSuccesses)
	{
		if (deckSize <= 0 || drawCount <= 0)
			return exactSuccesses == 0 ? 1.0 : 0.0;

		int n = deckSize;
		int K = Math.Clamp(copiesInDeck, 0, n);
		int d = Math.Clamp(drawCount, 0, n);
		int k = exactSuccesses;

		if (k < 0 || k > K || k > d || (d - k) > (n - K))
			return 0.0;

		double logP = LogChoose(K, k) + LogChoose(n - K, d - k) - LogChoose(n, d);
		return Math.Clamp(Math.Exp(logP), 0.0, 1.0);
	}

	/// <summary>
	/// 精确超几何累积概率 P(X &gt;= <paramref name="minSuccesses"/>)。
	/// </summary>
	public static double HypergeometricAtLeast(int deckSize, int copiesInDeck, int drawCount, int minSuccesses = 1)
	{
		if (minSuccesses <= 0)
			return 1.0;
		if (deckSize <= 0 || copiesInDeck <= 0 || drawCount <= 0 || copiesInDeck < minSuccesses || drawCount < minSuccesses)
			return 0.0;

		int d = Math.Min(drawCount, deckSize);
		int K = Math.Min(copiesInDeck, deckSize);

		// 使用互补求和 1 - P(X < minSuccesses) 在 minSuccesses 较小时精度极高且只需 1~2 项
		double miss = 0.0;
		for (int x = 0; x < minSuccesses; x++)
			miss += HypergeometricExact(deckSize, K, d, x);

		return Math.Clamp(1.0 - miss, 0.0, 1.0);
	}

	public static CustomGroupOdds ComputeCustomGroupOdds(int deckSize, int groupCopies)
	{
		if (deckSize <= 0 || groupCopies <= 0)
			return new CustomGroupOdds(deckSize, groupCopies, 0, 0, 1, 0, 0, 1);

		double p5_1 = HypergeometricAtLeast(deckSize, groupCopies, 5, 1);
		double p5_2 = HypergeometricAtLeast(deckSize, groupCopies, 5, 2);
		double p5_0 = Math.Clamp(1.0 - p5_1, 0.0, 1.0);

		double p6_1 = HypergeometricAtLeast(deckSize, groupCopies, 6, 1);
		double p6_2 = HypergeometricAtLeast(deckSize, groupCopies, 6, 2);
		double p6_0 = Math.Clamp(1.0 - p6_1, 0.0, 1.0);

		return new CustomGroupOdds(deckSize, groupCopies, p5_1, p5_2, p5_0, p6_1, p6_2, p6_0);
	}

	public static int[] DrawShuffledDeckOrder(IReadOnlyList<int> mainDeck, Random? rng = null)
	{
		if (mainDeck.Count == 0)
			return [];
		int[] arr = [.. mainDeck];
		Random r = rng ?? Random.Shared;
		for (int i = arr.Length - 1; i > 0; i--)
		{
			int j = r.Next(i + 1);
			(arr[i], arr[j]) = (arr[j], arr[i]);
		}
		return arr;
	}

	public static DeckAnalyticsReport AnalyzeDeck(
		DeckEditSession session,
		INamedCardRepository namedCards,
		SetcodeCatalog? setcodes = null,
		IReadOnlyDictionary<int, uint>? cardCategories = null)
	{
		DeckBreakdownStats breakdown = session.ComputeBreakdown();
		int mainSize = session.Main.Count;

		// 1. 统计主卡组每张独立卡片张数 & 等级分布（★1~★12）
		var distinctCounts = new Dictionary<int, int>();
		var levelBuckets = new int[13]; // index 1..12
		var archetypeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		var roleTags = new Dictionary<string, int>(StringComparer.Ordinal);

		void AccumulateRolesAndArchetypes(int code)
		{
			if (namedCards.TryGetCard(code, out NamedCard? card) && card is not null)
			{
				if (setcodes is not null && card.Setcode != 0)
				{
					IReadOnlyList<string> names = setcodes.ResolveSetcodeNames(card.Setcode);
					foreach (string arch in names)
						archetypeCounts[arch] = archetypeCounts.TryGetValue(arch, out int cnt) ? cnt + 1 : 1;
				}
			}

			if (cardCategories is not null && cardCategories.TryGetValue(code, out uint cat) && cat != 0)
			{
				if ((cat & 0x0000_0200U) != 0) IncrementRole(roleTags, "卡组检索");
				if ((cat & 0x0004_0000U) != 0) IncrementRole(roleTags, "特殊召唤");
				if ((cat & 0x8000_0000U) != 0) IncrementRole(roleTags, "效果无效");
				if ((cat & 0x0000_0003U) != 0) IncrementRole(roleTags, "破坏解场");
				if ((cat & 0x0000_0004U) != 0) IncrementRole(roleTags, "除外干扰");
				if ((cat & 0x0000_0100U) != 0) IncrementRole(roleTags, "抽卡润滑");
				if ((cat & 0x0000_0008U) != 0) IncrementRole(roleTags, "堆墓运转");
				if ((cat & 0x0000_0400U) != 0) IncrementRole(roleTags, "资源回收");
			}
		}

		for (int i = 0; i < session.Main.Count; i++)
		{
			int code = session.Main[i];
			distinctCounts[code] = distinctCounts.TryGetValue(code, out int cur) ? cur + 1 : 1;

			if (namedCards.TryGetCard(code, out NamedCard? card) && card is not null)
			{
				if (card.HasType(CardType.Monster))
				{
					int lv = Math.Clamp(card.Level & 0xFF, 1, 12);
					levelBuckets[lv]++;
				}
			}

			AccumulateRolesAndArchetypes(code);
		}

		for (int i = 0; i < session.Extra.Count; i++)
			AccumulateRolesAndArchetypes(session.Extra[i]);

		// 2. 构建等级分布曲线（合并高星段 9+ 避免条形过密）
		var curve = new List<CurveBucket>(10);
		for (int lv = 1; lv <= 8; lv++)
			curve.Add(new CurveBucket($"★{lv}", levelBuckets[lv], IsExtra: false));
		int highStar = levelBuckets[9] + levelBuckets[10] + levelBuckets[11] + levelBuckets[12];
		curve.Add(new CurveBucket("★9+", highStar, IsExtra: false));

		// 3. 计算每张主卡组卡的精确起手概率
		var cardOdds = new List<CardOpeningOddsEntry>(distinctCounts.Count);
		foreach (KeyValuePair<int, int> kv in distinctCounts)
		{
			int code = kv.Key;
			int copies = kv.Value;
			NamedCard? card = namedCards.TryGetCard(code, out NamedCard? c) ? c : null;
			bool isTrap = card?.HasType(CardType.Trap) ?? false;
			bool isSpell = !isTrap && (card?.HasType(CardType.Spell) ?? false);
			bool isMonster = !isTrap && !isSpell;

			cardOdds.Add(new CardOpeningOddsEntry(
				Code: code,
				Name: card?.Name ?? $"#{code}",
				Copies: copies,
				IsMonster: isMonster,
				IsSpell: isSpell,
				IsTrap: isTrap,
				Prob5AtLeast1: HypergeometricAtLeast(mainSize, copies, 5, 1),
				Prob6AtLeast1: HypergeometricAtLeast(mainSize, copies, 6, 1),
				Prob5AtLeast2: HypergeometricAtLeast(mainSize, copies, 5, 2)));
		}

		cardOdds.Sort((a, b) =>
		{
			int cmp = b.Copies.CompareTo(a.Copies);
			if (cmp != 0) return cmp;
			bool ha = namedCards.TryGetCard(a.Code, out NamedCard? ca);
			bool hb = namedCards.TryGetCard(b.Code, out NamedCard? cb);
			if (ha && hb)
				return CardCatalogSearchService.CompareCardsCanonical(ca!, cb!);
			return a.Code.CompareTo(b.Code);
		});

		(string Name, int Count)[] topArchetypes = archetypeCounts
			.OrderByDescending(static kv => kv.Value)
			.ThenBy(static kv => kv.Key, StringComparer.OrdinalIgnoreCase)
			.Take(8)
			.Select(static kv => (kv.Key, kv.Value))
			.ToArray();

		(string Tag, int Count)[] topRoles = roleTags
			.OrderByDescending(static kv => kv.Value)
			.Take(8)
			.Select(static kv => (kv.Key, kv.Value))
			.ToArray();

		return new DeckAnalyticsReport(breakdown, curve, cardOdds, topArchetypes, topRoles);
	}

	private static void IncrementRole(Dictionary<string, int> dict, string key) =>
		dict[key] = dict.TryGetValue(key, out int c) ? c + 1 : 1;
}
