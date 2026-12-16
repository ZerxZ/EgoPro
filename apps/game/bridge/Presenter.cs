using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 只把本页需要的数据传给视图。页面退出时不保留任何 Godot 对象。
internal static class Presenter
{
    internal static Map Build(Prologue run, PackFiles files, Func<int, CardData?>? local = null)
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
        if (run.Screen is Page.City or Page.Challenge && run.Pack.Booster is { } product)
        {
            result["pack_name"] = product.Name;
            result["sealed_count"] = run.PackList(player!).Sum(p => (long)p.Inventory.Sealed);
        }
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
                DialoguePresenter.Write(result, line, run.Name, player, files);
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
                City(result, run, player!, local);
                if (run.Pack.Challenge != null) result["challenge"] = true;
                break;
            case Page.Challenge:
                result["day"] = player!.Day;
                result["dp"] = player.Dp;
                var challenge = Challenge(run, player, local);
                result["challenge"] = challenge;
                result["local_art"] = challenge.ContainsKey("cover_card");
                break;
            case Page.Booster:
                result["store"] = BoosterPresenter.Store(run, player!);
                break;
            case Page.Singles:
                result["store"] = SinglePresenter.Show(run, player!);
                break;
            case Page.Retail:
                result["store"] = RetailPresenter.Show(run, player!);
                break;
            case Page.Reveal:
                result["receipt"] = BoosterPresenter.Receipt(run, player!);
                break;
            case Page.Practice:
                Cards(result, run, run.PracticeDeck, run.Hand, local);
                result["deck_id"] = run.PracticeDeck.Id;
                break;
        }
        return result;
    }

    private static Map Challenge(Prologue run, Duelist player, Func<int, CardData?>? local)
    {
        var table = run.Table!;
        var last = player.Challenge;
        var personal = run.PersonalRoute;
        var route = run.PracticeDeck;
        var sameRoute = last != null && last.Personal == personal;
        var cards = new DeckViews(run, route, local);
        var result = new Map
        {
            ["id"] = table.Task.Id, ["rival"] = table.Rival.Name,
            ["portrait"] = PackFiles.Root + "art/scenes/" + table.Rival.Portrait + ".png",
            ["personal"] = personal,
            ["hint"] = personal ? cards.Hint : route.Description, ["opponent"] = table.Opponent.Name,
            ["opponent_cover"] = CardArt(run.Cards, table.Opponent.Cover),
            ["reward"] = personal ? table.Task.PersonalRewardDp : table.Task.RewardDp,
            ["won"] = personal ? last?.PersonalWon == true : last?.Won == true,
            ["local"] = sameRoute && last!.Local,
            ["outcome"] = sameRoute ? last!.Outcome.ToString().ToLowerInvariant() : "", ["turns"] = last?.Turns ?? 0,
            ["finished"] = sameRoute && table.Earned.HasValue, ["earned"] = sameRoute ? table.Earned ?? 0 : 0
        };
        cards.WriteCover(result);
        return result;
    }

    internal static Items Decks(Prologue run, IEnumerable<Deck>? available = null) =>
        ArrayOf(available ?? run.Pack.Decks, d => DeckSummary(run, d));

    internal static Map DeckSummary(Prologue run, Deck d) => new()
    {
        ["id"] = d.Id, ["name"] = d.Name, ["tag"] = d.Tag,
        ["description"] = d.Description, ["accent"] = d.Accent,
        ["main_count"] = d.Main.Length, ["extra_count"] = d.Extra.Length,
        ["art"] = run.Cards.Contains(d.Cover) ? CardArt(run.Cards, d.Cover) : ""
    };

    internal static void Cards(Map result, Prologue run, Deck deck, IEnumerable<int> hand, Func<int, CardData?>? local = null)
    {
        var cards = new DeckViews(run, deck, local);
        result["deck"] = cards.Title;
        result["hand"] = ArrayOf(hand, cards.Preview);
        result["main"] = ArrayOf(deck.Main, cards.Preview);
        result["extra"] = ArrayOf(deck.Extra, cards.Preview);
        result["local_art"] = cards.NeedsArt;
    }

    // 仅按本页牌组的卡号查表。离线存档不携带卡文，外部卡缺失时也不能落回同号的 Mod 卡。
    private sealed class DeckViews(Prologue run, Deck deck, Func<int, CardData?>? local)
    {
        private readonly Dictionary<int, StoryCardRule>? _saved =
            run.Current is { StoryDeck: { } saved } owner && deck.Id == StoryStock.DeckId(owner.Id)
                ? saved.External.ToDictionary(rule => rule.Id) : null;
        private readonly Dictionary<int, Map> _previews = [];
        public bool NeedsArt { get; private set; }

        private bool External(int code) => !run.Cards.Contains(code) || _saved?.ContainsKey(code) == true;
        private CardData? Resolve(int code)
        {
            if (local?.Invoke(code) is not { } card || card.Id != code) return null;
            if (_saved != null && (!_saved.TryGetValue(code, out var rule) || card.AlsoCode != rule.AlsoCode ||
                card.Limit != rule.Limit || CardBook.IsExtra(card) != rule.Extra)) return null;
            return card;
        }
        public CardData? LocalCover => External(deck.Cover) ? Resolve(deck.Cover) : null;
        public string Cover => External(deck.Cover) ? PackFiles.Root + "art/scenes/tide_slate.png" : CardArt(run.Cards, deck.Cover);
        public string Title => _saved == null ? deck.Name : External(deck.Cover)
            ? LocalCover?.Name ?? $"#{deck.Cover}" : run.Cards[deck.Cover].Name;

        public void WriteCover(Map result)
        {
            result["deck"] = Title;
            result["cover"] = Cover;
            if (LocalCover is { } card) result["cover_card"] = new Map { ["id"] = card.Id, ["external"] = true };
        }

        public string Hint
        {
            get
            {
                var words = run.Pack.Texts;
                if (_saved == null || _saved.Count == 0) return words["story_cards.guide"];
                int missing = _saved.Keys.Count(code => Resolve(code) == null);
                return missing > 0 ? words["story_cards.reload"].Replace("{count}", missing.ToString())
                    : words["story_cards.ready"].Replace("{count}", _saved.Count.ToString());
            }
        }

        public Map Preview(int code)
        {
            if (_previews.TryGetValue(code, out var cached)) return cached;
            if (!External(code)) return _previews[code] = CardPreview.Show(run, code);
            if (Resolve(code) is not { } card)
                return _previews[code] = new Map
                {
                    ["id"] = code, ["name"] = $"#{code}", ["missing"] = true, ["hidden"] = true,
                    ["description"] = run.Pack.Texts["trial.unloaded"]
                };
            NeedsArt = true;
            return _previews[code] = CardPreview.Show(run, card, true);
        }
    }

    private static void City(Map result, Prologue run, Duelist player, Func<int, CardData?>? local)
    {
        result["letter"] = run.CanWrite;
        result["clues"] = player.Discovered.Length;
        result["can_reply"] = run.Pack.Replies.Length > 0;
        result["sent"] = player.ReplyId.Length > 0;
        result["day"] = player.Day;
        result["dp"] = player.Dp;
        var deck = run.PracticeDeck;
        new DeckViews(run, deck, local).WriteCover(result);
        result["deck_id"] = deck.Id;
        result["local_art"] = result.ContainsKey("cover_card");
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
            Page.Draft => "arena",
            Page.City or Page.Rest or Page.Practice or Page.Challenge or Page.Booster or Page.Retail => "shop",
            Page.Singles => "card_shop",
            Page.Reveal => "arena",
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
