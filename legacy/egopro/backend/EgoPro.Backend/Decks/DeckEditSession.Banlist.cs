namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
	/// <summary>仅展开表中明确列出的禁限项。不能从卡池反查，否则会遗漏尚未安装的卡，并把白名单外的全卡池列作禁卡。</summary>
	public DeckBanlistIndex ReadBanlist()
	{
		var summary = _banlists.ResolveSummary(ActiveBanlistId);
		var table = ActiveBanlist;
		if (table is null) return new(summary, []);

		var usage = SnapshotCopyCounts();
		List<BanlistCard> cards = [];
		foreach (int code in table.BannedIds.Concat(table.LimitedIds).Concat(table.SemiLimitedIds).Distinct())
		{
			if (code <= 0) continue;
			_namedCards.TryGetCard(code, out var card);
			// 同一张卡多次出现或同时列出异画时，分组必须与编辑器实际准入上限一致。
			int limit = BanlistCatalog.GetStrictQuantity(table, code, card?.Alias ?? 0);
			cards.Add(new(code, card?.Name, limit) { Copies = usage.GetValueOrDefault(GetCanonicalRuleCode(code)) });
		}
		return new(summary, cards.OrderBy(static c => c.Limit).ToArray());
	}
}

public sealed record BanlistCard(int Code, string? Name, int Limit)
{
	public int Copies { get; init; }
	public bool ExceedsLimit => Copies > Limit;
}

public sealed record DeckBanlistIndex(BanlistSummary Table, IReadOnlyList<BanlistCard> Cards)
{
	/// <summary>组计数跟随输入框，切换分组不会影响其他分组的数量，也不占用卡池检索条件。</summary>
	public BanlistMatches Search(string? keyword = null, int? limit = null, bool inDeckOnly = false)
	{
		string term = keyword?.Trim() ?? "";
		int[] counts = new int[3];
		List<BanlistCard> rows = [];
		foreach (var card in Cards)
		{
			if (inDeckOnly && card.Copies == 0) continue;
			if (term.Length > 0 && card.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) != true
				&& !card.Code.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(term, StringComparison.Ordinal))
				continue;
			counts[card.Limit]++;
			if (limit is null || card.Limit == limit) rows.Add(card);
		}
		return new(rows, counts);
	}
}

public sealed record BanlistMatches(IReadOnlyList<BanlistCard> Rows, IReadOnlyList<int> Counts);
