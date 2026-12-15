using EgoPro.Domain;
using EgoPro.Decks;
using EgoPro.Journey;

namespace EgoPro.Lobby;

// 大厅管理模式切换。进入故事后，行动和建档仍只经 Prologue。
public enum Area { Title, Home, Story, Conversation, Loadout, Workshop, Practice, Arena, Duel }

public sealed class FrontDesk
{
    private readonly Prologue story;
    public Prologue Story => story;
    public Area Area { get; private set; } = Area.Title;
    public long Revision { get; private set; }
    public HomeSelection Selection { get; }
    public Reception Reception { get; }
    public ArenaRoster Arena { get; }
    public FreeDecks Workshop { get; }
    public Deck? TrialDeck { get; private set; }
    public Deck[] DuelDecks => TrialDeck is { } trial ? [trial, .. Workshop.Playable] : Workshop.Playable;

    public FrontDesk(Prologue story, string directory)
    {
        this.story = story;
        Workshop = new(story, directory);
        Selection = new(story.Pack, directory, Workshop);
        Reception = new(story.Pack);
        Arena = new(story.Pack, Workshop);
    }
    public IReadOnlyList<int> Hand { get; private set; } = [];
    public Duelist? Active
    {
        get
        {
            var slots = story.Profiles;
            return slots.FirstOrDefault(p => p.Id == Selection.Profile) ?? slots.FirstOrDefault();
        }
    }

    public void Act(long revision, string action, string value = "", string gender = "")
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        Area = Area switch
        {
            Area.Title when action == "enter" => Area.Home,
            Area.Home => Home(action, value),
            Area.Story => Play(action, value, gender),
            Area.Conversation => Converse(action),
            Area.Loadout when action == "choose" => Equip(value),
            Area.Loadout when action == "edit" => Workshop.Open(value),
            Area.Workshop when action == "duel" => StartTrial(),
            Area.Duel when action == "back" && TrialDeck != null => EndTrial(),
            Area.Workshop when action == "back" => Area.Loadout,
            Area.Practice when action == "practice" => Practice(),
            Area.Loadout or Area.Practice or Area.Arena or Area.Duel when action == "back" => Area.Home,
            _ => throw new CampaignException("error.intent")
        };
        Revision++;
    }

    private Area Home(string action, string value)
    {
        switch (action)
        {
            case "back": return Area.Title;
            case "new" when story.Pack.Welcome != "":
                Reception.Greet(story.Pack.Welcome, story.Pack.Texts.GetValueOrDefault("home.contract", story.Pack.Id), null, register: true);
                return Area.Conversation;
            case "new" or "profiles" or "resume": return Play(action, value, "");
            case "loadout":
                Workshop.ClearSelection();
                return Area.Loadout;
            case "practice": return Practice();
            case "arena": return Area.Arena;
            case "duel": return Area.Duel;
            case "cast": Selection.Show(value.Split(',')); return Area.Home;
            case "talk":
                if (!Selection.Cast.Contains(value)) throw new CampaignException("error.intent");
                Reception.Talk(value, Active);
                return Area.Conversation;
            case "group": Reception.Meet(Selection.Cast, Active); return Area.Conversation;
            default: throw new CampaignException("error.intent");
        }
    }

    private Area Play(string action, string value, string gender)
    {
        story.Act(story.Revision, action, value, gender);
        if (action is "resume" or "choose" && story.Current is { } current) Selection.Remember(current.Id);
        return story.Screen == Page.Title ? Area.Home : Area.Story;
    }

    private Area Converse(string action)
    {
        if (action == "back") return Area.Home;
        if (action is not ("advance" or "skip")) throw new CampaignException("error.intent");
        if (action == "advance" && Reception.Conversation.Next()) return Area.Conversation;
        return Reception.RegisterAfter ? Play("new", "", "") : Area.Home;
    }

    private Area StartTrial()
    {
        if (Workshop.Current is { HasExternal: true }) throw new CampaignException("error.external_export");
        if (Workshop.Current is { Violations: > 0 }) throw new CampaignException("error.rules_conflict");
        if (Workshop.Current is not { CanPractice: true } draft) throw new CampaignException("error.draft_size");
        TrialDeck = draft.Source with
        {
            Id = "trial:" + Guid.NewGuid().ToString("N"),
            Name = story.Pack.Texts["recipe.trial"].Replace("{title}", draft.Source.Name),
            Main = [.. draft.Main], Extra = [.. draft.Extra], Cover = draft.Cover
        };
        return Area.Duel;
    }

    private Area EndTrial()
    {
        TrialDeck = null;
        return Area.Workshop;
    }

    private Area Equip(string id)
    {
        Selection.Choose(id);
        return Area.Home;
    }

    private Area Practice()
    {
        Hand = PracticeHand.Deal(Selection.Deck, Random.Shared);
        return Area.Practice;
    }
}
