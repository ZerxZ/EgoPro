using EgoPro.Backend.Content;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 权威卡组编辑会话（纯 C# 零 Godot 依赖）：
/// 持有 Main / Extra / Side 列表、64 步 Undo/Redo 命令栈、别名共享限数校验、规范排序、洗牌与 YDKE/.ydk 编解码。
/// </summary>
public sealed partial class DeckEditSession
{
	public const int MaxMainCards = 60;
	public const int MaxExtraCards = 15;
	public const int MaxSideCards = 15;

	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _cardRepo;
	private readonly BanlistCatalog _banlists;
	private readonly Func<EraGameContentSnapshot> _contentSource;
	private EraGameContentSnapshot Content => _contentSource();

	public DeckEditSession(
		string deckId,
		string deckName,
		string group,
		string sourceKind,
		bool isEditable,
		string? filePath,
		string activeBanlistId,
		IEnumerable<int> main,
		IEnumerable<int> extra,
		IEnumerable<int> side,
		DeckExtendedMetadata? metadata,
		INamedCardRepository namedCards,
		ICardRepository cardRepo,
		BanlistCatalog banlists,
		Func<EraGameContentSnapshot>? contentSource = null)
	{
		DeckId = deckId;
		DeckName = deckName;
		Group = group;
		SourceKind = sourceKind;
		IsEditable = isEditable;
		FilePath = filePath;
		ActiveBanlistId = string.IsNullOrWhiteSpace(activeBanlistId) ? banlists.DefaultBanlistId : activeBanlistId;
		Metadata = metadata ?? new DeckExtendedMetadata();
		_namedCards = namedCards;
		_cardRepo = cardRepo;
		_banlists = banlists;
		_contentSource = contentSource ?? EraGameContentRegistry.GetOrLoadDefault;

		Main = [];
		Extra = [];
		Side = [];

		foreach (int code in main)
		{
			if (code <= 0) continue;
			if (IsExtraCard(code)) Extra.Add(code);
			else Main.Add(code);
		}
		foreach (int code in extra)
		{
			if (code <= 0) continue;
			if (IsExtraCard(code)) Extra.Add(code);
			else Main.Add(code);
		}
		foreach (int code in side)
		{
			if (code > 0) Side.Add(code);
		}
		MarkSaved();
	}

	public string DeckId { get; internal set; }
	public string DeckName { get; internal set; }
	public string Group { get; internal set; }
	public string SourceKind { get; internal set; }
	public bool IsEditable { get; internal set; }
	public string? FilePath { get; internal set; }
	public string ActiveBanlistId { get; set; }
	public DeckExtendedMetadata Metadata { get; set; }

	/// <summary>
	/// 故事模式（<see cref="EraWorldGameMode.Story"/>）可选持有卡池张数上限表（<c>null</c> 表示自由模式 / 大厅竞技自由构筑，无持有张数限制）。
	/// </summary>
	public IReadOnlyDictionary<int, int>? OwnedCardLimits { get; set; }

	public List<int> Main { get; }
	public List<int> Extra { get; }
	public List<int> Side { get; }

	public Banlist? ActiveBanlist => _banlists.ResolveBanlist(ActiveBanlistId);

	public bool IsExtraCard(int code) =>
		_namedCards.TryGetCard(code, out NamedCard? card) && card.IsExtraCard();

	public int GetCanonicalRuleCode(int code)
	{
		if (_namedCards.TryGetCard(code, out NamedCard? card) && card.Alias > 0)
			return card.Alias;
		return code;
	}

	public int GetCardLimit(int code)
	{
		int alias = _namedCards.TryGetCard(code, out NamedCard? card) ? card.Alias : 0;
		return BanlistCatalog.GetStrictQuantity(ActiveBanlist, code, alias);
	}

	/// <summary>
	/// 返回当前故事模式卡池中与 <paramref name="code"/> 同名（含异画/视作同名别名）的持有总张数；
	/// 若 <see cref="OwnedCardLimits"/> 为 <c>null</c>（自由模式/大厅自由构筑），返回 <c>-1</c> 表示不设持有上限。
	/// </summary>
	public int GetOwnedCopyCount(int code)
	{
		if (OwnedCardLimits is null)
			return -1;
		if (code <= 0)
			return 0;

		int canonical = GetCanonicalRuleCode(code);
		if (canonical == code && !_namedCards.TryGetCard(code, out _))
			return OwnedCardLimits.GetValueOrDefault(code, 0);

		int total = 0;
		foreach ((int ownedCode, int qty) in OwnedCardLimits)
		{
			if (qty > 0 && GetCanonicalRuleCode(ownedCode) == canonical)
				total += qty;
		}
		return total;
	}

	/// <summary>统计主/额外/副卡组中与 <paramref name="code"/> 规则同名（含异画/视作同名别名）的总投入张数。</summary>
	public int CountEquivalentCopies(int code)
	{
		if (code <= 0) return 0;
		int canonical = GetCanonicalRuleCode(code);
		int count = 0;

		void Scan(List<int> list)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (GetCanonicalRuleCode(list[i]) == canonical)
					count++;
			}
		}

		Scan(Main);
		Scan(Extra);
		Scan(Side);
		return count;
	}

	public List<int> GetZoneList(DeckZoneKind zone) => zone switch
	{
		DeckZoneKind.Main => Main,
		DeckZoneKind.Extra => Extra,
		DeckZoneKind.Side => Side,
		_ => Main,
	};

	public DeckMutationResult TryAddCard(int code, DeckZoneKind requestedZone = DeckZoneKind.Main, int insertIndex = -1)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.read_only"));
		if (code <= 0)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.invalid_card"));
		if (_namedCards.TryGetCard(code, out NamedCard? card) && card.HasType(CardType.Token))
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.token"));

		int limit = GetCardLimit(code);
		int currentCopies = CountEquivalentCopies(code);
		if (currentCopies >= limit)
		{
			string reason = limit switch
			{
				0 => Content.UiText("deck.workspace.limit.forbidden"),
				1 => Content.UiText("deck.workspace.limit.limited"),
				2 => Content.UiText("deck.workspace.limit.semi_limited"),
				_ => Content.UiText("deck.workspace.limit.copies"),
			};
			return new DeckMutationResult(false, reason);
		}

		int ownedCopies = GetOwnedCopyCount(code);
		if (ownedCopies >= 0 && currentCopies >= ownedCopies)
		{
			string ownedReason = ownedCopies <= 0
				? Content.UiText("deck.workspace.limit.not_owned")
				: Content.FormatText("deck.workspace.limit.owned", ("count", ownedCopies));
			return new DeckMutationResult(false, ownedReason);
		}

		bool isExtra = IsExtraCard(code);
		DeckZoneKind targetZone = requestedZone == DeckZoneKind.Side
			? DeckZoneKind.Side
			: (isExtra ? DeckZoneKind.Extra : DeckZoneKind.Main);

		List<int> targetList = GetZoneList(targetZone);
		int cap = targetZone switch
		{
			DeckZoneKind.Main => MaxMainCards,
			DeckZoneKind.Extra => MaxExtraCards,
			_ => MaxSideCards,
		};

		// 若目标主/额外已满且副卡组未满，按 MDPro3 习惯自动溢出提示或转副卡组
		if (targetList.Count >= cap)
		{
			if (targetZone != DeckZoneKind.Side && Side.Count < MaxSideCards)
			{
				targetZone = DeckZoneKind.Side;
				targetList = Side;
				insertIndex = -1;
			}
			else
			{
				string zoneLabel = Content.FormatText("deck.workspace.limit.full", ("zone", FormatZoneName(targetZone)), ("limit", cap));
				return new DeckMutationResult(false, zoneLabel);
			}
		}

		PushUndoSnapshot();
		int idx = insertIndex >= 0 && insertIndex <= targetList.Count ? insertIndex : targetList.Count;
		targetList.Insert(idx, code);
		return new DeckMutationResult(true, "", targetZone, idx);
	}

	public DeckMutationResult TryRemoveCard(DeckZoneKind zone, int index)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));
		List<int> list = GetZoneList(zone);
		if ((uint)index >= (uint)list.Count)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.out_of_range"));

		PushUndoSnapshot();
		list.RemoveAt(index);
		return new DeckMutationResult(true, "", zone, index);
	}

	public DeckMutationResult TryDuplicateCard(DeckZoneKind zone, int index)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));
		List<int> list = GetZoneList(zone);
		if ((uint)index >= (uint)list.Count)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.out_of_range"));

		int code = list[index];
		return TryAddCard(code, zone, index + 1);
	}

	public DeckMutationResult TryMoveCard(DeckZoneKind fromZone, int fromIndex, DeckZoneKind requestedToZone, int toIndex = -1)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));

		List<int> src = GetZoneList(fromZone);
		if ((uint)fromIndex >= (uint)src.Count)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.invalid_source"));

		int code = src[fromIndex];
		bool isExtra = IsExtraCard(code);
		DeckZoneKind toZone = requestedToZone == DeckZoneKind.Side
			? DeckZoneKind.Side
			: (isExtra ? DeckZoneKind.Extra : DeckZoneKind.Main);

		List<int> dst = GetZoneList(toZone);
		if (fromZone == toZone)
		{
			int destIdx = toIndex < 0 ? dst.Count - 1 : Math.Clamp(toIndex, 0, dst.Count - 1);
			if (destIdx == fromIndex)
				return new DeckMutationResult(true, "", toZone, destIdx);

			PushUndoSnapshot();
			src.RemoveAt(fromIndex);
			dst.Insert(destIdx, code);
			return new DeckMutationResult(true, "", toZone, destIdx);
		}

		int cap = toZone switch
		{
			DeckZoneKind.Main => MaxMainCards,
			DeckZoneKind.Extra => MaxExtraCards,
			_ => MaxSideCards,
		};
		if (dst.Count >= cap)
			return new DeckMutationResult(false, Content.FormatText("deck.workspace.limit.full", ("zone", FormatZoneName(toZone)), ("limit", cap)));

		PushUndoSnapshot();
		src.RemoveAt(fromIndex);
		int insertIdx = toIndex >= 0 && toIndex <= dst.Count ? toIndex : dst.Count;
		dst.Insert(insertIdx, code);
		return new DeckMutationResult(true, "", toZone, insertIdx);
	}

	public DeckMutationResult Sort()
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));

		int CompareCode(int a, int b)
		{
			if (a == b) return 0;
			bool hasA = _namedCards.TryGetCard(a, out NamedCard? ca);
			bool hasB = _namedCards.TryGetCard(b, out NamedCard? cb);
			if (hasA && hasB)
				return CardCatalogSearchService.CompareCardsCanonical(ca!, cb!);
			if (hasA != hasB)
				return hasA ? -1 : 1;
			return a.CompareTo(b);
		}

		PushUndoSnapshot();
		Main.Sort(CompareCode);
		Extra.Sort(CompareCode);
		Side.Sort(CompareCode);
		return new DeckMutationResult(true, Content.UiText("deck.workspace.edit.sorted"));
	}

	public DeckMutationResult ShuffleMain(Random? rng = null)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));
		if (Main.Count <= 1)
			return new DeckMutationResult(true, Content.UiText("deck.workspace.edit.too_few"));

		PushUndoSnapshot();
		Random r = rng ?? Random.Shared;
		for (int i = Main.Count - 1; i > 0; i--)
		{
			int j = r.Next(i + 1);
			(Main[i], Main[j]) = (Main[j], Main[i]);
		}
		return new DeckMutationResult(true, Content.UiText("deck.workspace.edit.shuffled"));
	}

	public DeckMutationResult Clear()
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));
		if (Main.Count == 0 && Extra.Count == 0 && Side.Count == 0)
			return new DeckMutationResult(true, Content.UiText("deck.workspace.edit.empty"));

		PushUndoSnapshot();
		Main.Clear();
		Extra.Clear();
		Side.Clear();
		return new DeckMutationResult(true, Content.UiText("deck.workspace.edit.cleared"));
	}

	private string FormatZoneName(DeckZoneKind z) => z switch
	{
		DeckZoneKind.Main => Content.UiText("deck.workspace.zone.main"),
		DeckZoneKind.Extra => Content.UiText("deck.workspace.zone.extra"),
		_ => Content.UiText("deck.workspace.zone.side"),
	};
}
