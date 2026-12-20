using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Journey;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class FamilyDeckPresenter
{
    public static Map Notebook(Prologue story, FamilyDeckView deck)
    {
        var view = new Map { ["day"] = deck.Day, ["here"] = deck.Here };
        if (!deck.Here && deck.Day == 0) return view;
        var hand = new Items();
        foreach (var code in deck.Hand) hand.Add(CardPreview.Show(story, code));
        view["hand"] = hand;
        view["out_card"] = CardPreview.Show(story, deck.OutCode);
        view["in_card"] = CardPreview.Show(story, deck.InCode);
        view["advice"] = deck.Advice;
        view["decision"] = deck.Decision;
        view["original"] = Recipe(story, deck.Original);
        if (deck.Day > 0)
        {
            view["final"] = Recipe(story, deck.Final);
            view["player"] = story.Name;
            view["mine"] = story.ActiveDeck.Name;
            view["opponents"] = story.Pack.Rivals.Select(r => r.Name).ToArray();
            view["opponent_decks"] = FamilyMatch.Opponents(story).Select(d => d.Name).ToArray();
        }
        return view;
    }

    private static Map Recipe(Prologue story, Deck deck)
    {
        Items Group(int[] codes)
        {
            var cards = new Items();
            foreach (var (code, count) in codes.CountBy(id => id))
                cards.Add(new Map { ["name"] = story.Cards[code].Name, ["code"] = code, ["count"] = count });
            return cards;
        }
        return new Map
        {
            ["main"] = Group(deck.Main), ["extra"] = Group(deck.Extra),
            ["main_count"] = deck.Main.Length, ["extra_count"] = deck.Extra.Length
        };
    }

    public static void Match(Map view, Prologue story, FamilyMatch team, PackFiles files)
    {
        var words = view["text"].AsGodotDictionary();
        words["duel.title"] = words["family_deck.practice"];
        words["duel.prep"] = words["family_deck.return"];
        words["duel.leave_note"] = words["family_deck.leave"];
        var seats = new Items();
        Map Seat(int index, string id, string name, string portrait)
        {
            var person = new Map { ["id"] = id, ["name"] = name, ["portrait"] = portrait };
            var summary = Presenter.DeckSummary(story, team.Seats[index]);
            if (index == 1) summary["name"] = words["family_deck.title"];
            seats.Add(new Map { ["deck"] = summary, ["person"] = person });
            return person;
        }
        Seat(0, "family_player", story.Name, "");
        Seat(1, "family_daughter", team.Daughter, files.Portrait("family_daughter", "confident"));
        for (int i = 0; i < 2; i++)
        {
            var rival = story.Pack.Rivals[i];
            var person = Seat(i + 2, rival.Id, rival.Name, files.SceneArt(rival.Portrait) ?? "");
            if (i == 0) view["rival"] = person;
        }
        var lines = new Map();
        foreach (string cue in new[] { "draw", "activate", "chain" })
            lines[cue] = new[] { story.Pack.Texts["family_deck.duel." + cue] };
        view["duel_lines"].AsGodotDictionary()["family_daughter"] = lines;
        view["tag_seats"] = seats;
        view["partner_mode"] = (int)PartnerMode.Independent;
        view["family_tag"] = true;
        view["speak"] = true;
        view["deck"] = team.Seats[0].Name;
        view["deck_id"] = team.Seats[0].Id;
        view["opponent_id"] = team.Seats[2].Id;
        view["player_name"] = story.Name;
    }
}
