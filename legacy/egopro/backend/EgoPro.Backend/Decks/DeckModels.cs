using YGOProSharp.Core;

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

	internal bool SameAppearanceAs(DeckExtendedMetadata other) =>
		CaseId == other.CaseId && ProtectorId == other.ProtectorId && FieldId == other.FieldId &&
		GraveId == other.GraveId && StandId == other.StandId && MateId == other.MateId &&
		PickupCodes.AsSpan().SequenceEqual(other.PickupCodes);

	internal bool HasAppearance => PickupCodes.Length > 0 || CaseId > 0 || ProtectorId > 0 ||
		FieldId > 0 || GraveId > 0 || StandId > 0 || MateId > 0;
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
