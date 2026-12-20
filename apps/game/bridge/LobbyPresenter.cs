using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class LobbyPresenter
{
    public static Map Build(FrontDesk desk, PackFiles files)
    {
        var story = desk.Story;
        if (desk.Area == Area.Story)
        {
            var storyView = Presenter.Build(story, files, desk.Workshop.LocalCard);
            storyView["revision"] = desk.Revision;
            return storyView;
        }
        var ui = new Map();
        foreach (var (key, text) in story.Pack.Texts) ui[key] = text;
        var view = new Map
        {
            ["revision"] = desk.Revision, ["text"] = ui, ["icons"] = PackFiles.Root + "art/icons/", ["screen"] = desk.Area.ToString().ToLowerInvariant(),
            ["background"] = PackFiles.Root + "art/scenes/academy.jpg",
            ["deck"] = desk.Selection.Deck.Name, ["deck_id"] = desk.Selection.Deck.Id
        };
        if (desk.Area is Area.Duel or Area.Arena)
        {
            if (desk.Borrowed != null)
            {
                if (story.Current is { Clock.Place: "home", Home.Room: "cards" })
                    ui["challenge.title"] = story.Pack.Texts["flat.challenge"];
                else if (story.Current is { Clock.Place: "shop" })
                    ui["challenge.title"] = story.Pack.Texts["challenge.shop"];
                ui["duel.title"] = ui["challenge.title"];
            }
            if (desk.Borrowed == null && desk.FamilyPractice == null) view["duelists"] = ArenaPresenter.Duelists(desk.Arena, files);
            var dialogue = new Map();
            foreach (var (id, lines) in story.Pack.DuelLines)
                dialogue[id] = new Map { ["draw"] = lines.Draw, ["activate"] = lines.Activate, ["chain"] = lines.Chain };
            view["duel_lines"] = dialogue;
        }
        switch (desk.Area)
        {
            case Area.Title:
                view["background"] = PackFiles.Root + "art/scenes/observatory.jpg";
                view["logo"] = PackFiles.Root + "art/scenes/logo.png";
                break;
            case Area.Home:
                Home(view, desk, files);
                break;
            case Area.Loadout:
                Loadout(view, desk, files);
                break;
            case Area.Workshop:
                view["background"] = PackFiles.Root + "art/scenes/arena.png";
                view["pool"] = WorkshopPresenter.Pool(story, desk.Workshop.Personal);
                view["draft"] = WorkshopPresenter.Snapshot(desk.Workshop);
                view["auto_challenge"] = desk.AutoChallenge;
                if (desk.Workshop.Personal)
                {
                    view["pack_name"] = story.Pack.Booster?.Name ?? "";
                    view["pulls"] = story.Current!.RecentCards();
                }
                WorkshopPresenter.AddPreferences(view, desk.Workshop.Catalog);
                break;
            case Area.Practice:
                view["background"] = PackFiles.Root + "art/scenes/shop.png";
                Presenter.Cards(view, story, desk.Selection.Deck, desk.Hand, desk.Workshop.LocalCard);
                break;
            case Area.Duel:
                view["background"] = PackFiles.Root + "art/scenes/arena.png";
                view["local_trial"] = desk.LocalTrial;
                if (desk.FamilyPractice is { } team)
                {
                    FamilyDeckPresenter.Match(view, story, team, files);
                    break;
                }
                if (desk.Borrowed is { } round && story.Table is { } table)
                {
                    view["borrowed"] = true;
                    view["personal"] = round.Personal;
                    view["deck"] = round.Personal ? story.Pack.Texts["personal.active"] : round.Player.Name;
                    view["deck_id"] = round.Player.Id;
                    view["opponent_id"] = table.Opponent.Id;
                    view["player_name"] = story.Name;
                    view["rival"] = new Map
                    {
                        ["id"] = table.Rival.Id, ["name"] = table.Rival.Name,
                        ["portrait"] = files.SceneArt(table.Rival.Portrait) ?? ""
                    };
                    view["speak"] = true;
                    break;
                }
                var selected = desk.TrialDeck ?? desk.Selection.Deck;
                view["deck"] = selected.Name;
                view["deck_id"] = selected.Id;
                view["player_name"] = desk.Active?.Name ?? story.Pack.Texts["profile.default"];
                view["opponent_id"] = desk.Workshop.Playable.FirstOrDefault(d => d.Id != selected.Id)?.Id ?? selected.Id;
                if (desk.LocalTrial)
                {
                    view["rival"] = new Map { ["id"] = "windbot", ["name"] = "WindBot", ["portrait"] = "" };
                    view["speak"] = false;
                    break;
                }
                view["decks"] = Presenter.Decks(story, desk.DuelDecks);
                break;
            case Area.Arena:
                view["background"] = PackFiles.Root + "art/scenes/arena.png";
                view["decks"] = Presenter.Decks(story, desk.Workshop.Playable);
                break;
            case Area.Conversation:
                Dialogue(view, desk, files);
                break;
        }
        return view;
    }

    internal static void Loadout(Map view, FrontDesk desk, PackFiles files)
    {
        var library = desk.Workshop;
        var last = library.Current?.Source.Id;
        view["screen"] = "draft";
        view["free"] = true;
        view["background"] = PackFiles.Root + "art/scenes/arena.png";
        view["equipped_id"] = view["deck_id"];
        view["blank_dirty"] = library.HasChanges("blank");
        view["unavailable"] = library.Unavailable;
        var decks = new Items();
        var previews = new Dictionary<int, Map>();
        foreach (var entry in library.Loadout)
        {
            string id = entry.Deck.Id;
            if (id == last) view["deck_id"] = id;
            var item = Presenter.DeckSummary(desk.Story, entry.Deck);
            var addon = entry.Local ? null : files.DeckAddon(id);
            item["source"] = entry.Local ? "personal" : addon == null ? "base" : "mod";
            item["addon"] = addon ?? "";
            item["local"] = entry.Local;
            item["ready"] = entry.Playable;
            item["dirty"] = library.HasChanges(id);
            item["external"] = entry.External;
            item["side_count"] = entry.Side.Length;
            var covers = new Items();
            foreach (int code in entry.CoverIds)
            {
                if (!previews.TryGetValue(code, out var preview))
                {
                    var local = library.LocalCard(code);
                    preview = local == null ? CardPreview.Show(desk.Story, code) : CardPreview.Show(desk.Story, local, true);
                    if (local != null) view["local_art"] = true;
                    previews.Add(code, preview);
                }
                covers.Add(preview);
            }
            item["covers"] = covers;
            decks.Add(item);
        }
        view["decks"] = decks;
    }

    private static void Home(Map view, FrontDesk desk, PackFiles files)
    {
        var story = desk.Story;
        var current = desk.Active;
        var people = new Items();
        foreach (var r in desk.Selection.Roster)
        {
            var person = new Map
            {
                ["id"] = r.Id, ["name"] = r.Name, ["role"] = r.Role, ["family"] = r.Family, ["family_id"] = r.FamilyId,
                ["portrait"] = files.SceneArt(r.Portrait)!, ["greeting"] = r.Greeting
            };
            if (r.Keepsake is { } card)
                person["keepsake"] = new Map
                {
                    ["edition"] = card.Edition, ["lineage"] = card.Lineage, ["motif"] = card.Motif,
                    ["element"] = card.Element, ["stars"] = card.Stars, ["aura"] = card.Aura,
                    ["focus_x"] = card.FocusX, ["period"] = card.Period,
                    ["credit"] = card.Credit, ["inscription"] = card.Inscription == "" ? r.Greeting : card.Inscription
                };
            if (r.Keepsake is { Monster: > 0 } linked)
                person["monster"] = CardPreview.Show(story, linked.Monster);
            people.Add(person);
        }
        view["residents"] = people;
        FillCast(view, desk);
        var chapter = ChapterSummary.Read(story.Pack, current);
        var leads = new Items();
        foreach (var lead in chapter.Leads)
            leads.Add(new Map { ["title"] = lead.Title, ["found"] = lead.Found });
        view["chapter"] = new Map
        {
            ["status"] = chapter.StatusKey, ["reply"] = chapter.Reply, ["leads"] = leads,
            ["n"] = chapter.Found, ["total"] = leads.Count, ["art"] = PackFiles.Root + "art/scenes/harbor.png"
        };
        view["cards"] = story.Cards.Count;
        view["decks"] = desk.Workshop.Playable.Length;
        view["current"] = current == null ? new Map() : new Map
        {
            ["name"] = current.Name, ["id"] = current.Id.ToString("N"),
            ["day"] = current.Day, ["dp"] = current.Dp, ["gender"] = current.Gender.ToString().ToLowerInvariant()
        };
    }

    // 滑动只刷新站位和问候，不重读存档或查找立绘资源。
    public static Map CastUpdate(FrontDesk desk)
    {
        var update = new Map { ["screen"] = "home", ["revision"] = desk.Revision, ["refresh"] = "cast" };
        FillCast(update, desk);
        return update;
    }

    private static void FillCast(Map view, FrontDesk desk)
    {
        var ids = new Items();
        foreach (var id in desk.Selection.Cast) ids.Add(id);
        view["cast"] = ids;
        view["group"] = desk.Reception.GroupScene(desk.Selection.Cast) != null;
    }

    private static void Dialogue(Map view, FrontDesk desk, PackFiles files)
    {
        var meeting = desk.Reception;
        var line = meeting.Conversation;
        view["screen"] = "dialogue";
        DialoguePresenter.Write(view, line, meeting.Visitor?.Name ?? desk.Story.Pack.Texts["profile.default"], meeting.Visitor, files);
        view["activity"] = "";
        view["location"] = meeting.Location;
        view["end_key"] = meeting.RegisterAfter ? "home.sign" : "city.return";
        bool staged = view.ContainsKey("speaker_id");
        var image = staged ? null : files.StageBackground(line.Scene);
        if (image == null) return;
        view["background"] = image;
        view["group_art"] = image;
        view.Remove("portrait");
    }
}
