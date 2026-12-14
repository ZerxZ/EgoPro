using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed record SideChangeValidation(
	bool IsValid,
	int MainDelta,
	int ExtraDelta,
	int SideDelta,
	bool MultisetConserved,
	string Message);

public sealed record SideChangeDiffSummary(
	IReadOnlyList<int> SidedInToMainOrExtra,
	IReadOnlyList<int> SidedOutToSide,
	IReadOnlyDictionary<int, int> MainInExcessByCode,
	IReadOnlyDictionary<int, int> ExtraInExcessByCode,
	IReadOnlyDictionary<int, int> SideOutExcessByCode);

/// <summary>
/// Match 三局两胜局间换副卡组（<c>ChangeSide</c>）权威状态机（纯 C# 零 Godot 依赖）：
/// <list type="bullet">
/// <item>严格锁定牌池守恒（禁止外部增卡或删卡，零丢牌风险）；</item>
/// <item>支持右键极速跨区互换（Main/Extra ↔ Side）与拖拽调序、Undo/Redo、一键排序与还原初始构筑；</item>
/// <item>补齐 MDPro3 与 YGOPro2 均欠缺的客户端实时张数差值预校验（与服务端 <c>Deck.Check</c> 100% 一致）及 <c>+IN / -OUT</c> 差异角标计算。</item>
/// </list>
/// </summary>
public sealed class SideDeckChangeSession
{
	private const int MaxUndoSteps = 64;
	private readonly record struct Snapshot(int[] Main, int[] Extra, int[] Side);

	private readonly INamedCardRepository _namedCards;
	private readonly Dictionary<int, int> _originalTotalCounts;
	private readonly Dictionary<int, int> _originalMainCounts;
	private readonly Dictionary<int, int> _originalExtraCounts;
	private readonly Dictionary<int, int> _originalSideCounts;
	private readonly List<Snapshot> _undoStack = [];
	private readonly List<Snapshot> _redoStack = [];

	public SideDeckChangeSession(
		YdkDeckData originalDeck,
		INamedCardRepository namedCards,
		int duelNumber = 2,
		int timeoutSeconds = 120)
	{
		ArgumentNullException.ThrowIfNull(originalDeck);
		_namedCards = namedCards;
		DeckName = string.IsNullOrWhiteSpace(originalDeck.Name) ? "Match 卡组" : originalDeck.Name;
		DuelNumber = Math.Max(2, duelNumber);
		TimeoutSeconds = Math.Clamp(timeoutSeconds, 30, 600);

		OriginalMain = [.. originalDeck.Main];
		OriginalExtra = [.. originalDeck.Extra];
		OriginalSide = [.. originalDeck.Side];

		Main = [.. OriginalMain];
		Extra = [.. OriginalExtra];
		Side = [.. OriginalSide];

		_originalMainCounts = CountCodes(OriginalMain);
		_originalExtraCounts = CountCodes(OriginalExtra);
		_originalSideCounts = CountCodes(OriginalSide);
		_originalTotalCounts = CountCodes(OriginalMain.Concat(OriginalExtra).Concat(OriginalSide));
	}

	public string DeckName { get; }
	public int DuelNumber { get; }
	public int TimeoutSeconds { get; }

	public int[] OriginalMain { get; }
	public int[] OriginalExtra { get; }
	public int[] OriginalSide { get; }

	public List<int> Main { get; }
	public List<int> Extra { get; }
	public List<int> Side { get; }

	public bool CanUndo => _undoStack.Count > 0;
	public bool CanRedo => _redoStack.Count > 0;

	public bool IsExtraCard(int code) =>
		_namedCards.TryGetCard(code, out NamedCard? card) && card.IsExtraCard();

	public List<int> GetZoneList(DeckZoneKind zone) => zone switch
	{
		DeckZoneKind.Main => Main,
		DeckZoneKind.Extra => Extra,
		_ => Side,
	};

	/// <summary>
	/// 右键一键换备：Main / Extra → Side，或 Side → 对应 Main / Extra（按卡片类型自动归位）。
	/// </summary>
	public DeckMutationResult TryQuickSwap(DeckZoneKind fromZone, int fromIndex)
	{
		List<int> src = GetZoneList(fromZone);
		if ((uint)fromIndex >= (uint)src.Count)
			return new DeckMutationResult(false, "索引越界。");

		int code = src[fromIndex];
		DeckZoneKind targetZone = fromZone == DeckZoneKind.Side
			? (IsExtraCard(code) ? DeckZoneKind.Extra : DeckZoneKind.Main)
			: DeckZoneKind.Side;

		return TryMoveCard(fromZone, fromIndex, targetZone, -1);
	}

	/// <summary>
	/// 跨区拖拽换备或同区插序（严格禁止外部卡加入与丢牌，临时允许换备中超过目标张数并在校验栏提示平衡）。
	/// </summary>
	public DeckMutationResult TryMoveCard(DeckZoneKind fromZone, int fromIndex, DeckZoneKind requestedToZone, int toIndex = -1)
	{
		List<int> src = GetZoneList(fromZone);
		if ((uint)fromIndex >= (uint)src.Count)
			return new DeckMutationResult(false, "源位置无效。");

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

		// 换备过程允许临时溢出（例如先从主卡组拖出 3 张到副卡组，再从副卡组拖回 3 张），但不超过硬上限防止异常堆积
		int tempCap = toZone switch
		{
			DeckZoneKind.Main => Math.Max(60, OriginalMain.Length + OriginalSide.Length),
			DeckZoneKind.Extra => Math.Max(15, OriginalExtra.Length + OriginalSide.Length),
			_ => Math.Max(30, OriginalSide.Length + 15),
		};
		if (dst.Count >= tempCap)
			return new DeckMutationResult(false, "该区域暂存张数已达换备上限，请先将多余卡片移回对应区域。");

		PushUndoSnapshot();
		src.RemoveAt(fromIndex);
		int insertIdx = toIndex >= 0 && toIndex <= dst.Count ? toIndex : dst.Count;
		dst.Insert(insertIdx, code);
		return new DeckMutationResult(true, "", toZone, insertIdx);
	}

	public void Sort()
	{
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
	}

	public void ResetToOriginal()
	{
		PushUndoSnapshot();
		Main.Clear();
		Main.AddRange(OriginalMain);
		Extra.Clear();
		Extra.AddRange(OriginalExtra);
		Side.Clear();
		Side.AddRange(OriginalSide);
	}

	public bool Undo()
	{
		if (_undoStack.Count == 0) return false;
		_redoStack.Add(CaptureSnapshot());
		Snapshot prev = _undoStack[^1];
		_undoStack.RemoveAt(_undoStack.Count - 1);
		RestoreSnapshot(prev);
		return true;
	}

	public bool Redo()
	{
		if (_redoStack.Count == 0) return false;
		_undoStack.Add(CaptureSnapshot());
		Snapshot next = _redoStack[^1];
		_redoStack.RemoveAt(_redoStack.Count - 1);
		RestoreSnapshot(next);
		return true;
	}

	/// <summary>
	/// 与服务端 <c>YGOProSharp.Core.Deck.Check(Deck)</c> 100% 等价的实时客户端预校验：
	/// 检查主/额外/副卡组张数是否与开局完全一致，以及总牌池多重集合是否守恒。
	/// </summary>
	public SideChangeValidation Validate()
	{
		int mainDelta = Main.Count - OriginalMain.Length;
		int extraDelta = Extra.Count - OriginalExtra.Length;
		int sideDelta = Side.Count - OriginalSide.Length;

		Dictionary<int, int> currentTotal = CountCodes(Main.Concat(Extra).Concat(Side));
		bool conserved = currentTotal.Count == _originalTotalCounts.Count;
		if (conserved)
		{
			foreach (KeyValuePair<int, int> kv in _originalTotalCounts)
			{
				if (!currentTotal.TryGetValue(kv.Key, out int c) || c != kv.Value)
				{
					conserved = false;
					break;
				}
			}
		}

		if (!conserved)
			return new SideChangeValidation(false, mainDelta, extraDelta, sideDelta, false, "⚠ 换备总牌池守恒异常，请点击「还原初始」。");

		if (mainDelta == 0 && extraDelta == 0 && sideDelta == 0)
			return new SideChangeValidation(true, 0, 0, 0, true, "✓ 主/额外/副卡组张数完全平衡，可立即确认进入下一局！");

		var parts = new List<string>(3);
		if (mainDelta > 0) parts.Add($"主卡组多 {mainDelta} 张（需移出到副卡组）");
		else if (mainDelta < 0) parts.Add($"主卡组少 {-mainDelta} 张（需从副卡组补入）");

		if (extraDelta > 0) parts.Add($"额外卡组多 {extraDelta} 张");
		else if (extraDelta < 0) parts.Add($"额外卡组少 {-extraDelta} 张");

		if (sideDelta != 0 && parts.Count == 0)
			parts.Add(sideDelta > 0 ? $"副卡组多 {sideDelta} 张" : $"副卡组少 {-sideDelta} 张");

		return new SideChangeValidation(false, mainDelta, extraDelta, sideDelta, true, "⚠ " + string.Join(" · ", parts));
	}

	/// <summary>
	/// 计算相对初始构筑的精确 <c>+IN</c>（从副卡组换入主/额外）与 <c>-OUT</c>（从主/额外换出到副卡组）差异表。
	/// </summary>
	public SideChangeDiffSummary ComputeDiff()
	{
		Dictionary<int, int> curMain = CountCodes(Main);
		Dictionary<int, int> curExtra = CountCodes(Extra);
		Dictionary<int, int> curSide = CountCodes(Side);

		var mainIn = new Dictionary<int, int>();
		var extraIn = new Dictionary<int, int>();
		var sideOut = new Dictionary<int, int>();
		var sidedInList = new List<int>();
		var sidedOutList = new List<int>();

		foreach (KeyValuePair<int, int> kv in curMain)
		{
			int orig = _originalMainCounts.TryGetValue(kv.Key, out int oc) ? oc : 0;
			if (kv.Value > orig)
			{
				int diff = kv.Value - orig;
				mainIn[kv.Key] = diff;
				for (int i = 0; i < diff; i++) sidedInList.Add(kv.Key);
			}
		}

		foreach (KeyValuePair<int, int> kv in curExtra)
		{
			int orig = _originalExtraCounts.TryGetValue(kv.Key, out int oc) ? oc : 0;
			if (kv.Value > orig)
			{
				int diff = kv.Value - orig;
				extraIn[kv.Key] = diff;
				for (int i = 0; i < diff; i++) sidedInList.Add(kv.Key);
			}
		}

		foreach (KeyValuePair<int, int> kv in curSide)
		{
			int orig = _originalSideCounts.TryGetValue(kv.Key, out int oc) ? oc : 0;
			if (kv.Value > orig)
			{
				int diff = kv.Value - orig;
				sideOut[kv.Key] = diff;
				for (int i = 0; i < diff; i++) sidedOutList.Add(kv.Key);
			}
		}

		return new SideChangeDiffSummary(sidedInList, sidedOutList, mainIn, extraIn, sideOut);
	}

	public DeckBreakdownStats ComputeBreakdown()
	{
		int mMon = 0, mSp = 0, mTr = 0;
		for (int i = 0; i < Main.Count; i++)
		{
			if (!_namedCards.TryGetCard(Main[i], out NamedCard? c)) continue;
			if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Trap)) mTr++;
			else if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Spell)) mSp++;
			else mMon++;
		}
		int eFus = 0, eSyn = 0, eXyz = 0, eLnk = 0;
		for (int i = 0; i < Extra.Count; i++)
		{
			if (!_namedCards.TryGetCard(Extra[i], out NamedCard? c)) continue;
			if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Link)) eLnk++;
			else if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Xyz)) eXyz++;
			else if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Synchro)) eSyn++;
			else if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Fusion)) eFus++;
		}
		int sMon = 0, sSp = 0, sTr = 0;
		for (int i = 0; i < Side.Count; i++)
		{
			if (!_namedCards.TryGetCard(Side[i], out NamedCard? c)) continue;
			if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Trap)) sTr++;
			else if (c.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Spell)) sSp++;
			else sMon++;
		}
		return new DeckBreakdownStats(Main.Count, mMon, mSp, mTr, Extra.Count, eFus, eSyn, eXyz, eLnk, Side.Count, sMon, sSp, sTr);
	}

	public YdkDeckData ToYdkDeckData() => new(DeckName, [.. Main], [.. Extra], [.. Side], []);

	private static Dictionary<int, int> CountCodes(IEnumerable<int> codes)
	{
		var map = new Dictionary<int, int>();
		foreach (int c in codes)
			map[c] = map.TryGetValue(c, out int cur) ? cur + 1 : 1;
		return map;
	}

	private void PushUndoSnapshot()
	{
		_undoStack.Add(CaptureSnapshot());
		if (_undoStack.Count > MaxUndoSteps)
			_undoStack.RemoveAt(0);
		_redoStack.Clear();
	}

	private Snapshot CaptureSnapshot() => new([.. Main], [.. Extra], [.. Side]);

	private void RestoreSnapshot(Snapshot s)
	{
		Main.Clear(); Main.AddRange(s.Main);
		Extra.Clear(); Extra.AddRange(s.Extra);
		Side.Clear(); Side.AddRange(s.Side);
	}
}
