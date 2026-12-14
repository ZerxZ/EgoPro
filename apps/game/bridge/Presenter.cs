using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 只把本页需要的数据传给视图。页面退出时不保留任何 Godot 对象。
internal static class Presenter
{
    internal static Map Build(Prologue run)
    {
        var player = run.Current;
        var ui = new Map();
        foreach (var (key, text) in run.Pack.Texts) ui[key] = text;
        var result = new Map
        {
            ["revision"] = run.Revision,
            ["screen"] = run.Screen.ToString().ToLowerInvariant(),
            ["text"] = ui, ["name"] = run.Name,
            ["gender"] = run.Gender.ToString().ToLowerInvariant(),
            ["deck_id"] = player?.DeckId ?? "",
            ["background"] = Background(run)
        };
        switch (run.Screen)
        {
            case Page.Profiles:
                result["profiles"] = ArrayOf(run.Profiles, p => new Map
                {
                    ["id"] = p.Id.ToString("N"), ["name"] = p.Name, ["day"] = p.Day,
                    ["dp"] = p.Dp, ["deck"] = DeckName(run, p.DeckId)
                });
                break;
            case Page.Dialogue:
                Reading line = run.Dialogue;
                result["speaker"] = line.Current.Speaker;
                result["line"] = line.Render(run.Name, player);
                result["scene"] = line.Scene;
                result["index"] = line.Index;
                result["count"] = line.Count;
                result["activity"] = line.Activity?.Title ?? "";
                result["change"] = line.Activity?.DpChange ?? 0;
                break;
            case Page.Draft:
                result["decks"] = Decks(run);
                break;
            case Page.Letter:
                result["choices"] = ArrayOf(run.Pack.Replies, reply => new Map
                {
                    ["id"] = reply.Id, ["title"] = reply.Title
                });
                break;
            case Page.City:
                City(result, run, player!);
                break;
            case Page.Practice:
                Cards(result, run, run.ActiveDeck, run.Hand);
                break;
        }
        return result;
    }

    internal static Items Decks(Prologue run, IEnumerable<EgoPro.Domain.Deck>? available = null) => ArrayOf(available ?? run.Pack.Decks, d => new Map
                {
                    ["id"] = d.Id, ["name"] = d.Name, ["tag"] = d.Tag,
                    ["description"] = d.Description, ["accent"] = d.Accent,
                    ["main_count"] = d.Main.Length, ["extra_count"] = d.Extra.Length,
                    ["art"] = CardArt(run.Cards, d.Cover)
                });

    internal static void Cards(Map result, Prologue run, Deck deck, IEnumerable<int> hand)
    {
        result["deck"] = deck.Name;
        result["hand"] = ArrayOf(hand, id => CardPreview.Show(run, id));
        result["main"] = ArrayOf(deck.Main, id => CardPreview.Show(run, id));
        result["extra"] = ArrayOf(deck.Extra, id => CardPreview.Show(run, id));
    }

    private static void City(Map result, Prologue run, Duelist player)
    {
        result["letter"] = run.CanWrite;
        result["clues"] = player.Discovered.Length;
        result["can_reply"] = run.Pack.Replies.Length > 0;
        result["sent"] = player.ReplyId.Length > 0;
        result["day"] = player.Day;
        result["dp"] = player.Dp;
        result["deck"] = run.ActiveDeck.Name;
        result["cover"] = CardArt(run.Cards, run.ActiveDeck.Cover);
        result["rivals"] = ArrayOf(run.Pack.Rivals, r => new Map
        {
            ["name"] = r.Name, ["deck"] = DeckName(run, player.RivalDecks[r.Id])
        });
        result["activities"] = ArrayOf(run.Pack.Activities, a => new Map
        {
            ["id"] = a.Id, ["title"] = a.Title, ["description"] = a.Description,
            ["done"] = player.CompletedToday.Contains(a.Id),
            ["available"] = run.CanAfford(a), ["change"] = a.DpChange
        });
    }

    private static string DeckName(Prologue run, string id) => run.Pack.Decks.Single(d => d.Id == id).Name;
    internal static string CardArt(EgoPro.Cards.CardBook cards, int id) => cards[id].AddonId is { } addon
        ? $"{PackFiles.Mods}{addon}/art/cards/{id}.png" : $"{PackFiles.Root}art/cards/{id}.png";

    private static string Background(Prologue run)
    {
        var image = run.Screen switch
        {
            Page.Dialogue when run.Dialogue.Portrait.Length > 0 => run.Dialogue.Portrait,
            Page.Draft => "arena",
            Page.City or Page.Rest or Page.Practice => "shop",
            _ => "harbor"
        };
        return $"{PackFiles.Root}art/scenes/{image}.png";
    }

    private static Items ArrayOf<T>(IEnumerable<T> rows, Func<T,Map> map)
    {
        var items = new Items();
        foreach (var row in rows) items.Add(map(row));
        return items;
    }
}
