using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	public DungeonActionOutcome ResolveMerchantBuyCard(int offerIndex)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.absent"), BuildSnapshotInternal());

			DungeonMerchantCardItemState? item = run.PendingMerchantCards.FirstOrDefault(c => c.OfferIndex == offerIndex);
			if (item is null || item.Sold)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.card_sold"), BuildSnapshotInternal());

			string cname = ResolveCardName(item.CardCode);
			if (!_cardShop.TrySpendCoins(item.PriceDp, _content.FormatText("dungeon.merchant.card_bill", ("card", cname))))
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.merchant.poor", ("price", item.PriceDp)), BuildSnapshotInternal());

			item.Sold = true;
			bool isExtra = _namedCards.TryGetCard(item.CardCode, out NamedCard? nc) && nc is not null && nc.IsExtraCard();
			if (isExtra)
				run.RunExtraDeck.Add(item.CardCode);
			else
				run.RunMainDeck.Add(item.CardCode);
			string deckLabel = _content.UiText(isExtra ? "dungeon.deck.extra" : "dungeon.deck.main");
			_lastStatusMessage = _content.FormatText("dungeon.merchant.card_bought", ("price", item.PriceDp), ("card", cname), ("deck", deckLabel));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantBuyRelic(string relicId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.absent"), BuildSnapshotInternal());

			DungeonMerchantRelicItemState? item = run.PendingMerchantRelics.FirstOrDefault(r => string.Equals(r.RelicId, relicId, StringComparison.Ordinal));
			if (item is null || item.Sold)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.relic_sold"), BuildSnapshotInternal());

			DungeonRelicDef? relic = FindRelicById(relicId);
			if (relic is null || run.RelicIds.Contains(relic.Id))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.relic_missing"), BuildSnapshotInternal());

			if (!_cardShop.TrySpendCoins(item.PriceDp, _content.FormatText("dungeon.merchant.relic_bill", ("relic", relic.Name))))
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.merchant.poor", ("price", item.PriceDp)), BuildSnapshotInternal());

			item.Sold = true;
			ApplyRelicInternal(run, relic);
			_lastStatusMessage = _content.FormatText("dungeon.merchant.relic_bought", ("price", item.PriceDp), ("relic", relic.Name), ("detail", relic.Description));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantPurgeCard(int cardCode)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.absent"), BuildSnapshotInternal());

			if (run.MerchantPurgeUsed)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.purge_used"), BuildSnapshotInternal());

			if (run.RunMainDeck.Count <= MinRunMainDeckSize)
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.merchant.min", ("size", MinRunMainDeckSize)), BuildSnapshotInternal());

			int idx = run.RunMainDeck.IndexOf(cardCode);
			if (idx < 0)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.missing"), BuildSnapshotInternal());

			int cost = ComputeMerchantPurgeCost(run);
			string cname = ResolveCardName(cardCode);
			if (!_cardShop.TrySpendCoins(cost, _content.FormatText("dungeon.merchant.purge_bill", ("card", cname))))
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.merchant.purge_poor", ("price", cost)), BuildSnapshotInternal());

			run.RunMainDeck.RemoveAt(idx);
			run.PurgesUsed++;
			run.MerchantPurgeUsed = true;
			_lastStatusMessage = _content.FormatText("dungeon.merchant.purged", ("price", cost), ("card", cname), ("count", run.RunMainDeck.Count));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantLeave()
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.merchant.absent"), BuildSnapshotInternal());

			CompletePendingNodeInternal(run);
			_lastStatusMessage = _content.UiText("dungeon.merchant.leave");
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	private void RollMerchantInventoryInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		var rng = new Random(run.Seed ^ (node.Floor * 48611 + node.Column * 9973));
		run.PendingMerchantCards.Clear();
		run.PendingMerchantRelics.Clear();

		var sourcePool = _namedCards.GetAllCards()
			.Where(static c => (c.Type & 0x4000) == 0 && !string.IsNullOrWhiteSpace(c.Name))
			.DistinctBy(static c => c.Id)
			.ToList();
		int offerCount = Math.Min(sourcePool.Count, DungeonValue("dungeon_merchant_cards", 4, 1, 16));
		int saleIndex = offerCount > 0 ? rng.Next(offerCount) : -1;
		for (int i = 0; i < offerCount; i++)
		{
			int index = rng.Next(i, sourcePool.Count);
			(sourcePool[i], sourcePool[index]) = (sourcePool[index], sourcePool[i]);
			var card = sourcePool[i];
			int picked = card.Id;
			bool onSale = i == saleIndex;
			int basePrice = DungeonValue("calc_dungeon_card_price", 100, 1, 1_000_000,
				card.IsExtraCard(), card.Attack, card.Level, onSale, rng.Next(10000));

			run.PendingMerchantCards.Add(new DungeonMerchantCardItemState
			{
				OfferIndex = i,
				CardCode = picked,
				PriceDp = basePrice,
				IsOnSale = onSale,
				Sold = false,
			});
		}

		List<string> relPicks = RollRelicChoicesInternal(run, DungeonValue("dungeon_merchant_relics", 2, 0, 16));
		foreach (string rid in relPicks)
		{
			if (FindRelicById(rid) is { } def)
			{
				run.PendingMerchantRelics.Add(new DungeonMerchantRelicItemState
				{
					RelicId = def.Id,
					PriceDp = DungeonValue("calc_dungeon_relic_price", Math.Max(1, def.Price), 1, 1_000_000, def.Price),
					Sold = false,
				});
			}
		}
	}

	private int PickRewardCardCode(int seedVal)
	{
		var rng = new Random(seedVal);
		int preferred = DungeonValue("dungeon_random_card", 0, 0, int.MaxValue, rng.Next(10000));
		if (preferred > 0 && _namedCards.TryGetCard(preferred, out _))
			return preferred;
		var all = _namedCards.GetAllCards().Where(static c => (c.Type & 0x4000) == 0).ToList();
		return all.Count > 0 ? all[rng.Next(all.Count)].Id : 0;
	}

	private void AddCardToRunDeckInternal(RoguelikeDungeonRun run, int cardCode)
	{
		bool isExtra = _namedCards.TryGetCard(cardCode, out NamedCard? nc) && nc is not null && nc.IsExtraCard();
		if (isExtra)
			run.RunExtraDeck.Add(cardCode);
		else
			run.RunMainDeck.Add(cardCode);
	}
}
