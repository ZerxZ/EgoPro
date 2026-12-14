using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>禁表弹窗拥有独立检索和预览，不写入卡池的搜索条件、检视历史或编辑选择。</summary>
internal sealed class DeckBanlistBrowserState
{
	private DeckEditSession? _session;
	private string? _activeId;
	private IReadOnlyList<BanlistSummary>? _tables;
	private DeckBanlistIndex? _index;

	public BanlistSummary? Table => _index?.Table;
	public BanlistMatches Matches { get; private set; } = new([], [0, 0, 0]);
	public string SearchText { get; private set; } = "";
	public int? Group { get; private set; }
	public bool InDeckOnly { get; private set; }
	public EgoRect DeckToggleBounds;
	public BanlistCard? Selected { get; private set; }
	public bool ChoosingTable;
	public bool DetailOnly;
	public int SearchNode = -1;
	public readonly EgoVirtualGridState CardsScroll = new();
	public readonly EgoVirtualGridState TablesScroll = new();
	public readonly EgoClampedScrollState PreviewScroll = new();

	public void Refresh(DeckEditorState editor)
	{
		var session = editor.Session;
		if (_session == session && _activeId == session?.ActiveBanlistId && _tables == editor.Banlists) return;
		bool switching = _activeId != session?.ActiveBanlistId;
		_session = session;
		_activeId = session?.ActiveBanlistId;
		_tables = editor.Banlists;
		_index = session?.ReadBanlist();
		if (switching)
		{
			SearchText = "";
			Group = null;
		}
		Filter(keepSelection: !switching);
	}

	public void SetSearch(string text)
	{
		SearchText = text;
		Filter();
	}

	public void SetGroup(int? group)
	{
		Group = group;
		Filter();
	}

	public void ToggleDeckFilter()
	{
		InDeckOnly = !InDeckOnly;
		Filter();
	}

	private void Filter(bool keepSelection = false)
	{
		Matches = _index?.Search(SearchText, Group, InDeckOnly) ?? new([], [0, 0, 0]);
		if (keepSelection && Selected is { } previous &&
			Matches.Rows.FirstOrDefault(c => c.Code == previous.Code) is { } current)
		{
			Selected = current;
			return;
		}
		CardsScroll.ResetScroll();
		Select(Matches.Rows.FirstOrDefault(), false);
	}

	public void Select(BanlistCard? card, bool detailOnly)
	{
		Selected = card;
		DetailOnly = detailOnly;
		PreviewScroll.ResetScroll();
	}

	public bool BackToCards()
	{
		if (!ChoosingTable && !DetailOnly) return false;
		ChoosingTable = DetailOnly = false;
		return true;
	}
}
