using EgoGui.Core;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

public partial class DeckEditorEgoUiHost
{
	private bool _touchDragCaptured;
	private bool _padRemovePressed;
	private bool _padInspectPressed;

	public override void _Input(InputEvent input)
	{
		if (!Engine.IsEditorHint() && IsVisibleInTree() && !IsInputBlockedByHigherHost())
		{
			switch (input)
			{
				case InputEventScreenTouch:
					if (!IsTouchActive) _touchDragCaptured = false;
					break;
				case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
					_state.ShiftRightClick = button.ShiftPressed;
					_state.SuppressRightClick = _state.Drag.HasCandidate;
					if (_state.SuppressRightClick) _state.Drag.Cancel();
					break;
				case InputEventJoypadButton { Pressed: true } pad when !_state.HasAnyModalOpen:
					_padRemovePressed |= pad.ButtonIndex == JoyButton.X;
					_padInspectPressed |= pad.ButtonIndex == JoyButton.Y;
					break;
			}
		}
		base._Input(input);
	}

	public override void _Notification(int what)
	{
		base._Notification(what);
		if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut ||
			what == NotificationResized || (what == NotificationVisibilityChanged && !IsVisibleInTree()))
		{
			_state?.Drag.Cancel();
			if (what == NotificationResized || what == NotificationVisibilityChanged)
				_state?.FlipAnimator.Reset();
			_padRemovePressed = _padInspectPressed = false;
			_touchDragCaptured = false;
			ClearPendingPointerInput();
		}
	}

	protected override bool CaptureTouchDrag(Vector2 offset)
	{
		if (_state.CompactLayout || !_state.Drag.HasCandidate || _state.HasAnyModalOpen) return false;
		// 拇指斜向起滑优先浏览。明确横拖出卡池后允许改方向，牌组区可直接上下换区。
		const float horizontalBias = 1.25f;
		if (!_touchDragCaptured && _state.Drag.SourceKind == DeckDragSourceKind.Catalog &&
			MathF.Abs(offset.Y) * horizontalBias >= MathF.Abs(offset.X))
		{
			_state.Drag.Cancel();
			return false;
		}
		_touchDragCaptured = true;
		return _touchDragCaptured;
	}

	private void HandleGamepadNavigation()
	{
		bool remove = _padRemovePressed, inspect = _padInspectPressed;
		_padRemovePressed = _padInspectPressed = false;
		if (HasAnyNativeLineEditFocus() || _state.Drag.HasCandidate) return;

		// EgoGui 把键盘和手柄方向都归一到 NavDir，每个事件只能移动一次。
		switch (NavDirThisFrame)
		{
			case EgoNavDir.Left: MoveFocusCursor(-1, false); return;
			case EgoNavDir.Right: MoveFocusCursor(1, false); return;
			case EgoNavDir.Up: MoveFocusCursor(-1, true); return;
			case EgoNavDir.Down: MoveFocusCursor(1, true); return;
		}

		if (ActiveInputModality != EgoInputModality.Gamepad) return;
		if (NavAcceptThisFrame) ActivateFocusedCard();
		else if (remove) RemoveOrSwapFocusedCard();
		else if (inspect && _state.InspectedCardCode > 0)
		{
			_state.CardExpandDescScroll.ResetScroll();
			_state.CardExpandOpen = true;
		}
		else if (!_state.IsChangeSideMode && NavPageDeltaThisFrame != 0)
		{
			_state.RelatedModeActive = false;
			_state.CatalogTab = (_state.CatalogTab + 3 + NavPageDeltaThisFrame) % 3;
			_state.CatalogScroll.ResetScroll();
			if (_state.CatalogTab is 0 or 1) ExecuteSearch(true);
		}
	}

	private IReadOnlyList<int> GetZoneCardsForFocus(int zone)
	{
		if (zone is < 0 or > 2) return [];
		DeckZoneKind kind = (DeckZoneKind)zone;
		return _state.IsChangeSideMode
			? _state.SideSession?.GetZoneList(kind) ?? []
			: _state.Session?.GetZoneList(kind) ?? [];
	}

	private void FocusCard(int zone, int index)
	{
		IReadOnlyList<int> cards = GetZoneCardsForFocus(zone);
		if (cards.Count == 0)
		{
			_state.FocusZone = _state.FocusIndex = -1;
			return;
		}
		_state.FocusZone = zone;
		_state.RevealFocus = _state.CompactLayout;
		if (_state.CompactLayout) _state.MobileActiveTab = 0;
		_state.FocusIndex = Math.Clamp(index, 0, cards.Count - 1);
		_state.InspectCard(cards[_state.FocusIndex]);
		QueueRedraw();
	}

	private void MoveFocusCursor(int direction, bool vertical)
	{
		int zone = _state.FocusZone;
		int index = _state.FocusIndex;
		int count = GetZoneCardsForFocus(zone).Count;
		int column = 0;
		if (count > 0 && index >= 0)
		{
			int cols = _state.ZoneColumns[zone];
			column = index % cols;
			int next = index + direction * (vertical ? cols : 1);
			if (next >= 0 && next < count)
			{
				FocusCard(zone, next);
				return;
			}
			if (vertical && direction > 0 && (index / cols + 1) * cols < count)
			{
				FocusCard(zone, count - 1);
				return;
			}
		}
		else
		{
			zone = -1;
			direction = 1;
		}
		for (zone += direction; zone is >= 0 and <= 2; zone += direction)
		{
			count = GetZoneCardsForFocus(zone).Count;
			if (count == 0) continue;
			int cols = _state.ZoneColumns[zone];
			int row = direction < 0 ? (count - 1) / cols : 0;
			FocusCard(zone, vertical ? row * cols + Math.Min(column, cols - 1) : direction < 0 ? count - 1 : 0);
			return;
		}
	}

	private void ActivateFocusedCard() => EditFocusedCard(duplicate: true);
	private void RemoveOrSwapFocusedCard() => EditFocusedCard(duplicate: false);

	private void EditFocusedCard(bool duplicate)
	{
		int zone = _state.FocusZone, index = _state.FocusIndex;
		if ((uint)index >= (uint)GetZoneCardsForFocus(zone).Count) return;
		if (_state.IsChangeSideMode)
		{
			QuickSwapSideCardImpl((DeckZoneKind)zone, index);
			return;
		}
		if (_state.Session is not { } session) return;
		DeckMutationResult result = duplicate
			? session.TryDuplicateCard((DeckZoneKind)zone, index)
			: session.TryRemoveCard((DeckZoneKind)zone, index);
		if (!result.Success) { _state.ShowToast(result.Message, isError: true); return; }
		RefreshSessionMetrics();
		FocusCard((int)result.AffectedZone, result.AffectedIndex);
		EmitSfx(duplicate ? "carddrop" : "cardpick");
	}

	private static DeckZoneKind? DeckZone(DeckDragSourceKind kind) => kind switch
	{
		DeckDragSourceKind.Main => DeckZoneKind.Main,
		DeckDragSourceKind.Extra => DeckZoneKind.Extra,
		DeckDragSourceKind.Side => DeckZoneKind.Side,
		_ => null,
	};

	private void HandleDragAndDrop()
	{
		if (_state.Drag.Update(this) is not { } drop) return;
		DeckZoneKind? source = DeckZone(drop.SourceKind);
		DeckZoneKind? target = DeckZone(drop.TargetKind);
		DeckMutationResult? result;
		if (source is { } from)
		{
			IReadOnlyList<int> cards = GetZoneCardsForFocus((int)from);
			if ((uint)drop.SourceIndex >= (uint)cards.Count || cards[drop.SourceIndex] != drop.CardCode) return;
			if (target is { } to)
			{
				// 同区空白处松开回到原位。只有明确指向另一张卡才改变同区顺序。
				if (from == to && (drop.InsertIndex < 0 || drop.InsertIndex == drop.SourceIndex)) return;
				result = _state.IsChangeSideMode
					? _state.SideSession?.TryMoveCard(from, drop.SourceIndex, to, drop.InsertIndex)
					: _state.Session?.TryMoveCard(from, drop.SourceIndex, to, drop.InsertIndex);
			}
			else
			{
				if (_state.IsChangeSideMode || drop.TargetKind != DeckDragSourceKind.Catalog) return;
				result = _state.Session?.TryRemoveCard(from, drop.SourceIndex);
			}
		}
		else
		{
			if (_state.IsChangeSideMode || target is null || drop.SourceKind != DeckDragSourceKind.Catalog) return;
			result = _state.Session?.TryAddCard(drop.CardCode, target.Value, drop.InsertIndex);
		}
		if (result is null) return;
		if (!result.Success) { _state.ShowToast(result.Message, isError: true); return; }
		RefreshSessionMetrics();
		_state.RecordCardHistory(drop.CardCode);
		FocusCard((int)result.AffectedZone, result.AffectedIndex);
		EmitSfx(target is null ? "cardpick" : "carddrop");
	}
}
