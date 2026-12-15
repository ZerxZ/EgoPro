using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

// 每次进入“我的卡组”重读小型 YDK 文件。卡库复用工坊的挂载，目录快照仅在本页有效。
internal sealed class LoadoutCatalog
{
    private CancellationTokenSource? _cancel;
    private Task<IReadOnlyList<LocalDeckEntry>>? _task;
    private IReadOnlyList<CardData>? _pool;
    private IReadOnlyList<LocalDeckEntry> _entries = [];

    public void Cancel()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        _task = null;
        _entries = [];
        _pool = null;
    }

    public IReadOnlyList<LocalDeckEntry> Entries => _entries;

    public Map ReadFiles(FrontDesk desk, LocalCardMount mount)
    {
        var library = desk.Workshop;
        if (_pool != library.LocalCards)
        {
            Cancel();
            var cards = _pool = library.LocalCards;
            var sources = mount.Sources;
            if (sources.Any(s => s.Client is "mdpro" or "ygopro" or "ygopro2"))
            {
                _cancel = new();
                var token = _cancel.Token;
                var package = desk.Story.Cards.All.ToArray();
                _task = Task.Run(() => LocalDeckLibrary.LoadForLibrary(sources, [.. package, .. cards], token), token);
            }
        }
        var result = new Map();
        if (_task is { } job)
        {
            if (!job.IsCompleted) return new() { ["loading"] = true };
            _task = null;
            _cancel!.Dispose();
            _cancel = null;
            if (job.IsCompletedSuccessfully) _entries = job.Result;
            else
            {
                _ = job.Exception;
                result["issue"] = "error.local_decks";
            }
        }
        return result;
    }

    public Map Poll(FrontDesk desk, PackFiles files, LocalCardMount mount)
    {
        var library = desk.Workshop;
        var result = ReadFiles(desk, mount);
        if (result.ContainsKey("loading")) return result;
        result["deck_id"] = desk.Selection.Deck.Id;
        LobbyPresenter.Loadout(result, desk, files);
        var rows = result["decks"].AsGodotArray();
        var remaining = library.ClientDrafts.ToDictionary(d => d.Source.Id);
        foreach (var item in _entries)
        {
            remaining.Remove(item.LibraryId, out var draft);
            Append(item, draft);
        }
        // 文件被移动或来源被关闭后，本次会话仍可找回并另存尚未保存的编辑。
        foreach (var draft in remaining.Values)
        {
            var id = draft.Source.Id;
            Append(new(draft.Source.Name, id.Split(':')[1], "", 0, 0, 0, 0, "") { LibraryId = id }, draft);
        }
        return result;

        void Append(LocalDeckEntry item, Decks.DeckDraft? draft)
        {
            if (item.LibraryId == library.Current?.Source.Id) result["deck_id"] = item.LibraryId;
            var covers = draft == null ? item.CoverIds : draft.Pickups.Concat(draft.Main.Take(1))
                .Concat(draft.Extra.Take(1)).Concat(draft.Main).Distinct().Take(3).ToArray();
            rows.Add(new Map
            {
                ["id"] = item.LibraryId, ["name"] = item.Title, ["source"] = item.Client, ["bot"] = item.IsBot,
                ["main_count"] = draft?.Main.Count ?? item.Main, ["extra_count"] = draft?.Extra.Count ?? item.Extra,
                ["side_count"] = draft?.Side.Count ?? item.Side, ["cover_ids"] = covers,
                ["issue"] = draft == null ? item.Error : "", ["missing"] = item.Missing, ["dirty"] = draft != null,
                ["ready"] = false, ["external"] = true, ["local"] = false, ["accent"] = "69a5d3"
            });
        }
    }

    public void Open(FrontDesk desk, long page, string id)
    {
        if (_pool != desk.Workshop.LocalCards || _task != null || desk.Area != Area.Loadout)
            throw new CampaignException("error.stale");
        if (desk.Workshop.ClientDrafts.Any(d => d.Source.Id == id))
        {
            desk.Act(page, "edit", id);
            return;
        }
        for (int i = 0; i < _entries.Count; i++)
        {
            var item = _entries[i];
            if (item.LibraryId != id) continue;
            if (item.Error.Length > 0) throw new CampaignException("error.local_decks");
            desk.OpenClientDeck(page, id, LocalRecipeShelf.DraftTitle(item, i), item.Ydk);
            return;
        }
        throw new CampaignException("error.stale");
    }
}
