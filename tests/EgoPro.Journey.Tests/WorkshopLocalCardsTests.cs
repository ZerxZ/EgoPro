using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class WorkshopLocalCardsTests : StarCityCase
{
    private const int Monster = 90081001, Fusion = 90081002, Spell = 90081003;

    private static CardData[] LocalSet() =>
    [
        new() { Id = Spell, Name = "街角车站", Type = 2 },
        new() { Id = Fusion, Name = "远行机车", Type = 0x61 },
        new() { Id = Monster, Name = "启程旅客", Type = 0x11, Level = 12 }
    ];

    private FrontDesk EnterWorkshop()
    {
        var lobby = NewLobby();
        lobby.Act(lobby.Revision, "enter");
        lobby.Act(lobby.Revision, "loadout");
        lobby.Act(lobby.Revision, "edit", Pack.Decks[0].Id);
        return lobby;
    }

    [Fact]
    public void MountAddsToAllDraftsWithoutReplacingPackageCardsHistoryOrTables()
    {
        var library = EnterWorkshop().Workshop;
        var first = library.Current!;
        var original = first.ExportYdk();
        var collision = new CardData { Id = first.Main[0], Name = "外部同号", Type = 4 };
        Assert.Null(library.Edit(first.Revision, "limit_import", 0, "", $"!临时表\n{Spell} 1"));
        Assert.Null(first.Move(first.Main[0], "main", "side"));
        var changed = first.ExportYdk();
        Assert.Null(library.Edit(first.Revision, "open", 0, "", Pack.Decks[1].Id));
        var second = library.Current!;
        var ticket = second.Revision;
        Assert.Throws<InvalidDataException>(() => library.MountLocal([collision]));
        Assert.Empty(library.LocalCards);
        Assert.Equal(ticket, second.Revision);

        library.MountLocal([collision, .. LocalSet()]);
        Assert.Equal([Monster, Fusion, Spell], library.LocalCards.Select(c => c.Id));
        Assert.Null(library.LocalCard(collision.Id));
        Assert.Equal("远行机车", library.LocalCard(Fusion)!.Name);
        Assert.False(Cards.Contains(Fusion));
        Assert.Throws<InvalidOperationException>(() => library.MountLocal(LocalSet()));
        Assert.Equal("error.stale", library.Edit(ticket, "add", Monster, "auto", ""));
        Assert.Null(second.Edit("add", Monster, "auto"));
        Assert.Equal(Monster, second.Main[0]);
        Assert.Null(library.Edit(second.Revision, "open", 0, "", Pack.Decks[0].Id));
        Assert.Same(first, library.Current);
        Assert.Equal(changed, first.ExportYdk());
        Assert.Null(first.Edit("undo", 0, ""));
        Assert.Equal(original, first.ExportYdk());
        Assert.False(first.Dirty);
        Assert.Equal(1, first.EffectiveLimits[Spell]);
        Assert.Null(first.Edit("add", Spell, "side"));
        Assert.Equal("error.draft_limit", first.Edit("add", Spell, "main"));
    }

    [Fact]
    public void ReplacementChecksInactiveRedoAndCoverBeforeChangingAnyDraft()
    {
        var library = EnterWorkshop().Workshop;
        var first = library.Current!;
        library.MountLocal(LocalSet());
        var old = library.LocalCards;
        Assert.Null(library.Edit(first.Revision, "open", 0, "", Pack.Decks[1].Id));
        var second = library.Current!;
        Assert.Null(library.Edit(second.Revision, "limit_import", 0, "", $"!练习赛\n{Fusion} 1"));
        Assert.Null(second.Edit("add", Fusion, "auto"));
        Assert.Null(second.Edit("pickup", Fusion, ""));
        Assert.Null(second.Edit("undo", 0, ""));
        Assert.Null(second.Edit("undo", 0, ""));
        Assert.False(second.HasExternal);
        Assert.Null(library.Edit(second.Revision, "open", 0, "", Pack.Decks[0].Id));
        var tickets = (first.Revision, second.Revision);

        Assert.Throws<InvalidOperationException>(() => library.ReplaceLocal([]));
        foreach (var incompatible in new CardData[]
        {
            new() { Id = Fusion, Name = "远行机车", Type = 0x11 },
            new() { Id = Fusion, Name = "同号新卡", Type = 0x61 },
            new() { Id = Fusion, Name = "远行机车", Type = 0x61, AlsoCode = Spell },
            new() { Id = Fusion, Name = "远行机车", Type = 0x61, Limit = 2 }
        })
            Assert.Throws<InvalidOperationException>(() => library.ReplaceLocal([incompatible]));
        Assert.Equal(tickets, (first.Revision, second.Revision));
        Assert.Same(old, library.LocalCards);
        Assert.Same(first, library.Current);
        Assert.True(second.CanRedo);

        var preferred = new CardData { Id = Fusion, Name = " 远行机车 ", Type = 0x61, Atk = 2800 };
        library.ReplaceLocal([preferred, LocalSet()[1]]);
        Assert.Same(preferred, Assert.Single(library.LocalCards));
        Assert.Null(library.LocalCard(Spell));
        Assert.Empty(first.EffectiveLimits);
        Assert.Equal(1, second.EffectiveLimits[Fusion]);
        Assert.Null(second.Edit("redo", 0, ""));
        Assert.Null(second.Edit("redo", 0, ""));
        Assert.Equal(Fusion, second.Cover);
        Assert.Equal("error.draft_limit", second.Edit("add", Fusion, "side"));
    }

    [Fact]
    public void EmptyReplacementUnloadsOnlyAfterTheLastReferenceLeavesHistory()
    {
        var library = EnterWorkshop().Workshop;
        var draft = library.Current!;
        library.MountLocal(LocalSet());
        Assert.Null(draft.Edit("add", Spell, "side"));
        Assert.Null(draft.Edit("remove", Spell, "side"));
        Assert.False(draft.HasExternal);
        Assert.Throws<InvalidOperationException>(() => library.ReplaceLocal([]));
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Null(draft.Move(draft.Main[0], "main", "side"));
        var edited = draft.ExportYdk();
        var ticket = draft.Revision;
        var collision = new CardData { Id = draft.Main[0], Name = "外部同号", Type = 4 };
        Assert.Throws<InvalidDataException>(() => library.ReplaceLocal([collision]));
        Assert.Equal(ticket, draft.Revision);
        library.ReplaceLocal([]);
        Assert.Empty(library.LocalCards);
        Assert.Equal(ticket + 1, draft.Revision);
        Assert.Equal(edited, draft.ExportYdk());
        Assert.Equal("error.draft_card", draft.Edit("add", Spell, "side"));
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.False(draft.Dirty);
    }

    [Fact]
    public void EvenSideOnlyLocalCardsRequireExportAndNeverEnterPersonalRecipesOrRooms()
    {
        var lobby = EnterWorkshop();
        var library = lobby.Workshop;
        var draft = library.Current!;
        var original = draft.ExportYdk();
        library.MountLocal(LocalSet());
        Assert.Null(draft.Edit("add", Spell, "side"));
        Assert.True(draft.HasExternal);
        Assert.False(draft.CanPractice);
        Assert.Equal("error.external_export", library.Edit(draft.Revision, "save", 0, "", "临时混合组"));
        Assert.Equal("error.external_export", Assert.Throws<CampaignException>(() => library.Draw()).Key);
        Assert.Equal("error.external_export", Assert.Throws<CampaignException>(() => lobby.Act(lobby.Revision, "duel")).Key);
        Assert.Null(lobby.TrialDeck);
        Assert.DoesNotContain(library.Recipes, r => r.Local);

        Assert.Null(draft.Edit("add", Fusion, "auto"));
        Assert.Contains(Fusion, draft.Extra);
        Assert.Null(draft.Edit("add", Monster, "auto"));
        var mixed = draft.ExportYdk();
        var link = draft.ExportYdke();
        Assert.Null(draft.Edit("reset", 0, ""));
        Assert.True(draft.CanPractice);
        Assert.Equal(original, draft.ExportYdk());
        Assert.Null(library.Edit(draft.Revision, "new", 0, "", ""));
        var blank = library.Current!;
        Assert.Null(blank.ImportYdk(link));
        Assert.Equal(mixed, blank.ExportYdk());
        Assert.True(blank.HasExternal);

        var next = EnterWorkshop().Workshop;
        Assert.Empty(next.LocalCards);
        Assert.Equal(0, next.Unavailable);
        Assert.Equal("error.draft_card", next.Current!.ImportYdk(mixed));
        Assert.Equal(original, next.Current.ExportYdk());
        next.MountLocal(LocalSet());
        Assert.Null(next.Current.ImportYdk(mixed));
        Assert.Equal(link, next.Current.ExportYdke());
    }
}
