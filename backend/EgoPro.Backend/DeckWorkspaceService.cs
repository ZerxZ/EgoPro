using System.Globalization;
using System.Text;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public enum DeckZoneKind
{
	Main = 0,
	Extra = 1,
	Side = 2,
}

public sealed record DeckExtendedMetadata
{
	public int[] PickupCodes { get; init; } = [];
	public int CaseId { get; init; }
	public int ProtectorId { get; init; }
	public int FieldId { get; init; }
	public int GraveId { get; init; }
	public int StandId { get; init; }
	public int MateId { get; init; }
}

public sealed record DeckListItem(
	string Id,
	string Name,
	string DisplayName,
	string Group,
	string SourceKind,
	bool IsEditable,
	string? FilePath,
	int MainCount,
	int ExtraCount,
	int SideCount,
	IReadOnlyList<int> PickupCodes,
	DateTime LastWriteUtc);

public sealed record DeckBreakdownStats(
	int MainTotal,
	int MainMonsters,
	int MainSpells,
	int MainTraps,
	int ExtraTotal,
	int ExtraFusion,
	int ExtraSynchro,
	int ExtraXyz,
	int ExtraLink,
	int SideTotal,
	int SideMonsters,
	int SideSpells,
	int SideTraps);

public sealed record DeckValidationSummary(
	bool IsValid,
	IReadOnlyList<DeckValidationError> Errors,
	IReadOnlyList<string> Messages);

public sealed record DeckMutationResult(bool Success, string Message, DeckZoneKind AffectedZone = DeckZoneKind.Main, int AffectedIndex = -1);

public sealed record DeckPreviewData(
	string DeckId,
	string Name,
	string DisplayName,
	string Group,
	string SourceKind,
	bool IsEditable,
	int[] Main,
	int[] Extra,
	int[] Side,
	int[] PickupCodes,
	DeckBreakdownStats Breakdown);

/// <summary>
/// 权威卡组编辑会话（纯 C# 零 Godot 依赖）：
/// 持有 Main / Extra / Side 列表、64 步 Undo/Redo 命令栈、别名共享限数校验、规范排序、洗牌与 YDKE/.ydk 编解码。
/// </summary>
public sealed class DeckEditSession
{
	private const int MaxUndoSteps = 64;
	public const int MaxMainCards = 60;
	public const int MaxExtraCards = 15;
	public const int MaxSideCards = 15;

	private readonly record struct Snapshot(int[] Main, int[] Extra, int[] Side);

	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _cardRepo;
	private readonly BanlistCatalog _banlists;
	private readonly List<Snapshot> _undoStack = [];
	private readonly List<Snapshot> _redoStack = [];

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
		BanlistCatalog banlists)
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
	}

	public string DeckId { get; internal set; }
	public string DeckName { get; internal set; }
	public string Group { get; internal set; }
	public string SourceKind { get; internal set; }
	public bool IsEditable { get; internal set; }
	public string? FilePath { get; internal set; }
	public string ActiveBanlistId { get; set; }
	public bool IsDirty { get; internal set; }
	public DeckExtendedMetadata Metadata { get; set; }

	/// <summary>
	/// 故事模式（<see cref="EraWorldGameMode.Story"/>）可选持有卡池张数上限表（<c>null</c> 表示自由模式 / 大厅竞技自由构筑，无持有张数限制）。
	/// </summary>
	public IReadOnlyDictionary<int, int>? OwnedCardLimits { get; set; }

	public List<int> Main { get; }
	public List<int> Extra { get; }
	public List<int> Side { get; }

	public bool CanUndo => _undoStack.Count > 0;
	public bool CanRedo => _redoStack.Count > 0;
	public int UndoCount => _undoStack.Count;
	public int RedoCount => _redoStack.Count;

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
			return new DeckMutationResult(false, "当前卡组为只读外部/预组卡组，请先点击「克隆到本地」再编辑。");
		if (code <= 0)
			return new DeckMutationResult(false, "无效卡密。");
		if (_namedCards.TryGetCard(code, out NamedCard? card) && card.HasType(CardType.Token))
			return new DeckMutationResult(false, "衍生物（Token）不能加入卡组。");

		int limit = GetCardLimit(code);
		int currentCopies = CountEquivalentCopies(code);
		if (currentCopies >= limit)
		{
			string reason = limit switch
			{
				0 => "该卡在当前禁限表中为【禁止卡】，可切换至 N/A 解除限制。",
				1 => "该卡为【限制卡】，最多投入 1 张。",
				2 => "该卡为【准限制卡】，最多投入 2 张。",
				_ => "同名/异画卡最多投入 3 张。",
			};
			return new DeckMutationResult(false, reason);
		}

		int ownedCopies = GetOwnedCopyCount(code);
		if (ownedCopies >= 0 && currentCopies >= ownedCopies)
		{
			string ownedReason = ownedCopies <= 0
				? "故事模式尚未持有该卡（可通过卡店拆包、街区决斗或单人试炼获取新卡）。"
				: $"故事模式仅持有 {ownedCopies} 张该卡，已全部投入当前卡组。";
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
				string zoneLabel = targetZone switch
				{
					DeckZoneKind.Main => "主卡组已满（上限 60 张）",
					DeckZoneKind.Extra => "额外卡组已满（上限 15 张）",
					_ => "副卡组已满（上限 15 张）",
				};
				return new DeckMutationResult(false, zoneLabel);
			}
		}

		PushUndoSnapshot();
		int idx = insertIndex >= 0 && insertIndex <= targetList.Count ? insertIndex : targetList.Count;
		targetList.Insert(idx, code);
		IsDirty = true;
		return new DeckMutationResult(true, "", targetZone, idx);
	}

	public DeckMutationResult TryRemoveCard(DeckZoneKind zone, int index)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");
		List<int> list = GetZoneList(zone);
		if ((uint)index >= (uint)list.Count)
			return new DeckMutationResult(false, "索引越界。");

		PushUndoSnapshot();
		list.RemoveAt(index);
		IsDirty = true;
		return new DeckMutationResult(true, "", zone, index);
	}

	public DeckMutationResult TryDuplicateCard(DeckZoneKind zone, int index)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");
		List<int> list = GetZoneList(zone);
		if ((uint)index >= (uint)list.Count)
			return new DeckMutationResult(false, "索引越界。");

		int code = list[index];
		return TryAddCard(code, zone, index + 1);
	}

	public DeckMutationResult TryMoveCard(DeckZoneKind fromZone, int fromIndex, DeckZoneKind requestedToZone, int toIndex = -1)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");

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
			IsDirty = true;
			return new DeckMutationResult(true, "", toZone, destIdx);
		}

		int cap = toZone switch
		{
			DeckZoneKind.Main => MaxMainCards,
			DeckZoneKind.Extra => MaxExtraCards,
			_ => MaxSideCards,
		};
		if (dst.Count >= cap)
			return new DeckMutationResult(false, $"{FormatZoneName(toZone)}已达上限（{cap} 张）。");

		PushUndoSnapshot();
		src.RemoveAt(fromIndex);
		int insertIdx = toIndex >= 0 && toIndex <= dst.Count ? toIndex : dst.Count;
		dst.Insert(insertIdx, code);
		IsDirty = true;
		return new DeckMutationResult(true, "", toZone, insertIdx);
	}

	public DeckMutationResult Sort()
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");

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
		IsDirty = true;
		return new DeckMutationResult(true, "已按 OCG 规范排序。");
	}

	public DeckMutationResult ShuffleMain(Random? rng = null)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");
		if (Main.Count <= 1)
			return new DeckMutationResult(true, "主卡组不足 2 张。");

		PushUndoSnapshot();
		Random r = rng ?? Random.Shared;
		for (int i = Main.Count - 1; i > 0; i--)
		{
			int j = r.Next(i + 1);
			(Main[i], Main[j]) = (Main[j], Main[i]);
		}
		IsDirty = true;
		return new DeckMutationResult(true, "已打乱主卡组顺序。");
	}

	public DeckMutationResult Clear()
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");
		if (Main.Count == 0 && Extra.Count == 0 && Side.Count == 0)
			return new DeckMutationResult(true, "卡组已为空。");

		PushUndoSnapshot();
		Main.Clear();
		Extra.Clear();
		Side.Clear();
		IsDirty = true;
		return new DeckMutationResult(true, "已清空卡组（可按 Ctrl+Z 撤销）。");
	}

	public DeckMutationResult TryImportFromText(string rawText)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地。");
		if (!DeckWorkspaceService.TryParseAnyDeckText(rawText, DeckName, out YdkDeckData? parsed, out DeckExtendedMetadata? meta, out string? error) || parsed is null)
			return new DeckMutationResult(false, error ?? "未识别到有效的 YDKE / Omega / .ydk 卡组内容。");

		PushUndoSnapshot();
		Main.Clear();
		Extra.Clear();
		Side.Clear();
		int skippedUnowned = 0;
		bool CanAcceptImported(int c)
		{
			if (OwnedCardLimits is null)
				return true;
			int owned = GetOwnedCopyCount(c);
			if (CountEquivalentCopies(c) < owned)
				return true;
			skippedUnowned++;
			return false;
		}
		foreach (int c in parsed.Main)
		{
			if (c <= 0 || !CanAcceptImported(c)) continue;
			if (IsExtraCard(c)) Extra.Add(c);
			else Main.Add(c);
		}
		foreach (int c in parsed.Extra)
		{
			if (c <= 0 || !CanAcceptImported(c)) continue;
			if (IsExtraCard(c)) Extra.Add(c);
			else Main.Add(c);
		}
		foreach (int c in parsed.Side)
		{
			if (c > 0 && CanAcceptImported(c)) Side.Add(c);
		}
		if (meta is not null && meta.PickupCodes.Length > 0)
			Metadata = meta;

		IsDirty = true;
		string unownedNote = skippedUnowned > 0 ? $"（已自动略过 {skippedUnowned} 张故事模式尚未持有的卡片）" : "";
		return new DeckMutationResult(true, $"已导入 主{Main.Count} / 额{Extra.Count} / 副{Side.Count} 张卡{unownedNote}（可 Ctrl+Z 撤销）。");
	}

	public bool Undo()
	{
		if (_undoStack.Count == 0)
			return false;

		_redoStack.Add(CaptureSnapshot());
		Snapshot prev = _undoStack[^1];
		_undoStack.RemoveAt(_undoStack.Count - 1);
		RestoreSnapshot(prev);
		IsDirty = true;
		return true;
	}

	public bool Redo()
	{
		if (_redoStack.Count == 0)
			return false;

		_undoStack.Add(CaptureSnapshot());
		Snapshot next = _redoStack[^1];
		_redoStack.RemoveAt(_redoStack.Count - 1);
		RestoreSnapshot(next);
		IsDirty = true;
		return true;
	}

	public YdkDeckData ToYdkDeckData() => new(DeckName, [.. Main], [.. Extra], [.. Side], []);

	public string ExportYdke() => DeckCodecs.EncodeYdke(ToYdkDeckData());

	public string ExportYdkText() => DeckWorkspaceService.SerializeExtendedYdk(ToYdkDeckData(), Metadata);

	public bool IsPickupCard(int code) =>
		code > 0 && Metadata.PickupCodes.Contains(code);

	/// <summary>
	/// 切换一张卡是否作为卡组封面展示卡（MDPro3 兼容 <c>#pickup</c>，最多 3 张；超过时自动替换最早的一张）。
	/// </summary>
	public DeckMutationResult TogglePickupCard(int code)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地再设置封面卡。");
		if (code <= 0)
			return new DeckMutationResult(false, "无效卡密。");

		var list = Metadata.PickupCodes.Where(static c => c > 0).ToList();
		int idx = list.IndexOf(code);
		string msg;
		if (idx >= 0)
		{
			list.RemoveAt(idx);
			msg = "已取消封面卡标记。";
		}
		else
		{
			if (list.Count >= 3)
				list.RemoveAt(0);
			list.Add(code);
			msg = $"已设为封面卡（{list.Count}/3，保存后写入 #pickup）。";
		}

		Metadata = Metadata with { PickupCodes = list.ToArray() };
		IsDirty = true;
		return new DeckMutationResult(true, msg);
	}

	public DeckMutationResult SetCosmetics(int caseId, int protectorId, int fieldId, int mateId)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, "只读卡组请先克隆到本地再修改外观。");

		Metadata = Metadata with
		{
			CaseId = caseId,
			ProtectorId = protectorId,
			FieldId = fieldId,
			MateId = mateId,
		};
		IsDirty = true;
		return new DeckMutationResult(true, "已更新卡组外观绑定（保存卡组将写入 #case/#protector/#field/#mate）。");
	}

	public DeckBreakdownStats ComputeBreakdown()
	{
		int mMon = 0, mSp = 0, mTr = 0;
		for (int i = 0; i < Main.Count; i++)
		{
			if (!_namedCards.TryGetCard(Main[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Trap)) mTr++;
			else if (c.HasType(CardType.Spell)) mSp++;
			else mMon++;
		}

		int eFus = 0, eSyn = 0, eXyz = 0, eLnk = 0;
		for (int i = 0; i < Extra.Count; i++)
		{
			if (!_namedCards.TryGetCard(Extra[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Link)) eLnk++;
			else if (c.HasType(CardType.Xyz)) eXyz++;
			else if (c.HasType(CardType.Synchro)) eSyn++;
			else if (c.HasType(CardType.Fusion)) eFus++;
		}

		int sMon = 0, sSp = 0, sTr = 0;
		for (int i = 0; i < Side.Count; i++)
		{
			if (!_namedCards.TryGetCard(Side[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Trap)) sTr++;
			else if (c.HasType(CardType.Spell)) sSp++;
			else sMon++;
		}

		return new DeckBreakdownStats(
			Main.Count, mMon, mSp, mTr,
			Extra.Count, eFus, eSyn, eXyz, eLnk,
			Side.Count, sMon, sSp, sTr);
	}

	public DeckValidationSummary Validate()
	{
		var opts = new DeckValidationOptions
		{
			Sizes = DeckSizeLimits.Standard,
			AllowedScope = DeckAllowedScope.Any,
			CheckContent = true,
		};
		DeckValidationResult res = DeckValidator.Validate(ToYdkDeckData(), _cardRepo, ActiveBanlist, opts);
		if (res.IsValid)
			return new DeckValidationSummary(true, res.Errors, []);

		var msgs = new List<string>(res.Errors.Count);
		foreach (DeckValidationError err in res.Errors)
		{
			string cardName = err.CardId > 0 && _namedCards.TryGetCard(err.CardId, out NamedCard? c)
				? c.Name
				: (err.CardId > 0 ? $"#{err.CardId}" : "");

			string msg = err.Kind switch
			{
				DeckErrorKind.MainCount => $"主卡组张数需为 {err.Minimum}~{err.Maximum} 张（当前 {err.Current}）",
				DeckErrorKind.ExtraCount => $"额外卡组最多 {err.Maximum} 张（当前 {err.Current}）",
				DeckErrorKind.SideCount => $"副卡组最多 {err.Maximum} 张（当前 {err.Current}）",
				DeckErrorKind.BanlistLimit => $"「{cardName}」超过禁限上限（当前 {err.Current} / 限 {err.Maximum}）",
				DeckErrorKind.CardCount => $"「{cardName}」同名卡超过上限（当前 {err.Current} / 限 {err.Maximum}）",
				DeckErrorKind.UnknownCard => $"卡库中未找到卡密 #{err.CardId}",
				DeckErrorKind.ForbiddenType => $"「{cardName}」类型不可投入卡组",
				_ => $"卡组校验错误：{err.Kind}",
			};
			if (!msgs.Contains(msg))
				msgs.Add(msg);
		}
		return new DeckValidationSummary(false, res.Errors, msgs);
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
		Main.Clear();
		Main.AddRange(s.Main);
		Extra.Clear();
		Extra.AddRange(s.Extra);
		Side.Clear();
		Side.AddRange(s.Side);
	}

	private static string FormatZoneName(DeckZoneKind z) => z switch
	{
		DeckZoneKind.Main => "主卡组",
		DeckZoneKind.Extra => "额外卡组",
		_ => "副卡组",
	};
}

/// <summary>
/// 本地可写卡组工作区服务（纯 C# 零 Godot 依赖）：
/// 管理 <c>&lt;Workspace&gt;/decks/</c> 下的本地可写 <c>.ydk</c> 卡组（含 1 级分组子目录、MDPro3 兼容扩展头、Windows 大小写安全重命名），
/// 同时只读汇总外部 BYOD 卡组与内置原创预组，提供「克隆到本地编辑」与剪贴板自动导入能力，绝不修改只读 BYOD 外部目录。
/// </summary>
public sealed class DeckWorkspaceService
{
	public const string LocalIdPrefix = "local:";
	public const string StoryIdPrefix = "story:";

	private readonly string _localDecksRoot;
	private readonly ExternalDataMount _mount;
	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _cardRepo;
	private readonly BanlistCatalog _banlists;
	private readonly string _idPrefix;
	private readonly bool _includeExternalAndBuiltInDecks;

	public DeckWorkspaceService(
		string localDecksRoot,
		ExternalDataMount mount,
		INamedCardRepository namedCards,
		ICardRepository cardRepo,
		BanlistCatalog banlists,
		string idPrefix = LocalIdPrefix,
		bool includeExternalAndBuiltInDecks = true)
	{
		_localDecksRoot = Path.GetFullPath(localDecksRoot);
		_mount = mount;
		_namedCards = namedCards;
		_cardRepo = cardRepo;
		_banlists = banlists;
		_idPrefix = string.IsNullOrWhiteSpace(idPrefix) ? LocalIdPrefix : idPrefix;
		_includeExternalAndBuiltInDecks = includeExternalAndBuiltInDecks;
	}

	public string LocalDecksRoot => _localDecksRoot;
	public string IdPrefix => _idPrefix;
	public bool IsStoryIsolated => !_includeExternalAndBuiltInDecks;

	public IReadOnlyList<DeckListItem> ListAllDecks()
	{
		var items = new List<DeckListItem>();

		// 1. 本地可写卡组（<Workspace>/decks/*.ydk 与 <Workspace>/decks/<group>/*.ydk）
		if (Directory.Exists(_localDecksRoot))
		{
			var localFiles = new List<(string FilePath, string Group)>();
			try
			{
				foreach (string f in Directory.EnumerateFiles(_localDecksRoot, "*.ydk", SearchOption.TopDirectoryOnly))
					localFiles.Add((f, ""));
				foreach (string subDir in Directory.EnumerateDirectories(_localDecksRoot))
				{
					string group = Path.GetFileName(subDir);
					if (string.IsNullOrWhiteSpace(group) || group.StartsWith('.'))
						continue;
					try
					{
						foreach (string f in Directory.EnumerateFiles(subDir, "*.ydk", SearchOption.TopDirectoryOnly))
							localFiles.Add((f, group));
					}
					catch { }
				}
			}
			catch { }

			localFiles.Sort(static (a, b) =>
			{
				DateTime ta = File.GetLastWriteTimeUtc(a.FilePath);
				DateTime tb = File.GetLastWriteTimeUtc(b.FilePath);
				int cmp = tb.CompareTo(ta);
				return cmp != 0 ? cmp : string.Compare(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase);
			});

			foreach ((string file, string group) in localFiles)
			{
				string stem = Path.GetFileNameWithoutExtension(file).Trim();
				if (string.IsNullOrWhiteSpace(stem)) continue;

				string relKey = string.IsNullOrEmpty(group) ? stem : $"{group}/{stem}";
				(int m, int e, int s, int[] pickups) = QuickInspectYdkFile(file);
				string disp = string.IsNullOrEmpty(group) ? $"★ {stem}" : $"★ [{group}] {stem}";

				items.Add(new DeckListItem(
					$"{_idPrefix}{relKey}",
					stem,
					disp,
					group,
					IsStoryIsolated ? "story" : "local",
					IsEditable: true,
					Path.GetFullPath(file),
					m, e, s,
					pickups,
					File.GetLastWriteTimeUtc(file)));
			}
		}

		// 2. 外部 BYOD 只读玩家卡组、预组与内置原创卡组（故事模式独立卡组盒时严格隔离，不混入大厅/外部卡组！）
		if (_includeExternalAndBuiltInDecks)
		{
			foreach (DeckOptionInfo opt in _mount.PlayerDecks)
			{
				int m = 0, e = 0, s = 0;
				int[] pickups = [];
				DateTime mtime = DateTime.MinValue;
				if (!string.IsNullOrWhiteSpace(opt.FilePath) && File.Exists(opt.FilePath))
				{
					(m, e, s, pickups) = QuickInspectYdkFile(opt.FilePath);
					mtime = File.GetLastWriteTimeUtc(opt.FilePath);
				}
				else if (opt.Id.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase))
				{
					YdkDeckData built = _mount.LoadDeckData(opt.Id, forBot: false);
					m = built.Main.Count;
					e = built.Extra.Count;
					s = built.Side.Count;
					pickups = PickFallbackCoverCodes(built);
				}

				string cleanName = opt.DisplayName;
				string group = opt.SourceKind switch
				{
					"builtin" => "内置原创",
					"external_user" => "外部BYOD(只读)",
					"external_ai" => "AI预组(只读)",
					_ => "其他",
				};

				items.Add(new DeckListItem(
					opt.Id,
					cleanName,
					opt.DisplayName,
					group,
					opt.SourceKind,
					IsEditable: false,
					opt.FilePath,
					m, e, s,
					pickups,
					mtime));
			}
		}

		return items;
	}

	public IReadOnlyList<DeckOptionInfo> GetLocalDeckOptions()
	{
		return ListAllDecks()
			.Where(static d => d.IsEditable)
			.Select(d => new DeckOptionInfo(d.Id, d.DisplayName, IsStoryIsolated ? "story" : "local", d.FilePath, d.Name))
			.ToArray();
	}

	public bool TryLoadDeckDataById(string? deckId, out YdkDeckData? data)
	{
		data = null;
		if (string.IsNullOrWhiteSpace(deckId))
			return false;

		if (deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
		{
			string? path = ResolveLocalDeckPath(deckId);
			if (path is not null && File.Exists(path))
			{
				data = YdkSerializer.LoadFile(path);
				return true;
			}
		}

		return false;
	}

	public DeckEditSession OpenDeck(string? deckId, string? activeBanlistId = null)
	{
		string resolvedBanlist = string.IsNullOrWhiteSpace(activeBanlistId)
			? _banlists.DefaultBanlistId
			: activeBanlistId;

		if (!string.IsNullOrWhiteSpace(deckId) && deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
		{
			string? path = ResolveLocalDeckPath(deckId);
			if (path is not null && File.Exists(path))
			{
				string rel = deckId[_idPrefix.Length..].Replace('\\', '/');
				int slash = rel.LastIndexOf('/');
				string group = slash > 0 ? rel[..slash] : "";
				string name = slash >= 0 ? rel[(slash + 1)..] : rel;
				string content = File.ReadAllText(path, Encoding.UTF8);
				(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(content, name);
				return new DeckEditSession(
					deckId, name, group, IsStoryIsolated ? "story" : "local", isEditable: true, path, resolvedBanlist,
					parsed.Main, parsed.Extra, parsed.Side, meta, _namedCards, _cardRepo, _banlists);
			}
		}

		// 查找外部 / 内置只读卡组（故事模式仅检索本角色目录）
		DeckListItem? match = !string.IsNullOrWhiteSpace(deckId)
			? ListAllDecks().FirstOrDefault(d => string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase))
			: ListAllDecks().FirstOrDefault();

		if (match is not null)
		{
			if (match.IsEditable && match.FilePath is not null && File.Exists(match.FilePath))
			{
				string content = File.ReadAllText(match.FilePath, Encoding.UTF8);
				(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(content, match.Name);
				return new DeckEditSession(
					match.Id, match.Name, match.Group, match.SourceKind, true, match.FilePath, resolvedBanlist,
					parsed.Main, parsed.Extra, parsed.Side, meta, _namedCards, _cardRepo, _banlists);
			}

			YdkDeckData ydk = _mount.LoadDeckData(match.Id, forBot: false);
			DeckExtendedMetadata metaRo = new();
			if (match.FilePath is not null && File.Exists(match.FilePath))
			{
				try { (_, metaRo) = ParseExtendedYdk(File.ReadAllText(match.FilePath, Encoding.UTF8), match.Name); }
				catch { }
			}
			return new DeckEditSession(
				match.Id, match.Name, match.Group, match.SourceKind, isEditable: false, match.FilePath, resolvedBanlist,
				ydk.Main, ydk.Extra, ydk.Side, metaRo, _namedCards, _cardRepo, _banlists);
		}

		// 兜底新建一套本地卡组
		return CreateNewDeck(IsStoryIsolated ? "故事初始卡组" : "我的卡组", "", resolvedBanlist);
	}

	/// <summary>将指定卡表（如故事模式初始预组）实体化写入本工作区可编辑 .ydk。</summary>
	public DeckEditSession MaterializeDeckFromData(string desiredName, YdkDeckData sourceData, string? activeBanlistId = null)
	{
		Directory.CreateDirectory(_localDecksRoot);
		string baseName = SanitizeDeckFileName(StripBracketPrefix(desiredName));
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = "故事卡组";
		string uniqueName = AllocateUniqueDeckName(_localDecksRoot, baseName);
		string fullPath = Path.Combine(_localDecksRoot, uniqueName + ".ydk");
		string id = $"{_idPrefix}{uniqueName}";
		int[] pickups = PickFallbackCoverCodes(sourceData);
		var meta = new DeckExtendedMetadata { PickupCodes = pickups };
		var session = new DeckEditSession(
			id, uniqueName, "", IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			activeBanlistId ?? _banlists.DefaultBanlistId,
			sourceData.Main, sourceData.Extra, sourceData.Side, meta, _namedCards, _cardRepo, _banlists);
		SaveSession(session);
		return session;
	}

	public DeckEditSession CreateNewDeck(string? desiredName, string group = "", string? activeBanlistId = null, string? clipboardImportText = null, IReadOnlyDictionary<int, int>? ownedCardLimits = null)
	{
		Directory.CreateDirectory(_localDecksRoot);
		string cleanGroup = SanitizeFolderSegment(group);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		string baseName = SanitizeDeckFileName(desiredName);
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = $"新卡组_{DateTime.Now:MMdd_HHmm}";

		string uniqueName = AllocateUniqueDeckName(targetDir, baseName);
		string fullPath = Path.Combine(targetDir, uniqueName + ".ydk");
		string relKey = string.IsNullOrEmpty(cleanGroup) ? uniqueName : $"{cleanGroup}/{uniqueName}";
		string id = $"{_idPrefix}{relKey}";

		IReadOnlyList<int> main = [];
		IReadOnlyList<int> extra = [];
		IReadOnlyList<int> side = [];
		DeckExtendedMetadata meta = new();

		var session = new DeckEditSession(
			id, uniqueName, cleanGroup, IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			activeBanlistId ?? _banlists.DefaultBanlistId,
			main, extra, side, meta, _namedCards, _cardRepo, _banlists)
		{
			OwnedCardLimits = ownedCardLimits,
		};

		if (!string.IsNullOrWhiteSpace(clipboardImportText))
			session.TryImportFromText(clipboardImportText);

		SaveSession(session);
		return session;
	}

	public DeckEditSession CloneToLocal(DeckEditSession source, string? customName = null, string group = "")
	{
		string rawBase = !string.IsNullOrWhiteSpace(customName)
			? customName
			: StripBracketPrefix(source.DeckName);
		string baseName = SanitizeDeckFileName(rawBase);
		if (string.IsNullOrWhiteSpace(baseName))
			baseName = "本地卡组";

		Directory.CreateDirectory(_localDecksRoot);
		string cleanGroup = SanitizeFolderSegment(group);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		string uniqueName = AllocateUniqueDeckName(targetDir, baseName);
		string fullPath = Path.Combine(targetDir, uniqueName + ".ydk");
		string relKey = string.IsNullOrEmpty(cleanGroup) ? uniqueName : $"{cleanGroup}/{uniqueName}";
		string id = $"{_idPrefix}{relKey}";

		var cloned = new DeckEditSession(
			id, uniqueName, cleanGroup, IsStoryIsolated ? "story" : "local", isEditable: true, fullPath,
			source.ActiveBanlistId,
			source.Main, source.Extra, source.Side, source.Metadata,
			_namedCards, _cardRepo, _banlists);

		SaveSession(cloned);
		return cloned;
	}

	public (bool Success, string Message) SaveSession(DeckEditSession session, string? renameTo = null, string? moveToGroup = null)
	{
		if (!session.IsEditable)
			return (false, "当前卡组为只读，请先克隆到本地再保存。");

		string targetName = renameTo is not null ? SanitizeDeckFileName(renameTo) : SanitizeDeckFileName(session.DeckName);
		if (string.IsNullOrWhiteSpace(targetName))
			return (false, "卡组名称不能为空或包含非法路径字符。");

		string targetGroup = moveToGroup is not null ? SanitizeFolderSegment(moveToGroup) : SanitizeFolderSegment(session.Group);
		string targetDir = string.IsNullOrEmpty(targetGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, targetGroup);
		Directory.CreateDirectory(targetDir);

		string destPath = Path.GetFullPath(Path.Combine(targetDir, targetName + ".ydk"));
		string? oldPath = !string.IsNullOrWhiteSpace(session.FilePath) ? Path.GetFullPath(session.FilePath) : null;

		try
		{
			if (oldPath is not null && File.Exists(oldPath) && !string.Equals(oldPath, destPath, StringComparison.Ordinal))
			{
				// Windows 大小写仅变化重命名安全处理（两步临时文件搬迁，避免自覆盖或失败）
				if (string.Equals(oldPath, destPath, StringComparison.OrdinalIgnoreCase))
				{
					string tempPath = oldPath + $".rename_{Guid.NewGuid():N}.tmp";
					File.Move(oldPath, tempPath);
					File.Move(tempPath, destPath);
				}
				else
				{
					if (File.Exists(destPath))
						return (false, $"已存在同名卡组「{targetName}」，请更换名称。");
					File.Move(oldPath, destPath);
				}
			}

			string text = SerializeExtendedYdk(session.ToYdkDeckData(), session.Metadata);
			string writeTmp = destPath + ".saving.tmp";
			File.WriteAllText(writeTmp, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			File.Move(writeTmp, destPath, overwrite: true);

			string relKey = string.IsNullOrEmpty(targetGroup) ? targetName : $"{targetGroup}/{targetName}";
			session.DeckId = $"{_idPrefix}{relKey}";
			session.DeckName = targetName;
			session.Group = targetGroup;
			session.FilePath = destPath;
			session.IsDirty = false;
			return (true, $"已保存卡组「{targetName}」");
		}
		catch (Exception ex)
		{
			return (false, $"保存失败：{ex.Message}");
		}
	}

	public (bool Success, string Message) DeleteLocalDeck(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId) || !deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
			return (false, "只能删除本地可写卡组（不会删除外部 BYOD 原文件）。");

		string? path = ResolveLocalDeckPath(deckId);
		if (path is null || !File.Exists(path))
			return (false, "未找到目标卡组文件。");

		try
		{
			File.Delete(path);
			return (true, "已删除本地卡组。");
		}
		catch (Exception ex)
		{
			return (false, $"删除失败：{ex.Message}");
		}
	}

	public (DeckEditSession? Cloned, string Message) DuplicateLocalDeck(string deckId, string? activeBanlistId = null)
	{
		DeckEditSession src = OpenDeck(deckId, activeBanlistId);
		DeckEditSession dup = CloneToLocal(src, $"{StripBracketPrefix(src.DeckName)} - 副本", src.IsEditable ? src.Group : "");
		return (dup, $"已复制为「{dup.DeckName}」");
	}

	public IReadOnlyList<string> ListLocalGroups()
	{
		if (!Directory.Exists(_localDecksRoot))
			return [];
		try
		{
			return Directory.EnumerateDirectories(_localDecksRoot)
				.Select(static d => Path.GetFileName(d))
				.Where(static name => !string.IsNullOrWhiteSpace(name) && !name.StartsWith('.'))
				.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}
		catch
		{
			return [];
		}
	}

	/// <summary>
	/// 轻量加载指定卡组的卡密与统计摘要，供卡组管理器右侧实时 2D 缩略预览窗使用（不触发磁盘写或会话变更）。
	/// </summary>
	public DeckPreviewData? QuickLoadDeckPreview(string? deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;

		DeckEditSession temp = OpenDeck(deckId);
		int[] pickups = temp.Metadata.PickupCodes.Length > 0
			? temp.Metadata.PickupCodes
			: temp.Extra.Take(3).Concat(temp.Main).Distinct().Take(3).ToArray();
		string disp = temp.IsEditable
			? (string.IsNullOrEmpty(temp.Group) ? $"★ {temp.DeckName}" : $"★ [{temp.Group}] {temp.DeckName}")
			: temp.DeckName;

		return new DeckPreviewData(
			temp.DeckId,
			temp.DeckName,
			disp,
			temp.Group,
			temp.SourceKind,
			temp.IsEditable,
			temp.Main.ToArray(),
			temp.Extra.ToArray(),
			temp.Side.ToArray(),
			pickups,
			temp.ComputeBreakdown());
	}

	public (int DeletedCount, int FailedCount, string Message) BatchDeleteLocalDecks(IEnumerable<string> deckIds)
	{
		int deleted = 0, failed = 0;
		foreach (string id in deckIds.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			(bool ok, _) = DeleteLocalDeck(id);
			if (ok) deleted++;
			else failed++;
		}
		string msg = failed == 0
			? $"已批量删除 {deleted} 套本地卡组。"
			: $"已删除 {deleted} 套本地卡组（跳过 {failed} 套只读/无效项）。";
		return (deleted, failed, msg);
	}

	public (int MovedCount, int FailedCount, string Message) BatchMoveLocalDecksToGroup(IEnumerable<string> deckIds, string? targetGroup)
	{
		string cleanGroup = SanitizeFolderSegment(targetGroup);
		string targetDir = string.IsNullOrEmpty(cleanGroup) ? _localDecksRoot : Path.Combine(_localDecksRoot, cleanGroup);
		Directory.CreateDirectory(targetDir);

		int moved = 0, failed = 0;
		foreach (string id in deckIds.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			string? srcPath = ResolveLocalDeckPath(id);
			if (srcPath is null || !File.Exists(srcPath))
			{
				failed++;
				continue;
			}

			try
			{
				string stem = Path.GetFileNameWithoutExtension(srcPath);
				string destPath = Path.GetFullPath(Path.Combine(targetDir, stem + ".ydk"));
				if (string.Equals(Path.GetFullPath(srcPath), destPath, StringComparison.OrdinalIgnoreCase))
				{
					moved++;
					continue;
				}
				if (File.Exists(destPath))
				{
					string unique = AllocateUniqueDeckName(targetDir, stem);
					destPath = Path.Combine(targetDir, unique + ".ydk");
				}
				File.Move(srcPath, destPath);
				moved++;
			}
			catch
			{
				failed++;
			}
		}

		string groupLabel = string.IsNullOrEmpty(cleanGroup) ? "未分组根目录" : $"分组「{cleanGroup}」";
		string msg = failed == 0
			? $"已移动 {moved} 套卡组到{groupLabel}。"
			: $"已移动 {moved} 套到{groupLabel}（跳过 {failed} 套只读/失败项）。";
		return (moved, failed, msg);
	}

	public string? ResolveLocalDeckPath(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId) || !deckId.StartsWith(_idPrefix, StringComparison.OrdinalIgnoreCase))
			return null;

		string rel = deckId[_idPrefix.Length..].Replace('\\', '/').Trim('/');
		if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..", StringComparison.Ordinal))
			return null;

		string candidate = Path.GetFullPath(Path.Combine(_localDecksRoot, rel.Replace('/', Path.DirectorySeparatorChar) + ".ydk"));
		string rootWithSep = _localDecksRoot.EndsWith(Path.DirectorySeparatorChar)
			? _localDecksRoot
			: _localDecksRoot + Path.DirectorySeparatorChar;
		if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
			return null;

		return candidate;
	}

	public static (YdkDeckData Deck, DeckExtendedMetadata Metadata) ParseExtendedYdk(string content, string name = "")
	{
		YdkDeckData core = YdkSerializer.Parse(content ?? "", name);
		var pickups = new List<int>(3);
		int caseId = 0, protectorId = 0, fieldId = 0, graveId = 0, standId = 0, mateId = 0;

		string activeMetaSection = "";
		using StringReader reader = new(content ?? "");
		while (reader.ReadLine() is { } rawLine)
		{
			string line = rawLine.Trim();
			if (line.Length == 0) continue;
			if (line.Equals("#pickup", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "pickup"; continue; }
			if (line.Equals("#case", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "case"; continue; }
			if (line.Equals("#protector", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "protector"; continue; }
			if (line.Equals("#field", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "field"; continue; }
			if (line.Equals("#grave", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "grave"; continue; }
			if (line.Equals("#stand", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "stand"; continue; }
			if (line.Equals("#mate", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "mate"; continue; }
			if (line.Equals("#main", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("#extra", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("!side", StringComparison.OrdinalIgnoreCase))
			{
				activeMetaSection = "";
				continue;
			}

			if (activeMetaSection.Length > 0 && line.StartsWith('#') && !line.StartsWith("##", StringComparison.Ordinal))
			{
				if (int.TryParse(line[1..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) && val > 0)
				{
					switch (activeMetaSection)
					{
						case "pickup" when pickups.Count < 3: pickups.Add(val); break;
						case "case": caseId = val; break;
						case "protector": protectorId = val; break;
						case "field": fieldId = val; break;
						case "grave": graveId = val; break;
						case "stand": standId = val; break;
						case "mate": mateId = val; break;
					}
				}
			}
		}

		var meta = new DeckExtendedMetadata
		{
			PickupCodes = pickups.ToArray(),
			CaseId = caseId,
			ProtectorId = protectorId,
			FieldId = fieldId,
			GraveId = graveId,
			StandId = standId,
			MateId = mateId,
		};
		return (core, meta);
	}

	public static string SerializeExtendedYdk(YdkDeckData data, DeckExtendedMetadata? metadata = null)
	{
		var sb = new StringBuilder(512);
		sb.AppendLine("#created by EgoPro");
		sb.AppendLine("#main");
		for (int i = 0; i < data.Main.Count; i++)
			sb.AppendLine(data.Main[i].ToString(CultureInfo.InvariantCulture));
		sb.AppendLine("#extra");
		for (int i = 0; i < data.Extra.Count; i++)
			sb.AppendLine(data.Extra[i].ToString(CultureInfo.InvariantCulture));
		sb.AppendLine("!side");
		for (int i = 0; i < data.Side.Count; i++)
			sb.AppendLine(data.Side[i].ToString(CultureInfo.InvariantCulture));

		if (metadata is not null)
		{
			if (metadata.PickupCodes.Length > 0)
			{
				sb.AppendLine("#pickup");
				foreach (int p in metadata.PickupCodes.Take(3))
					if (p > 0) sb.Append('#').AppendLine(p.ToString(CultureInfo.InvariantCulture));
			}
			if (metadata.CaseId > 0) sb.AppendLine("#case").Append('#').AppendLine(metadata.CaseId.ToString(CultureInfo.InvariantCulture));
			if (metadata.ProtectorId > 0) sb.AppendLine("#protector").Append('#').AppendLine(metadata.ProtectorId.ToString(CultureInfo.InvariantCulture));
			if (metadata.FieldId > 0) sb.AppendLine("#field").Append('#').AppendLine(metadata.FieldId.ToString(CultureInfo.InvariantCulture));
			if (metadata.GraveId > 0) sb.AppendLine("#grave").Append('#').AppendLine(metadata.GraveId.ToString(CultureInfo.InvariantCulture));
			if (metadata.StandId > 0) sb.AppendLine("#stand").Append('#').AppendLine(metadata.StandId.ToString(CultureInfo.InvariantCulture));
			if (metadata.MateId > 0) sb.AppendLine("#mate").Append('#').AppendLine(metadata.MateId.ToString(CultureInfo.InvariantCulture));
		}

		return sb.ToString();
	}

	public static bool TryParseAnyDeckText(
		string? rawText,
		string name,
		out YdkDeckData? deck,
		out DeckExtendedMetadata? metadata,
		out string? error)
	{
		deck = null;
		metadata = null;
		error = null;

		if (string.IsNullOrWhiteSpace(rawText))
		{
			error = "输入内容为空。";
			return false;
		}

		string trimmed = rawText.Trim();

		// 1. 尝试提取 ydke:// 链接（支持整段含前后杂文）
		int ydkeIdx = trimmed.IndexOf(DeckCodecs.YdkePrefix, StringComparison.OrdinalIgnoreCase);
		if (ydkeIdx >= 0)
		{
			string candidate = trimmed[ydkeIdx..].Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)[0];
			if (DeckCodecs.TryDecodeYdke(candidate, out YdkDeckData? decoded, out string? ydkeErr, name) && decoded is not null)
			{
				deck = decoded;
				metadata = new DeckExtendedMetadata();
				return true;
			}
			error = ydkeErr ?? "YDKE 代码格式无效。";
			return false;
		}

		// 2. 尝试标准 .ydk 文本（含 #main / #extra / !side 或纯卡密行）
		if (trimmed.Contains("#main", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains("#extra", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains("!side", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains('\n'))
		{
			(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(trimmed, name);
			if (parsed.Main.Count + parsed.Extra.Count + parsed.Side.Count > 0)
			{
				deck = parsed;
				metadata = meta;
				return true;
			}
		}

		// 3. 尝试 Omega 分享码
		if (DeckCodecs.TryDecodeOmega(trimmed, cardRepository: null, out YdkDeckData? omegaDeck, out _, name) && omegaDeck is not null &&
			omegaDeck.Main.Count + omegaDeck.Extra.Count + omegaDeck.Side.Count > 0)
		{
			deck = omegaDeck;
			metadata = new DeckExtendedMetadata();
			return true;
		}

		error = "无法解析输入内容：请粘贴 ydke:// 链接、Omega 分享码或 .ydk 文本。";
		return false;
	}

	private static (int Main, int Extra, int Side, int[] Pickups) QuickInspectYdkFile(string path)
	{
		try
		{
			string content = File.ReadAllText(path, Encoding.UTF8);
			(YdkDeckData ydk, DeckExtendedMetadata meta) = ParseExtendedYdk(content);
			int[] pickups = meta.PickupCodes.Length > 0 ? meta.PickupCodes : PickFallbackCoverCodes(ydk);
			return (ydk.Main.Count, ydk.Extra.Count, ydk.Side.Count, pickups);
		}
		catch
		{
			return (0, 0, 0, []);
		}
	}

	public static (int Main, int Extra, int Side, int[] Pickups) QuickInspectDeckOption(DeckOptionInfo opt, ExternalDataMount mount, bool forBot)
	{
		if (!string.IsNullOrWhiteSpace(opt.FilePath) && File.Exists(opt.FilePath))
			return QuickInspectYdkFile(opt.FilePath);

		try
		{
			YdkDeckData deck = mount.LoadDeckData(opt.Id, forBot);
			return (deck.Main.Count, deck.Extra.Count, deck.Side.Count, PickFallbackCoverCodes(deck));
		}
		catch
		{
			return (0, 0, 0, []);
		}
	}

	private static int[] PickFallbackCoverCodes(YdkDeckData ydk)
	{
		var picked = new List<int>(3);
		// Prefer Extra Deck boss monsters first, then Main Deck ace cards
		for (int i = 0; i < ydk.Extra.Count && picked.Count < 3; i++)
		{
			int c = ydk.Extra[i];
			if (c > 0 && !picked.Contains(c))
				picked.Add(c);
		}
		for (int i = 0; i < ydk.Main.Count && picked.Count < 3; i++)
		{
			int c = ydk.Main[i];
			if (c > 0 && !picked.Contains(c))
				picked.Add(c);
		}
		return [.. picked];
	}

	private static string AllocateUniqueDeckName(string dir, string baseName)
	{
		if (!File.Exists(Path.Combine(dir, baseName + ".ydk")))
			return baseName;
		for (int i = 2; i < 1000; i++)
		{
			string candidate = $"{baseName}_{i}";
			if (!File.Exists(Path.Combine(dir, candidate + ".ydk")))
				return candidate;
		}
		return $"{baseName}_{Guid.NewGuid().ToString("N")[..6]}";
	}

	public static string SanitizeDeckFileName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			return "";
		char[] invalid = Path.GetInvalidFileNameChars();
		var sb = new StringBuilder(name.Length);
		foreach (char ch in name.Trim())
		{
			if (ch is '/' or '\\' || Array.IndexOf(invalid, ch) >= 0)
				continue;
			sb.Append(ch);
		}
		string cleaned = sb.ToString().Trim().TrimEnd('.');
		return cleaned.Length > 64 ? cleaned[..64].Trim() : cleaned;
	}

	public static string SanitizeFolderSegment(string? group)
	{
		if (string.IsNullOrWhiteSpace(group))
			return "";
		string cleaned = SanitizeDeckFileName(group);
		if (cleaned is "." or "..")
			return "";
		return cleaned;
	}

	private static string StripBracketPrefix(string name)
	{
		string s = (name ?? "").Trim();
		if (s.StartsWith("★ ", StringComparison.Ordinal)) s = s[2..].Trim();
		if (s.StartsWith('[') && s.IndexOf(']') is int end && end > 0 && end < s.Length - 1)
			s = s[(end + 1)..].Trim();
		return s;
	}
}
