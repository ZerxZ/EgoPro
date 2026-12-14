#if DEBUG
using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

public partial class DeckEditorEgoUiHost
{
	// 只读布局与交互快照。冒烟测试仍通过 Viewport 发送真实触点并导出 YDK 验证结果。
	public Godot.Collections.Dictionary deck_scroll_probe()
	{
		static Rect2 Bounds(EgoRect r) => new(r.X, r.Y, r.Width, r.Height);
		var grid = _state.CatalogScroll;
		var drag = _state.Drag;
		var viewport = Ui.Input.ViewportSize;
		var layout = DeckEditorLayout.Choose(viewport.X - _state.SafeLeft - _state.SafeRight,
			viewport.Y - _state.SafeTop - _state.SafeBottom, UiFontScale);
		return new()
		{
			["split"] = layout == DeckEditorLayout.Mode.Split,
			["grid"] = Bounds(grid.LastViewportRect),
			["catalog_tab"] = Bounds(_state.CatalogTabRect),
			["catalog_first"] = _state.CatalogFirstVisible,
			["ban_button"] = Bounds(_state.BanlistButtonRect),
			["ban_toggle"] = Bounds(_state.BanlistBrowser?.DeckToggleBounds ?? EgoRect.Empty),
			["ban_filtered"] = _state.BanlistBrowser?.InDeckOnly ?? false,
			["ban_count"] = _state.BanlistBrowser?.Matches.Rows.Count ?? 0,
			["ban_scroll"] = _state.BanlistBrowser?.CardsScroll.ScrollY ?? 0f,
			["scroll"] = grid.ScrollY,
			["maximum"] = grid.LastMaxScroll,
			["main"] = Bounds(drag.MainZoneRect),
			["side"] = Bounds(drag.SideZoneRect),
			["modal"] = _state.HasAnyModalOpen || _state.BanlistDropdownOpen || _state.SortDropdownOpen,
			["candidate"] = drag.HasCandidate && drag.SourceKind == DeckDragSourceKind.Catalog ? drag.CardCode : 0,
			["dragging"] = drag.IsDragging,
			["over_side"] = drag.HoveredTargetKind == DeckDragSourceKind.Side,
		};
	}
}
#endif
