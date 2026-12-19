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
        EstatePresenter.Labels(ui, run.Pack, player);
        var result = new Map
        {
            ["revision"] = run.Revision,
            ["screen"] = run.Screen.ToString().ToLowerInvariant(),
            ["text"] = ui, ["name"] = run.Name,
            ["gender"] = run.Gender.ToString().ToLowerInvariant(),
            ["deck_id"] = player?.DeckId ?? "",
            ["background"] = Background(run)
        };
        if (run.Screen is Page.Registration or Page.City)
            result["estate"] = EstatePresenter.Show(run);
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
                if (line.Activity == null && run.Neighborhood is { } location &&
                    location.Visitors.Any(v => v.Practicing && v.Place == location.Place && v.Scene == line.Scene))
                    result["public_outing"] = true;
                result["activity"] = line.Activity?.Title ?? "";
                result["change"] = line.Activity is { } current ? player!.Home.Price(current) : 0;
                result["gift"] = line.Activity is { } meeting && player!.Home.CanShare(meeting);
                if (line.Activity is { } visit && player != null && !player.Discovered.Contains(visit.Id)
                    && run.Pack.Replies.Length > 0)
                    result["new_clue"] = true;
                if (line.Activity is { UsesPeriod: true } && line.RequiresSettlement &&
                    run.Neighborhood is { NextMinute: int end } area)
                {
                    result["until"] = DistrictPresenter.Clock(end);
                    if (player!.Family is { } familySlot && familySlot.Due(player.Day, player.Clock.Minute))
                        result["miss_family"] = new Map
                        {
                            ["name"] = familySlot.Name, ["when"] = DistrictPresenter.Clock(familySlot.MeetingMinute),
                            ["until"] = DistrictPresenter.Clock(end), ["shop"] = EstatePresenter.Place(run.Pack, player, "shop")
                        };
                    if (area.Invite?.Due(player!.Clock) == true)
                        result["miss_partner"] = run.Pack.Rivals.First(r => r.Id == area.Invite.RivalId).Name;
                }
                if (line.Scene == "arrival" && run.Pack.DistrictRoutes.Length > 0)
                    result["end_key"] = "flat.wake";
                break;
            case Page.Draft:
                result["decks"] = Decks(run);
                break;
            case Page.Letter:
                if (player!.ReplyId.Length > 0)
                    result["posted"] = run.Pack.Replies.Single(r => r.Id == player.ReplyId).Title;
                if (run.HasMatchNote && player!.Challenge is { } match)
                {
                    var prefix = $"note.{match.ChallengeId}.";
                    string Line(string key) => run.Pack.Texts.TryGetValue(prefix + match.RivalId + "." + key, out var line)
                        ? line : run.Pack.Texts[prefix + key];
                    result["match_note"] = new Map
                    {
                        ["title"] = Line("title"),
                        ["activity"] = run.Pack.Challenge!.ClueActivity,
                        ["message"] = Line(match.Outcome.ToString().ToLowerInvariant()),
                        ["evidence"] = Line("evidence"),
                        ["turns"] = match.Turns
                    };
                }
                result["letter"] = run.CanWrite;
                result["clues"] = player!.Discovered.Length;
                result["activities"] = Activities(run, player);
                result["choices"] = ArrayOf(run.Pack.Replies, reply => new Map
                {
                    ["id"] = reply.Id, ["title"] = reply.Title
                });
                break;
            case Page.City:
                result["has_note"] = run.HasMatchNote;
                City(result, run, player!, local);
                DistrictPresenter.Write(result, run, files);
                if (run.Pack.Challenge is { } opponentTask)
                {
                    result["challenge"] = true;
                    result["opponent"] = run.Pack.Rivals.Single(r => r.Id == opponentTask.RivalId).Name;
                }
                break;
            case Page.Rest:
                if (player!.Family is { Outcome: "" or "repair", MeetingDay: > 0 } slot &&
                    slot.MeetingDay == player.Day && run.Pack.Texts.ContainsKey("link.rest"))
                    result["family_today"] = new Map { ["name"] = slot.Name, ["when"] = DistrictPresenter.Clock(slot.MeetingMinute) };
                result["pending_invites"] = ArrayOf(player!.Appointments.Where(b => b.State == PracticeState.Booked),
                    pending => PracticePresenter.Appointment(run.Pack, player!,
                        run.Pack.Rivals.First(r => r.Id == pending.RivalId), pending));
                result["rent"] = HousingPresenter.Summary(run.Pack, player!);
                result["clues"] = player!.Discovered.Length;
                result["total"] = run.Pack.Activities.Length;
                result["unsent"] = run.Pack.Replies.Length > 0 && player.ReplyId.Length == 0;
                result["till"] = ShopJournalPresenter.Summary(player!);
                break;
            case Page.Challenge:
                result["day"] = player!.Day;
                result["dp"] = player.Dp;
                var challenge = Challenge(run, player, files, local);
                result["challenge"] = challenge;
                result["local_art"] = challenge.ContainsKey("cover_card");
                break;
            case Page.Booster:
                result["store"] = BoosterPresenter.Store(run, player!);
                break;
            case Page.Singles:
                result["store"] = SinglePresenter.Show(run, player!, files);
                result["open_inquiry"] = run.Singles!.OpenInquiry;
                result["visitor"] = SinglePresenter.Visitor(files, run);
                break;
            case Page.Retail:
                result["warehouse_available"] = player!.Clock.Place is "home" or "shop" or "apartment";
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

    private static Map Challenge(Prologue run, Duelist player, PackFiles files, Func<int, CardData?>? local)
    {
        var table = run.Table!;
        var last = player.Challenge;
        var personal = run.PersonalRoute;
        var route = run.PracticeDeck;
        var sameRoute = last != null && last.Personal == personal &&
            (last.RivalId == "" ? run.Pack.Challenge!.RivalId : last.RivalId) == table.Rival.Id;
        bool atShop = player.Clock.Place == "shop";
        var cards = new DeckViews(run, route, local);
        var result = new Map
        {
            ["id"] = table.Task.Id, ["rival"] = table.Rival.Name,
            ["at_home"] = run.Neighborhood?.Place == "home" && player.Home.Room == "cards",
            ["at_shop"] = atShop,
            ["has_note"] = run.HasMatchNote,
            ["portrait"] = atShop ? files.Portrait(table.Rival.Portrait, "smile") : files.SceneArt(table.Rival.Portrait) ?? "",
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
        result["pending_cart"] = run.Cart?.Items.Any() == true;
        result["letter"] = run.CanWrite;
        result["clues"] = player.Discovered.Length;
        result["can_reply"] = run.Pack.Replies.Length > 0;
        result["sent"] = player.ReplyId.Length > 0;
        result["new_mail"] = player.PendingReplyDay > 0 && player.PendingReplyDay < player.Day;
        result["mail_key"] = player.PendingReplyDay == 0 ? "letter.reread"
            : player.PendingReplyDay == player.Day ? "letter.pending" : "letter.arrived";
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
        result["activities"] = Activities(run, player);
    }

    private static Items Activities(Prologue run, Duelist player) => ArrayOf(run.Pack.Activities, a =>
    {
        bool found = player.Discovered.Contains(a.Id);
        bool busy = run.StaffBusy(a.Id);
        var lead = new Map
        {
            ["id"] = a.Id, ["title"] = a.Title, ["found"] = found,
            ["evidence"] = run.Pack.Texts.GetValueOrDefault("lead." + a.Id, a.Title),
            ["description"] = found && a.RepeatDescription.Length > 0 ? a.RepeatDescription : a.Description,
            ["clue"] = found && a.Clue.Length > 0 ? a.Clue : a.Description,
            ["done"] = player.CompletedToday.Contains(a.Id),
            ["busy"] = busy, ["available"] = !busy && run.CanAfford(a), ["change"] = player.Home.Price(a),
            ["gift"] = player.Home.CanShare(a)
        };
        if (run.Pack.DistrictRoutes.Length > 0)
        {
            lead["place"] = a.Place;
            lead["timed"] = a.UsesPeriod;
            lead["resident"] = run.Pack.DistrictRoutes.Any(r => r.Activity == a.Id);
            if (run.Screen == Page.Letter && !found)
            {
                var appointment = run.Locate(a);
                lead["destination"] = appointment?.Place ?? "";
                if (appointment is { Place: "apartment" })
                    lead["destination_name"] = BuildingPresenter.Name(run.Pack, player, appointment.Building);
                lead["here"] = appointment == player.Clock;
                lead["when"] = appointment != null && appointment.Minute != player.Clock.Minute
                    ? DistrictPresenter.Clock(appointment.Minute) : "";
            }
        }
        return lead;
    });

    private static string DeckName(Prologue run, string id) => run.Pack.Decks.Single(d => d.Id == id).Name;
    internal static string CardArt(EgoPro.Cards.CardBook cards, int id) => cards[id].AddonId is { } addon
        ? $"{PackFiles.Mods}{addon}/art/cards/{id}.png" : $"{PackFiles.Root}art/cards/{id}.png";

    private static string Background(Prologue run)
    {
        var image = run.Screen switch
        {
            Page.Draft => "arena",
            Page.Challenge or Page.Practice when run.Current?.Clock.Place == "shop" => "card_shop",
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
