namespace EgoPro.GodotBridge.UI;

/// <summary>决斗询问的编辑状态。鼠标、触摸、手柄和数字键共用同一套选取与撤回操作。</summary>
internal static class DuelModalSelection
{
	public static bool CanConfirmMulti(DuelHudState s) => s.ModalCounterActive
		? s.ModalMulti && s.ModalCounterRequired > 0 && s.ModalSelectedOrder.Count == s.ModalCounterRequired
		: s.ModalSortActive
		? s.ModalChoices.Count > 0 && s.ModalSelectedOrder.Count == s.ModalChoices.Count
		: s.ModalMulti && DuelHudPrompts.IsCurrentSumSelectionValid(s);

	public static bool AtLimit(DuelHudState s) => s.ModalMulti && (s.ModalCounterActive
		? s.ModalSelectedOrder.Count >= s.ModalCounterRequired
		: s.ModalSelected.Count >= (s.ModalSortActive ? s.ModalChoices.Count : s.ModalMaxSel));

	public static int[] Response(DuelHudState s) => s.ModalCounterActive
		? s.ModalChoices.Select(c => s.CounterPreview.GetValueOrDefault(c.ActionIndex)).ToArray()
		: s.ModalSelectedOrder.ToArray();

	// 调用方只传入当前候选中的真实动作 ID，禁止按显示位置提交。
	public static bool Toggle(DuelHudState s, int actionIndex)
	{
		if (!s.ModalMulti) return false;
		if (s.ModalCounterActive)
		{
			int n = s.CounterPreview.GetValueOrDefault(actionIndex);
			if (AtLimit(s) || !s.ModalChoices.Exists(c => c.ActionIndex == actionIndex && c.MaxCounters > n)) return false;
			s.CounterPreview[actionIndex] = n + 1;
			s.ModalSelectedOrder.Add(actionIndex);
			return true;
		}
		if (s.ModalSelected.Remove(actionIndex))
			s.ModalSelectedOrder.Remove(actionIndex);
		else
		{
			if (AtLimit(s) || !DuelHudPrompts.CanCardJoinLegalSum(s, actionIndex))
				return false;
			s.ModalSelected.Add(actionIndex);
			s.ModalSelectedOrder.Add(actionIndex);
		}
		s.InvalidateSelectSumCache();
		return true;
	}

	public static bool Undo(DuelHudState s)
	{
		if (s.ModalSelectedOrder.Count == 0) return false;
		int item = s.ModalSelectedOrder[^1];
		if (!s.ModalCounterActive) return Toggle(s, item);
		s.ModalSelectedOrder.RemoveAt(s.ModalSelectedOrder.Count - 1);
		if (--s.CounterPreview[item] == 0) s.CounterPreview.Remove(item);
		return true;
	}

	public static void FillCounters(DuelHudState s)
	{
		if (!s.ModalCounterActive || !s.ModalMulti) return;
		foreach (var card in s.ModalChoices)
		{
			int n = s.CounterPreview.GetValueOrDefault(card.ActionIndex);
			int add = Math.Min(card.MaxCounters - n, s.ModalCounterRequired - s.ModalSelectedOrder.Count);
			if (add <= 0) continue;
			s.CounterPreview[card.ActionIndex] = n + add;
			for (int i = 0; i < add; i++) s.ModalSelectedOrder.Add(card.ActionIndex);
		}
	}

	public static void Clear(DuelHudState s)
	{
		s.ModalSelected.Clear();
		s.ModalSelectedOrder.Clear();
		s.ModalSinglePickedIdx = -1;
		s.CounterPreview.Clear();
		s.InvalidateSelectSumCache();
	}

	public static void PreviewSingle(DuelHudState s, int position)
	{
		s.ModalSinglePickedIdx = s.ModalChoices[position].ActionIndex;
		if (!s.ModalCounterActive) return;

		// 兼容仅提供起点选择的旧单选询问。
		s.CounterPreview.Clear();
		int remaining = s.ModalCounterRequired;
		for (int offset = 0; offset < s.ModalChoices.Count && remaining > 0; offset++)
		{
			var card = s.ModalChoices[(position + offset) % s.ModalChoices.Count];
			int take = Math.Clamp(card.MaxCounters, 0, remaining);
			if (take == 0) continue;
			s.CounterPreview[card.ActionIndex] = take;
			remaining -= take;
		}
	}
}
