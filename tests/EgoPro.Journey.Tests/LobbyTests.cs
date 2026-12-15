using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LobbyTests : StarCityCase
{
    [Fact]
    public void CardPrintsRoundTripAcrossBothSeriesAndDefaultToEgoFullArt()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, $"display-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "display.prefs");
        Directory.CreateDirectory(directory);
        try
        {
            Assert.Equal("full", DisplayPreferences.Read(directory).Frame);
            foreach (var frame in new[] { "framed", "full", "full_rules", "rd_framed", "rd_full", "rd_full_rules" })
            {
                var settings = new DisplayPreferences(frame, false, false, "astral", true);
                settings.Write(directory);
                Assert.Equal(settings, DisplayPreferences.Read(directory));
            }
            File.WriteAllLines(path, ["rd_unknown", "True", "False"]);
            Assert.Equal("full", DisplayPreferences.Read(directory).Frame);
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
    }

    [Fact]
    public void FastDuelMotionIsOptInAndPreservesEarlierDisplaySettings()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, $"display-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "display.prefs");
        Directory.CreateDirectory(directory);
        try
        {
            Assert.False(DisplayPreferences.Read(directory).FastDuelMotion);
            File.WriteAllLines(path, ["framed", "False", "True"]);
            var original = new DisplayPreferences("framed", false, true);
            Assert.Equal(original, DisplayPreferences.Read(directory));

            var withSleeve = original with { Sleeve = "astral" };
            File.AppendAllLines(path, ["astral"]);
            Assert.Equal(withSleeve, DisplayPreferences.Read(directory));
            File.AppendAllLines(path, ["invalid"]);
            Assert.Equal(withSleeve, DisplayPreferences.Read(directory));

            var enabled = withSleeve with { FastDuelMotion = true };
            enabled.Write(directory);
            Assert.Equal(enabled, DisplayPreferences.Read(directory));
            withSleeve.Write(directory);
            Assert.Equal(withSleeve, DisplayPreferences.Read(directory));
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
    }

    [Fact]
    public void DraftSurvivesNavigationButNeverChangesTheSelectedDeckOrAcceptsLateEdits()
    {
        var desk = NewLobby();
        Do(desk, "enter");
        Do(desk, "loadout");
        var original = desk.Selection.Deck;
        var source = Pack.Decks[0];
        var originalMain = source.Main.ToArray();
        Do(desk, "edit", source.Id);
        Assert.Equal(Area.Workshop, desk.Area);
        var workshop = desk.Workshop;
        var opening = CardCatalog.InDeckOrder(originalMain.Select(id => Cards[id])).Select(card => card.Id).ToArray();
        Assert.Equal(opening, workshop.Current!.Main);
        Assert.False(workshop.Current.Dirty);
        Assert.False(workshop.Current.CanUndo);
        Assert.Equal(5, workshop.Draw().Count);
        int card = source.Main[0];
        Assert.Null(workshop.Edit(0, "move", card, "side", "main"));
        Assert.Equal("error.stale", workshop.Edit(0, "undo", 0, "", ""));
        Assert.Throws<CampaignException>(() => workshop.Draw());
        Do(desk, "back");
        Do(desk, "edit", Pack.Decks[1].Id);
        Assert.False(workshop.Current!.Dirty);
        Do(desk, "back");
        Do(desk, "edit", source.Id);
        Assert.Equal(card, Assert.Single(workshop.Current!.Side));
        Assert.Null(workshop.Edit(1, "undo", 0, "", ""));
        Assert.Equal(opening, workshop.Current.Main);
        Assert.Equal(originalMain, source.Main);
        Assert.False(workshop.Current.Dirty);
        Do(desk, "back");
        Do(desk, "back");
        Assert.Equal(original, desk.Selection.Deck);
        Assert.Empty(desk.Story.Profiles);
    }

    [Fact]
    public void WorkshopGroupsCardsByDefaultAndPreservesAnExplicitOrderAcrossSaves()
    {
        var desk = NewLobby();
        Do(desk, "enter");
        Do(desk, "loadout");
        Do(desk, "edit", Pack.FreeDecks.Last().Id);
        var library = desk.Workshop;
        var draft = library.Current!;
        int[] cards = [90000101, .. draft.Main];
        var expected = CardCatalog.InDeckOrder(cards.Select(id => Cards[id])).Select(c => c.Id).ToArray();
        Assert.Null(library.Edit(draft.Revision, "add", 90000101, "main", ""));
        Assert.Equal(expected, draft.Main);
        Assert.Null(draft.Reorder("main", draft.Main.Count - 1, 0));
        var manual = draft.Main.ToArray();
        Assert.NotEqual(expected, manual);
        Assert.Null(draft.Edit("sort", 0, ""));
        Assert.Equal(expected, draft.Main);
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Equal(manual, draft.Main);
        Assert.Null(library.Edit(draft.Revision, "save", 0, "", "自定义顺序"));
        var reopened = NewLobby();
        Do(reopened, "enter");
        Do(reopened, "loadout");
        Do(reopened, "edit", draft.Source.Id);
        Assert.Equal(manual, reopened.Workshop.Current!.Main);
        Assert.False(reopened.Workshop.Current.Dirty);
    }

    [Fact]
    public void TrialAndPersonalRecipesKeepTheirOwnDeckAndRejectStaleWrites()
    {
        var desk = NewLobby();
        Do(desk, "enter");
        Do(desk, "loadout");
        var source = Pack.FreeDecks.Last();
        Do(desk, "edit", source.Id);
        var library = desk.Workshop;
        var draft = library.Current!;
        int cover = source.Main.Last();
        Assert.Null(library.Edit(draft.Revision, "add", 90000101, "main", ""));
        Assert.Null(library.Edit(draft.Revision, "pickup", cover, "", ""));
        Do(desk, "duel");
        Assert.Equal(41, desk.TrialDeck!.Main.Length);
        Assert.Equal(40, desk.Selection.Deck.Main.Length);
        Assert.Equal(cover, desk.TrialDeck.Cover);
        Do(desk, "back");
        Assert.Null(desk.TrialDeck);
        Assert.Same(draft, library.Current);
        Assert.Equal("error.recipe_name", library.Edit(draft.Revision, "save", 0, "", "../oops"));
        Assert.Null(library.Edit(draft.Revision, "save", 0, "", "星辉配方"));
        Assert.False(draft.Dirty);
        var id = draft.Source.Id;
        Assert.Null(library.Catalog.Edit("favorite", cover, ""));
        Assert.Null(library.Catalog.Edit("search", 0, "龙"));
        Do(desk, "back");
        Do(desk, "choose", id);
        var other = NewLobby();
        Assert.Equal(cover, other.Selection.Deck.Cover);
        Assert.Equal(41, other.Selection.Deck.Main.Length);
        Assert.Equal(cover, Assert.Single(other.Workshop.Catalog.Favorites));
        Assert.Equal("龙", Assert.Single(other.Workshop.Catalog.Searches));
        Assert.Equal(2, other.Arena.Select(["hayate","shiori"], [id, id]).Length);
        Do(other, "enter");
        Do(other, "loadout");
        Do(other, "edit", id);
        Assert.Equal(cover, Assert.Single(other.Workshop.Current!.Pickups));
        Do(desk, "loadout");
        Do(desk, "edit", id);
        Assert.Null(library.Edit(draft.Revision, "move", 90000101, "side", "main"));
        Assert.Null(library.Edit(draft.Revision, "save", 0, "", "星辉配方"));
        var error = Assert.Throws<CampaignException>(() =>
            other.Workshop.Edit(other.Workshop.Current.Revision, "save", 0, "", "星辉配方"));
        Assert.Equal("error.stale", error.Key);
        Assert.Equal(90000101, Assert.Single(NewLobby().Workshop.Recipes.Single(r => r.Local).Side));
        Assert.Empty(other.Story.Profiles);
    }

    [Fact]
    public void SpectatorLineupValidatesAllSeatsAndNeverWritesHomePreferences()
    {
        var desk = NewLobby();
        var originalDeck = desk.Selection.Deck.Id;
        var cast = desk.Selection.Cast.ToArray();
        Do(desk, "enter");
        Do(desk, "arena");
        var roster = desk.Arena;
        string[] people = ["hayate", "tushan_qingzhi", "shiori", "tushan_ruotao"];
        string[] decks = ["astral_mecha", "astral_mecha", "lyra_magica", "astral_mecha"];
        var seats = roster.Select(people, decks);
        Assert.Equal([0, 1, 2, 3], seats.Select(s => s.Index));
        Assert.Equal(people, seats.Select(s => s.Duelist.Id));
        Assert.Equal(decks, seats.Select(s => s.DeckId));
        Assert.Empty(roster.Select(people[..3], decks[..3]));
        Assert.Empty(roster.Select(people, decks[..2]));
        people[3] = "player";
        Assert.Empty(roster.Select(people, decks));
        people[3] = people[0];
        Assert.Equal(4, roster.Select(people, decks).Length);
        decks[3] = "unknown";
        Assert.Empty(roster.Select(people, decks));
        Assert.Equal("tushan_ruotao", seats[3].Duelist.Id);
        Assert.Equal("astral_mecha", seats[3].DeckId);
        Do(desk, "back");
        Assert.Equal(originalDeck, desk.Selection.Deck.Id);
        Assert.Equal(cast, desk.Selection.Cast);
        Assert.Empty(desk.Story.Profiles);
    }

    [Fact]
    public void ContractGoesBeforeRegistrationAndNeverCreatesAnEmptyProfile()
    {
        var desk = NewLobby();
        Do(desk, "enter");
        Assert.Equal(3, desk.Selection.Cast.Count);
        Do(desk, "new");
        Assert.Equal(Area.Conversation, desk.Area);
        Assert.Equal(Pack.Welcome, desk.Reception.Conversation.Scene);
        Do(desk, "back");
        Assert.Equal(Area.Home, desk.Area);
        Do(desk, "group");
        Do(desk, "skip");
        Assert.Equal(Area.Home, desk.Area);
        Do(desk, "new");
        Do(desk, "skip");
        Assert.Equal(Page.Registration, desk.Story.Screen);
        Do(desk, "back");
        Assert.Empty(desk.Story.Profiles);
    }

    [Fact]
    public void SelectionPersistsWithNoDuplicateUnknownOrStaleMember()
    {
        var desk = NewLobby();
        Do(desk, "enter");
        var chosen = desk.Selection.Cast[1];
        long stale = desk.Revision;
        Do(desk, "cast", chosen);
        Assert.Throws<CampaignException>(() => desk.Act(stale, "cast", desk.Selection.Roster[0].Id));
        Assert.Throws<CampaignException>(() => desk.Act(desk.Revision, "cast", chosen + "," + chosen));
        Assert.Throws<CampaignException>(() => desk.Act(desk.Revision, "cast", "missing"));
        Assert.Throws<CampaignException>(() => desk.Act(desk.Revision, "group"));
        Do(desk, "talk", chosen);
        Assert.Equal(desk.Reception.Find(chosen).Scene, desk.Reception.Conversation.Scene);
        Do(desk, "skip");
        Assert.Equal(chosen, Assert.Single(NewLobby().Selection.Cast));
        Assert.Empty(desk.Story.Profiles);
    }

    [Fact]
    public void BrowsingSlotsAndChangingFreeDeckNeverSwitchStoryCharacter()
    {
        var first = NewStory("一号");
        var second = NewStory("二号");
        var desk = NewLobby();
        Do(desk, "enter");
        Assert.Equal(second, desk.Active!.Id);
        Do(desk, "profiles");
        Do(desk, "resume", first.ToString("N"));
        Do(desk, "back");
        Do(desk, "profiles");
        Do(desk, "back");
        Do(desk, "loadout");
        Do(desk, "choose", Pack.FreeDecks.Last().Id);
        Do(desk, "practice");
        Assert.Equal(5, desk.Hand.Count);
        Do(desk, "back");
        Do(desk, "arena");
        Do(desk, "back");
        var again = NewLobby();
        Assert.Equal(first, again.Active!.Id);
        Assert.Equal(Pack.Decks[0].Id, again.Active.DeckId);
        Assert.Equal(Pack.FreeDecks.Last().Id, again.Selection.Deck.Id);
        Assert.Equal(2, again.Story.Profiles.Length);
    }

    [Theory]
    [InlineData(EraGender.Male, "决斗者先生", "决斗者哥哥")]
    [InlineData(EraGender.Female, "决斗者女士", "决斗者姐姐")]
    [InlineData(EraGender.Futanari, "决斗者", "决斗者")]
    [InlineData(EraGender.Genderless, "决斗者", "决斗者")]
    public void AddressUsesProfileAndDoesNotInterpretCustomName(EraGender gender, string title, string sibling)
    {
        NewStory("初雪");
        var player = NewLobby().Active! with { Gender = gender };
        var pack = Pack with { Scenes = new Dictionary<string, StoryLine[]>
        {
            ["test"] = [new StoryLine("青夜", "{name}/{honorific}/{sibling}")]
        }};
        var reading = new Reading(pack);
        reading.Open("test");
        Assert.Equal($"{{sibling}}/{title}/{sibling}", reading.Render("{sibling}", player));
    }

    private Guid NewStory(string name)
    {
        var desk = NewLobby();
        Do(desk, "enter");
        Do(desk, "new");
        Do(desk, "skip");
        desk.Act(desk.Revision, "register", name, "female");
        Do(desk, "skip");
        Assert.Throws<CampaignException>(() => desk.Act(desk.Revision, "choose", Pack.FreeDecks[0].Id));
        Do(desk, "choose", Pack.Decks[0].Id);
        return desk.Story.Current!.Id;
    }

    private static void Do(FrontDesk desk, string action, string value = "") =>
        desk.Act(desk.Revision, action, value);
}
