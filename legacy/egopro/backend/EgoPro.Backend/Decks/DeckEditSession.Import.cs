using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
	public DeckMutationResult TryImportFromText(string rawText)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.clone_first"));
		if (!DeckWorkspaceService.TryParseAnyDeckText(rawText, DeckName, out YdkDeckData? parsed, out DeckExtendedMetadata? meta, out string? error, Content) || parsed is null)
			return new DeckMutationResult(false, error ?? Content.UiText("deck.workspace.import.invalid"));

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
		if (meta is { HasAppearance: true })
			Metadata = meta;

		string unownedNote = skippedUnowned > 0 ? Content.FormatText("deck.workspace.import.skipped", ("count", skippedUnowned)) : "";
		return new DeckMutationResult(true, Content.FormatText("deck.workspace.import.success", ("main", Main.Count), ("extra", Extra.Count), ("side", Side.Count), ("note", unownedNote)));
	}

	public YdkDeckData ToYdkDeckData() => new(DeckName, [.. Main], [.. Extra], [.. Side], []);

	public string ExportYdke() => DeckCodecs.EncodeYdke(ToYdkDeckData());

	public string ExportYdkText() => DeckWorkspaceService.SerializeExtendedYdk(ToYdkDeckData(), Metadata);
}
