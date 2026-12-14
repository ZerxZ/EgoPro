using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	private List<int> BuildFallbackRunDeck()
	{
		var deck = new List<int>();
		for (int i = 0; i < 60; i++)
		{
			int code = DungeonValue("dungeon_fallback_card", 0, 0, int.MaxValue, i);
			if (code == 0)
				break;
			if (_namedCards.TryGetCard(code, out var card) && card is not null && !card.IsExtraCard())
				deck.Add(code);
		}
		return deck;
	}

	private string ResolveCardName(int code) =>
		_namedCards.TryGetCard(code, out NamedCard? nc) && nc is not null && !string.IsNullOrWhiteSpace(nc.Name)
			? nc.Name
			: _content.FormatText("dungeon.deck.card", ("code", code));

	private DungeonDeckCardSummary BuildCardSummary(int code, int qty, bool forceExtra = false)
	{
		_namedCards.TryGetCard(code, out NamedCard? nc);
		string name = nc is not null && !string.IsNullOrWhiteSpace(nc.Name) ? nc.Name : _content.FormatText("dungeon.deck.card", ("code", code));
		return new DungeonDeckCardSummary(
			CardCode: code,
			CardName: name,
			Quantity: qty,
			CardType: nc?.Type ?? 0x21,
			Attribute: nc?.Attribute ?? 0x10,
			Level: nc?.Level ?? 4,
			Attack: nc?.Attack ?? 1500,
			Defense: nc?.Defense ?? 1200,
			IsExtra: forceExtra || (nc?.IsExtraCard() ?? false));
	}

	private DungeonRunSnapshot BuildSnapshotInternal()
	{
		(int walletCoins, _, _) = _cardShop.GetEconomySummary();
		RoguelikeDungeonRun? run = _save.ActiveRun;
		if (run is null)
		{
			int initialLp = DungeonValue("dungeon_initial_lp", 8000, 1000, 32000);
			return new DungeonRunSnapshot(
				HasActiveRun: false,
				IsCompleted: false,
				IsFailed: false,
				TotalRunsStarted: _save.TotalRunsStarted,
				TotalClears: _save.TotalClears,
				BestFloorReached: _save.BestFloorReached,
				CurrentFloor: 0,
				TotalFloors: TotalFloors,
				CurrentLp: initialLp,
				MaxLp: initialLp,
				StartHand: 5,
				EarnedDp: 0,
				BattlesWon: 0,
				SourceDeckName: _content.UiText("dungeon.run.not_started"),
				MainDeckCount: 0,
				ExtraDeckCount: 0,
				OwnedRelics: [],
				Nodes: [],
				PendingEventKind: "",
				PendingEventNodeId: "",
				PendingRelicChoices: [],
				PendingMystery: null,
				PurgeableDeckCards: [],
				RunLog: [],
				LastStatusMessage: _lastStatusMessage,
				WalletCoins: walletCoins,
				SeedCode: "",
				ElapsedSeconds: 0,
				AllRunDeckCards: [],
				PendingMerchantCards: [],
				PendingMerchantRelics: [],
				MerchantPurgeCost: 75,
				MerchantPurgeUsed: false);
		}

		EnsureNodeCoordinatesHydrated(run);
		int actualMaxFloor = run.Nodes.Count > 0
			? Math.Max(2, run.Nodes.Max(static n => n.Floor) + 1)
			: TotalFloors;

		var ownedRelics = run.RelicIds
			.Select(FindRelicById)
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		var pendingRelics = run.PendingRelicOptions
			.Select(FindRelicById)
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		DungeonMysteryDef? pendingMys = !string.IsNullOrEmpty(run.PendingMysteryId)
			? _mysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal))
			: null;

		var nodeSnaps = run.Nodes.Select(n => new DungeonNodeSnapshot(
			NodeId: n.NodeId,
			Floor: n.Floor,
			Column: n.Column,
			Kind: n.Kind,
			KindGlyph: FormatNodeGlyph(n.Kind),
			Title: string.IsNullOrWhiteSpace(n.OpponentName) ? FormatNodeTitle(n.Kind) : n.Title,
			OpponentName: n.OpponentName,
			AccentHex: FormatNodeAccent(n.Kind),
			Cleared: n.Cleared,
			IsCurrent: string.Equals(n.NodeId, run.CurrentNodeId, StringComparison.Ordinal),
			IsReachable: IsNodeReachableInternal(run, n),
			NextNodeIds: [.. n.NextNodeIds],
			NormalizedX: n.NormalizedX,
			JitterY: n.JitterY)).ToList();

		var purgeCards = run.RunMainDeck
			.GroupBy(static c => c)
			.Select(g => BuildCardSummary(g.Key, g.Count(), forceExtra: false))
			.OrderByDescending(static c => c.Attack)
			.ThenBy(static c => c.CardCode)
			.ToList();

		var allDeckCards = new List<DungeonDeckCardSummary>(purgeCards.Count + 8);
		allDeckCards.AddRange(purgeCards);
		allDeckCards.AddRange(run.RunExtraDeck
			.GroupBy(static c => c)
			.Select(g => BuildCardSummary(g.Key, g.Count(), forceExtra: true))
			.OrderByDescending(static c => c.Attack)
			.ThenBy(static c => c.CardCode));

		var merchantCards = run.PendingMerchantCards.Select(item =>
		{
			_namedCards.TryGetCard(item.CardCode, out NamedCard? nc);
			return new DungeonMerchantCardOffer(
				OfferIndex: item.OfferIndex,
				CardCode: item.CardCode,
				CardName: ResolveCardName(item.CardCode),
				CardType: nc?.Type ?? 0x21,
				Attribute: nc?.Attribute ?? 0x10,
				Level: nc?.Level ?? 4,
				Attack: nc?.Attack ?? 1600,
				Defense: nc?.Defense ?? 1200,
				IsExtra: nc?.IsExtraCard() ?? false,
				PriceDp: item.PriceDp,
				IsOnSale: item.IsOnSale,
				Sold: item.Sold);
		}).ToList();

		var merchantRelics = run.PendingMerchantRelics
			.Select(item => FindRelicById(item.RelicId) is { } rel
				? new DungeonMerchantRelicOffer(item.RelicId, rel, item.PriceDp, item.Sold)
				: null)
			.Where(static x => x is not null)
			.Cast<DungeonMerchantRelicOffer>()
			.ToList();

		int elapsed = run.StartedAtUnixSeconds > 0
			? (int)Math.Clamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - run.StartedAtUnixSeconds, 0, 359999)
			: 0;

		return new DungeonRunSnapshot(
			HasActiveRun: run.IsActive,
			IsCompleted: run.IsCompleted,
			IsFailed: run.IsFailed,
			TotalRunsStarted: _save.TotalRunsStarted,
			TotalClears: _save.TotalClears,
			BestFloorReached: _save.BestFloorReached,
			CurrentFloor: Math.Max(0, run.CurrentFloor + 1),
			TotalFloors: actualMaxFloor,
			CurrentLp: run.CurrentLp,
			MaxLp: run.MaxLp,
			StartHand: Math.Clamp(5 + run.StartHandBonus, 5, 8),
			EarnedDp: run.EarnedDp,
			BattlesWon: run.BattlesWon,
			SourceDeckName: run.SourceDeckName,
			MainDeckCount: run.RunMainDeck.Count,
			ExtraDeckCount: run.RunExtraDeck.Count,
			OwnedRelics: ownedRelics,
			Nodes: nodeSnaps,
			PendingEventKind: run.PendingEventKind,
			PendingEventNodeId: run.PendingEventNodeId,
			PendingRelicChoices: pendingRelics,
			PendingMystery: pendingMys,
			PurgeableDeckCards: purgeCards,
			RunLog: [.. run.RunLog],
			LastStatusMessage: _lastStatusMessage,
			WalletCoins: walletCoins,
			SeedCode: FormatSeedCode(run.Seed),
			ElapsedSeconds: elapsed,
			AllRunDeckCards: allDeckCards,
			PendingMerchantCards: merchantCards,
			PendingMerchantRelics: merchantRelics,
			MerchantPurgeCost: ComputeMerchantPurgeCost(run),
			MerchantPurgeUsed: run.MerchantPurgeUsed,
			RestHealAmount: run.PendingEventKind == "rest" ? ComputeRestHeal(run) : 0);
	}
}
