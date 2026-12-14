using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

public static partial class DeckEditorViews
{
	private static void RenderCatalogTabs(EgoUi ui, DeckEditorState s, Callbacks cb, float width, float tabH)
	{
		// 检索数量跟随正在使用的卡池。切换收藏和历史后保留各自的计数。
		int totalBookmarks = 0;
		for (int bi = 0; bi < s.BookmarkLists.Count; bi++)
		{
			if (string.Equals(s.BookmarkLists[bi].Name, s.ActiveBookmarkListName, StringComparison.OrdinalIgnoreCase))
				totalBookmarks = s.BookmarkLists[bi].Count;
		}

		using (ui.Row("cat_tabs").Size(width, tabH).Shrink(0f).Gap(4f).Align(EgoAlign.End))
		{
			void FolderTab(int idx, CyberIcon tabIcon, string label, float grow)
			{
				bool active = s.CatalogTab == idx;
				using var tbtn = ui.Row($"ctab_{idx}").Grow(grow).Height(active ? tabH : tabH - 3f).Gap(5f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(active ? DeckEditorTheme.Lime : DeckEditorTheme.BgTabInactive)
					.Border(active ? 1.4f : 1f, active ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
					.Chamfer(10f, 10f, 0f, 0f).Interactive();

				if (active)
					tbtn.Grad(ui, DeckEditorTheme.LimeDark, 90f);
				else if (tbtn.Result().Hovered)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(tbtn.NodeIndex).Style;
					st.Background = CyberTokens.BgSubmenuRowHover;
				}

				EgoColor fg = active ? DeckEditorTheme.LimeTextDark : DeckEditorTheme.TextPrimary;
				if (active)
				{
					s.CatalogTabRect = ui.GetLastRect(ui.Arena.Get(tbtn.NodeIndex).Id);
					if (s.CatalogScroll.ScrollY > 0 && !s.RelatedModeActive) tabIcon = CyberIcon.ArrowUp;
				}
				CyberIcons.Render(ui, $"ctab_i_{idx}", tabIcon, 14f, fg);
				ui.Label($"ctab_t_{idx}", label).MinWidth(0f).Ellipsis(1).Bold().FontSize(14f).Color(fg);

				if (tbtn.Clicked())
					cb.SwitchCatalogTab(idx);
			}

			// 拖动滚动条时指示首个可见卡片的位置。总数按当前检索结果计算。
			string count = s.CatalogScroll.DraggingThumb && s.CatalogFirstVisible > 0
				? $"{s.CatalogFirstVisible}/{s.SearchResult.TotalCount}"
				: s.SearchResult.TotalCount.ToString();
			string catalogTitle = s.CatalogTab == 0 && !s.RelatedModeActive
				? ViewText.Format("deck_editor.catalog_count", ("count", count))
				: ViewText.Get("deck_editor.tab_catalog");
			FolderTab(0, CyberIcon.Layers, catalogTitle, 1.55f);
			FolderTab(1, CyberIcon.Star, ViewText.Format("ui.deck.deck_editor.catalog_pane", ("total_bookmarks", totalBookmarks)), 1f);
			FolderTab(2, CyberIcon.Clock, ViewText.Format("ui.deck.deck_editor.catalog_pane.2", ("count", s.CardHistoryMru.Count)), 1f);
		}
	}
}
