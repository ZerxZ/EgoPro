using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LocalTrialTests : StarCityCase
{
    private const int Spell = 91000300;

    private static void AddLocalCard(FreeDecks library)
    {
        library.MountLocal([new CardData { Id = Spell, Name = "街角车站", Type = 2 }]);
        Assert.Null(library.Current!.Edit("add", Spell, "main"));
    }

    [Fact]
    public void FreeTrialOnlyUsesTheConfirmedActionAndNeverRegistersItsTemporaryId()
    {
        var desk = NewLobby();
        void Act(string action, string id = "") => desk.Act(desk.Revision, action, id);
        Act("enter");
        Act("loadout");
        Act("edit", Pack.Decks[0].Id);
        var draft = desk.Workshop.Current!;
        var selected = desk.Selection.Deck.Id;
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => Act("local_trial")).Key);
        AddLocalCard(desk.Workshop);
        Assert.Equal("error.external_export", Assert.Throws<CampaignException>(() => Act("duel")).Key);
        Assert.Null(draft.Edit("clear", 0, ""));
        Assert.Null(draft.Edit("add", Spell, "main"));
        Assert.Equal("error.draft_size", Assert.Throws<CampaignException>(() => Act("local_trial")).Key);
        Assert.False(desk.LocalTrial);
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Null(draft.Edit("undo", 0, ""));
        Act("local_trial");
        Assert.Equal(Area.Duel, desk.Area);
        Assert.True(desk.LocalTrial);
        Assert.False(desk.AutoChallenge);
        Assert.Null(desk.Borrowed);
        var trial = desk.TrialDeck!;
        Assert.Contains(Spell, trial.Main);
        Assert.Contains(trial, desk.DuelDecks);
        Assert.DoesNotContain(desk.Workshop.Playable, deck => deck.Id == trial.Id);
        Assert.Empty(desk.Arena.Select(["hayate", "shiori"], [trial.Id, selected]));
        Assert.Equal("error.intent", desk.Workshop.OpenImported(draft.Revision, "其他组", draft.ExportYdk()));
        Act("back");
        Assert.Equal(Area.Workshop, desk.Area);
        Assert.Same(draft, desk.Workshop.Current);
        Assert.False(desk.LocalTrial);
        Assert.Null(desk.TrialDeck);
        Assert.DoesNotContain(desk.DuelDecks, deck => deck.Id == trial.Id);
        Assert.Equal(selected, desk.Selection.Deck.Id);
        Act("local_trial");
        Assert.NotEqual(trial.Id, desk.TrialDeck!.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AChangedAliasOnlyBlocksItsOwnSlotRegardlessOfImportTiming(bool loadFirst)
    {
        Guid first = StartDay().Current!.Id, second = StartDay().Current!.Id;
        var unchanged = new CardData { Id = Spell + 1, Name = "渡口", Type = 2 };
        var original = new CardData { Id = Spell, Name = "车站", Type = 2 };
        var revised = new CardData { Id = Spell, Name = "车站", Type = 2, AlsoCode = Spell + 2 };
        var desk = NewLobby();
        void Act(string action, string id = "") => desk.Act(desk.Revision, action, id);
        void Edit(Guid owner)
        {
            Act("resume", owner.ToString("N"));
            Act("challenge");
            Act("personal_route");
            Act("edit_story");
        }
        Act("enter");
        Edit(first);
        desk.Workshop.MountLocal([original, unchanged]);
        var draft = desk.Workshop.Current!;
        Assert.Null(draft.Edit("add", Spell, "main"));
        Assert.Null(draft.Edit("add", unchanged.Id, "side"));
        Assert.Null(desk.Workshop.Edit(draft.Revision, "save", 0, "", ""));

        desk = NewLobby();
        Act("enter");
        if (loadFirst) desk.Workshop.MountLocal([revised, unchanged]);
        Edit(first);
        if (!loadFirst) desk.Workshop.MountLocal([revised, unchanged]);
        var restored = desk.Workshop.Current!;
        Assert.Equal(1, restored.Unavailable);
        Assert.NotNull(restored.MissingCard(Spell));
        Assert.Null(restored.MissingCard(unchanged.Id));
        Assert.False(desk.Workshop.Stock!.CanPlay);
        Act("back");
        Act("back");
        Act("back");
        Edit(second);
        Assert.Null(desk.Workshop.Current!.Edit("add", Spell, "main"));
        Assert.True(desk.Workshop.Stock!.CanPlay);
        desk.Workshop.ReplaceLocal([revised, unchanged]);
        Assert.Equal(1, restored.Unavailable);
    }

    [Fact]
    public void StoryEditorImportsWithoutChangingOwnersAndUsesItsSavedDeckAcrossReloads()
    {
        var player = StartDay().Current!;
        var desk = NewLobby();
        void Act(string action, string id = "") => desk.Act(desk.Revision, action, id);
        void EnterTable()
        {
            Act("resume", player.Id.ToString("N"));
            Act("challenge");
            Act("personal_route");
        }
        Act("enter");
        Act("loadout");
        Act("edit", player.DeckId);
        AddLocalCard(desk.Workshop);
        var free = desk.Workshop.Current!;
        Assert.Null(desk.Workshop.Edit(free.Revision, "save", 0, "", "共用配方"));
        Act("back");
        Act("back");
        EnterTable();
        Act("edit_story");
        var personal = desk.Workshop.Current!;
        Assert.Null(desk.Workshop.OpenImported(personal.Revision, "来源预组", free.ExportYdk()));
        Assert.True(personal.HasExternal && personal.Dirty);
        Assert.Throws<CampaignException>(() => Act("local_trial"));
        Assert.Null(personal.Edit("undo", 0, ""));
        Assert.False(personal.HasExternal);
        Assert.Null(desk.Workshop.Edit(personal.Revision, "open", 0, "", free.Source.Id));
        Assert.Same(personal, desk.Workshop.Current);
        Assert.Null(desk.Workshop.Edit(personal.Revision, "save", 0, "", ""));
        Assert.False(personal.Dirty);
        Assert.Contains(Spell, desk.Story.Current!.StoryDeck!.Main);
        Assert.Throws<CampaignException>(() => Act("duel"));
        Act("local_trial");
        Assert.True(desk.LocalTrial && desk.Borrowed!.Local);
        Assert.Equal(personal.Source.Id, desk.Borrowed!.Player.Id);
        Assert.Contains(Spell, desk.Borrowed.Player.Main);
        Act("back");
        Assert.Null(desk.Story.Current!.Challenge);
        Assert.False(desk.LocalTrial);
        Assert.False(free.Dirty);
        Act("back");
        Act("practice");
        Assert.Equal(personal.Source.Id, desk.Story.PracticeDeck.Id);
        Assert.Equal(personal.Main, desk.Story.PracticeDeck.Main);
        Assert.Equal(player.DeckId, desk.Story.ActiveDeck.Id);

        desk = NewLobby();
        Act("enter");
        EnterTable();
        Act("personal");
        Assert.True(desk.AutoChallenge && desk.Workshop.Personal);
        var restored = desk.Workshop.Current!;
        Assert.Equal(1, restored.Unavailable);
        Assert.False(desk.Workshop.Stock!.CanPlay);
        Assert.NotNull(restored.Edit("duplicate", Spell, "main"));
        Assert.Throws<CampaignException>(() => Act("local_trial"));
        var actual = new CardData { Id = Spell, Name = "街角车站", Type = 2 };
        desk.Workshop.MountLocal([actual]);
        Assert.Equal(0, restored.Unavailable);
        Assert.Equal(personal.Main, restored.Main);
        Assert.True(desk.Workshop.Stock!.CanPlay);
        Act("local_trial");
        desk.Borrowed!.Finish(Guid.NewGuid().ToString("N"), ChallengeOutcome.Win, 3);
        Act("back");
        Assert.True(desk.Story.Current!.Challenge is { PersonalWon: true, Local: true, Won: false });
        Assert.Contains(Spell, desk.Story.Current.StoryDeck!.Main);
        Assert.False(desk.LocalTrial);
    }
}
