using EgoPro.Backend;
using EgoPro.GodotBridge.UI;

public partial class BackendBridge
{
	// 单人试手会释放来源场景，暂存无节点引用的编辑会话。只交给同项目、同存档的下一次返回。
	private sealed record PracticeDraft(
		DuelBackendService Owner, string CharacterId, int Slot, bool FromWorld, DeckEditorState Editor);
	private PracticeDraft? _practiceDraft;

	internal void ParkDeckEditor(DeckEditorState editor, bool fromWorld)
	{
		if (_service is not { } svc || editor.Session is null || editor.IsChangeSideMode)
			return;
		_practiceDraft = new(svc, svc.WorldSaves.ActiveCharacterId, svc.WorldSaves.ActiveSlotId, fromWorld, editor);
	}

	internal DeckEditorState? TakeDeckEditor(bool fromWorld)
	{
		PracticeDraft? draft = _practiceDraft;
		_practiceDraft = null;
		if (draft is null || _service is not { } svc || !ReferenceEquals(draft.Owner, svc) ||
			draft.FromWorld != fromWorld || draft.CharacterId != svc.WorldSaves.ActiveCharacterId ||
			draft.Slot != svc.WorldSaves.ActiveSlotId ||
			draft.Editor.IsStoryOwnedPoolMode != (fromWorld && svc.IsStoryModeOwnedCardPoolActive))
			return null;
		return draft.Editor;
	}

	public bool has_unsaved_editor_draft() => _practiceDraft?.Editor.Session?.IsDirty == true;

	public void clear_deck_editor_draft() => _practiceDraft = null;
}
