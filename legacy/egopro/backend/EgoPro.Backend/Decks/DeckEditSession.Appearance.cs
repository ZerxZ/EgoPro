namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
	public bool IsPickupCard(int code) =>
		code > 0 && Metadata.PickupCodes.Contains(code);

	/// <summary>
	/// 切换一张卡是否作为卡组封面展示卡（MDPro3 兼容 <c>#pickup</c>，最多 3 张；超过时自动替换最早的一张）。
	/// </summary>
	public DeckMutationResult TogglePickupCard(int code)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.cover.clone_first"));
		if (code <= 0)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.edit.invalid_card"));

		var list = Metadata.PickupCodes.Where(static c => c > 0).ToList();
		int idx = list.IndexOf(code);
		string msg;
		if (idx >= 0)
		{
			list.RemoveAt(idx);
			msg = Content.UiText("deck.workspace.cover.removed");
		}
		else
		{
			if (list.Count >= 3)
				list.RemoveAt(0);
			list.Add(code);
			msg = Content.FormatText("deck.workspace.cover.added", ("count", list.Count));
		}

		PushUndoSnapshot();
		Metadata = Metadata with { PickupCodes = list.ToArray() };
		return new DeckMutationResult(true, msg);
	}

	public DeckMutationResult SetCosmetics(int caseId, int protectorId, int fieldId, int mateId)
	{
		if (!IsEditable)
			return new DeckMutationResult(false, Content.UiText("deck.workspace.appearance.clone_first"));

		PushUndoSnapshot();
		Metadata = Metadata with
		{
			CaseId = caseId,
			ProtectorId = protectorId,
			FieldId = fieldId,
			MateId = mateId,
		};
		return new DeckMutationResult(true, Content.UiText("deck.workspace.appearance.updated"));
	}
}
