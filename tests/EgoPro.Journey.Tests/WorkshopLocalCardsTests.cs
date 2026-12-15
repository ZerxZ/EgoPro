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

    [Fact]
    public void ClientLibraryKeepsIndependentDraftsAndNeverEquipsTheOriginal()
    {
        var lobby = EnterWorkshop();
        var decks = lobby.Workshop;
        var equipped = lobby.Selection.Deck.Id;
        decks.MountLocal(LocalSet());
        lobby.Act(lobby.Revision, "back");
        lobby.Act(lobby.Revision, "new_deck");
        var blank = decks.Current!;
        Assert.Null(blank.Edit("add", Cards.All.First(c => c.Limit > 0).Id, "auto"));
        lobby.Act(lobby.Revision, "back");
        const string first = "client:ygopro:one", second = "client:ygopro2:two";
        var ydk = $"#main\n{Monster}\n#extra\n{Fusion}\n!side\n{Spell}\n";
        var page = lobby.Revision;
        lobby.OpenClientDeck(page, first, "远行", ydk);
        var copy = decks.Current!;
        Assert.False(copy.Dirty);
        Assert.Equal([Spell], copy.Side);
        Assert.Null(copy.Edit("remove", Monster, "main"));
        lobby.Act(lobby.Revision, "back");
        Assert.Throws<CampaignException>(() => lobby.OpenClientDeck(page, second, "远行", ydk));
        lobby.OpenClientDeck(lobby.Revision, second, "远行", ydk);
        Assert.Equal([Monster], decks.Current!.Main);
        Assert.False(decks.Current.Dirty);
        lobby.Act(lobby.Revision, "back");
        lobby.OpenClientDeck(lobby.Revision, first, "远行", ydk);
        Assert.Same(copy, decks.Current);
        Assert.Empty(copy.Main);
        Assert.Null(decks.Edit(copy.Revision, "save", 0, "", "我的旅程"));
        Assert.Empty(decks.ClientDrafts);
        Assert.True(decks.IsLocal("local:我的旅程"));
        lobby.Act(lobby.Revision, "back");
        Assert.DoesNotContain(decks.Playable, d => d.Id == first || d.Id == second);
        Assert.Equal(equipped, lobby.Selection.Deck.Id);
        lobby.Act(lobby.Revision, "new_deck");
        Assert.Same(blank, decks.Current);
        Assert.True(blank.Dirty);
    }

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
    public void EvenSideOnlyExternalCardsMayDrawButNeverEnterNativeRooms()
    {
        var lobby = EnterWorkshop();
        var library = lobby.Workshop;
        var draft = library.Current!;
        var original = draft.ExportYdk();
        library.MountLocal(LocalSet());
        Assert.Null(draft.Edit("add", Spell, "side"));
        Assert.True(draft.HasExternal);
        Assert.False(draft.CanPractice);
        Assert.True(draft.CanDraw);
        Assert.All(library.Draw(), id => Assert.DoesNotContain(id, draft.Side));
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

    [Fact]
    public void MissingLibraryPreservesRecipeAndMountRevalidatesAllZonesAndCover()
    {
        const string title = "远行";
        var lobby = EnterWorkshop();
        var library = lobby.Workshop;
        var draft = library.Current!;
        library.MountLocal(LocalSet());
        Assert.Null(draft.Edit("add", Spell, "side"));
        Assert.Null(library.Edit(draft.Revision, "save", 0, "", title));
        var id = draft.Source.Id;
        var sideOnly = Assert.Single(library.Recipes, r => r.Local);
        Assert.True(sideOnly.External);
        Assert.False(sideOnly.Playable);
        Assert.DoesNotContain(lobby.DuelDecks, deck => deck.Id == id);
        Assert.Null(draft.Edit("add", Monster, "auto"));
        Assert.Null(draft.Edit("add", Fusion, "auto"));
        Assert.Null(draft.Edit("pickup", Fusion, ""));
        Assert.Null(library.Edit(draft.Revision, "save", 0, "", title));
        var path = Path.Combine(ProfileRoot, "decks", title + ".ydk");
        var saved = File.ReadAllText(path);
        Assert.Equal(draft.ExportYdk(), saved);
        Assert.DoesNotContain("远行机车", saved);
        Assert.False(draft.Dirty);

        var other = EnterWorkshop();
        var next = other.Workshop;
        var active = next.Current!;
        Assert.Equal(1, next.Unavailable);
        Assert.DoesNotContain(next.Recipes, r => r.Local);
        Assert.Equal("error.recipe_exists", next.Edit(active.Revision, "save", 0, "", title));
        Assert.Equal(saved, File.ReadAllText(path));
        next.MountLocal(LocalSet());
        Assert.Equal(0, next.Unavailable);
        Assert.Equal(Fusion, Assert.Single(next.Recipes, r => r.External).Deck.Cover);
        next.ReplaceLocal(LocalSet().Where(c => c.Id != Spell).ToArray());
        Assert.Equal(1, next.Unavailable);
        Assert.DoesNotContain(next.Recipes, r => r.External);
        next.ReplaceLocal(LocalSet());
        Assert.Equal(0, next.Unavailable);
        Assert.Null(next.Edit(active.Revision, "open", 0, "", id));
        Assert.Equal(saved, next.Current!.ExportYdk());
        Assert.Throws<InvalidOperationException>(() => next.ReplaceLocal([]));
        Assert.Equal(saved, next.Current.ExportYdk());
        Assert.Equal(5, next.Draw().Count);
        Assert.DoesNotContain(other.DuelDecks, deck => deck.Id == id);
        Assert.Empty(other.Arena.Select(["hayate", "shiori"], [id, id]));
        other.Act(other.Revision, "back");
        Assert.Equal("error.deck", Assert.Throws<CampaignException>(() => other.Act(other.Revision, "choose", id)).Key);
    }

    [Fact]
    public void ExternalImportIsAnIsolatedUnsavedDraftAndKeepsTheOriginalWhenBusyOrInvalid()
    {
        var library = EnterWorkshop().Workshop;
        var source = library.Current!;
        var cards = Enumerable.Range(91000001, 40)
            .Select(id => new CardData { Id = id, Name = $"独立卡 {id}", Type = 0x11 }).ToArray();
        var ydk = "#main\n" + string.Join('\n', cards.Select(c => c.Id)) + "\n#extra\n!side\n";
        Assert.Equal("error.draft_card", library.OpenImported(source.Revision, "旅途", ydk));
        library.MountLocal(cards);
        Assert.Null(source.Edit("clear", 0, ""));
        Assert.Equal("error.recipe_name", library.OpenImported(source.Revision, "../bad", ydk));
        Assert.Equal("error.draft_ydk", library.OpenImported(source.Revision, "旅途", "bad"));
        Assert.Same(source, library.Current);
        Assert.Null(library.OpenImported(source.Revision, "旅途", ydk));
        var imported = library.Current!;
        Assert.Equal("旅途", imported.Source.Name);
        Assert.True(imported.Dirty);
        Assert.True(imported.CanDraw);
        Assert.False(imported.CanPractice);
        Assert.All(library.Draw(), code => Assert.Contains(code, imported.Main));
        Assert.DoesNotContain(library.Recipes, entry => entry.Local);
        Assert.Equal("error.stale", library.OpenImported(source.Revision, "另一副", ydk));
        Assert.Equal("error.blank_busy", library.OpenImported(imported.Revision, "另一副", ydk));
        Assert.Null(library.Edit(imported.Revision, "open", 0, "", source.Source.Id));
        Assert.Same(source, library.Current);
        Assert.True(source.Dirty);
        Assert.Empty(source.Main);
        Assert.Equal("error.blank_busy", library.OpenImported(source.Revision, "另一副", ydk));
        Assert.Null(library.Edit(source.Revision, "new", 0, "", ""));
        Assert.Same(imported, library.Current);
        Assert.Null(imported.Edit("reset", 0, ""));
        Assert.False(imported.Dirty);
        Assert.Null(library.OpenImported(imported.Revision, "另一副", ydk));
        var replacement = library.Current!;
        Assert.Null(library.Edit(replacement.Revision, "save", 0, "", replacement.Source.Name));
        Assert.False(library.HasChanges("blank"));
        Assert.True(Assert.Single(library.Recipes, r => r.Local).External);
    }
}
