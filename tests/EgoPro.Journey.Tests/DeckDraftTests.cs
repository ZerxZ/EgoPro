using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class DeckDraftTests : StarCityCase
{
    private static DeckDraft Open(Deck deck) => new(deck, Cards.All.Select(card =>
        new DraftCard(card.Id, card.Name, card.Limit, CardBook.IsExtra(card), card.AlsoCode)));

    [Fact]
    public void EveryPresetCanBeEditedWithoutChangingTheSourceOrPriorViews()
    {
        Assert.Equal(Cards.Count, Cards.All.Count());
        foreach (var deck in Pack.PlayDecks)
        {
            var draft = Open(deck);
            Assert.True(draft.CanPractice);
            Assert.False(draft.Dirty);
            var initial = draft.Main;
            int card = initial[0];
            draft.Source.Main[0] = 0;
            Assert.Equal(card, draft.Source.Main[0]);
            Assert.Null(draft.Move(card, "main", "side"));
            Assert.False(draft.CanPractice);
            Assert.Equal(card, Assert.Single(draft.Side));
            Assert.Equal(39, draft.Main.Count);
            Assert.Equal(40, initial.Count);
            Assert.Equal(deck.Main, initial);
            Assert.True(draft.Dirty);
            Assert.Null(draft.Edit("undo", 0, ""));
            Assert.Empty(draft.Side);
            Assert.False(draft.Dirty);
            Assert.Equal(deck.Main, draft.Main);
            Assert.Null(draft.Edit("redo", 0, ""));
            Assert.Equal("error.draft_zone", draft.Move(card, "side", "extra"));
            Assert.Equal("error.draft_card", draft.Move(1, "side", "main"));
            Assert.Equal(3, draft.Revision);
            Assert.Null(draft.Edit("reset", 0, ""));
            Assert.False(draft.Dirty);
            Assert.Null(draft.Edit("undo", 0, ""));
            Assert.True(draft.Dirty);
            Assert.Null(draft.Move(card, "side", "main"));
            Assert.True(draft.CanPractice);
            Assert.False(draft.CanRedo);
        }
    }

    [Fact]
    public void LimitsCountEachIdentityAndSharedNamesAcrossAllThreeZones()
    {
        var draft = Empty([
            new(90001001, "青璃", 1, false, 89631139), new(90001002, "青音", 1, false, 89631139),
            new(90001003, "青夜", 1, false, 89631139), new(89631139, "原名", 3, false, 0),
            new(90000001, " É ", 2, false, 0), new(90000002, "e\u0301", 3, true, 0),
            new(90000003, "禁止", 0, false, 0)
        ]);
        Assert.Null(draft.Edit("add", 90001001, "auto"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90001001, "side"));
        Assert.Null(draft.Edit("add", 90001002, "side"));
        Assert.Null(draft.Edit("add", 90001003, "main"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 89631139, "side"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90000003, "auto"));
        Assert.Null(draft.Edit("add", 90000001, "auto"));
        Assert.Null(draft.Edit("add", 90000001, "side"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90000001, "main"));
        Assert.Equal("error.draft_zone", draft.Edit("add", 90000002, "main"));
        Assert.Null(draft.Edit("add", 90000002, "auto"));
        Assert.Equal(90000002, Assert.Single(draft.Extra));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90000002, "side"));
        Assert.Equal(6, draft.Revision);
    }

    [Fact]
    public void YdkImportChecksTheEntireDraftBeforeReplacingHistory()
    {
        var draft = Open(Pack.Decks[0]);
        int main = draft.Main[0], extra = draft.Extra[0];
        string original = draft.ExportYdk();
        Assert.Null(draft.Move(extra, "extra", "side"));
        string changed = draft.ExportYdk();
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Equal("error.draft_ydk", draft.ImportYdk(""));
        Assert.Equal("error.draft_ydk", draft.ImportYdk(original + "invalid"));
        Assert.Equal("error.draft_ydk", draft.ImportYdk(original + "#main\n" + main));
        Assert.Equal("error.draft_card", draft.ImportYdk(original + "89999999"));
        Assert.Equal("error.draft_zone", draft.ImportYdk($"#main\n{extra}\n#extra\n{main}"));
        Assert.Equal("error.draft_limit", draft.ImportYdk($"#main\n{main}\n{main}\n{main}\n!side\n{main}"));
        Assert.Equal(2, draft.Revision);
        Assert.True(draft.CanRedo);
        Assert.Equal(original, draft.ExportYdk());
        Assert.Null(draft.ImportYdk("\uFEFF" + changed.Replace("\n", "\r\n")));
        Assert.Equal(changed, draft.ExportYdk());
        Assert.False(draft.CanRedo);
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Equal(original, draft.ExportYdk());
        Assert.False(draft.Dirty);
    }

    [Fact]
    public void FreePlayAllowsFortyToSixtyMainAndFifteenInEachOtherZone()
    {
        var draft = Empty(Enumerable.Range(1, 96).Select(i =>
            new DraftCard(i, $"Card {i}", 3, i > 80, 0)));
        for (int id = 1; id <= 60; id++)
        {
            Assert.Null(draft.Edit("add", id, "auto"));
            Assert.Equal(id >= 40, draft.CanPractice);
        }
        for (int i = 0; i < 15; i++)
        {
            Assert.Null(draft.Edit("add", 61 + i, "side"));
            Assert.Null(draft.Edit("add", 81 + i, "auto"));
        }
        Assert.Equal("error.draft_full", draft.Edit("add", 76, "auto"));
        Assert.Equal("error.draft_full", draft.Edit("add", 96, "auto"));
        Assert.Equal("error.draft_full", draft.Move(81, "extra", "side"));
        Assert.Equal("error.draft_full", draft.ImportYdk(draft.ExportYdk() + "76"));
        Assert.Equal(90, draft.Revision);
        for (int i = 0; i < 64; i++) Assert.Null(draft.Edit("undo", 0, ""));
        Assert.False(draft.CanUndo);
        Assert.Equal("error.draft_action", draft.Edit("undo", 0, ""));
        Assert.Equal(26, draft.Main.Count);
        Assert.Null(draft.Edit("remove", 1, "main"));
        Assert.False(draft.CanRedo);
        Assert.Equal("error.draft_card", draft.Edit("remove", 1, "main"));
        Assert.Null(draft.Edit("reset", 0, ""));
        Assert.Empty(draft.Main);
    }

    [Fact]
    public void EditingRepeatsAndPickupsKeepsTheExactCopyAndUndoOrder()
    {
        var draft = Empty(Enumerable.Range(1, 5).Select(id => new DraftCard(id, $"C{id}", 3, id == 5, 0, 5 - id)));
        Assert.Null(draft.ImportYdk("#main\n1\n2\n1\n3\n#extra\n5\n!side\n4"));
        Assert.Null(draft.Edit("duplicate", 1, "main", 2));
        Assert.Equal([1, 2, 1, 1, 3], draft.Main);
        Assert.Equal("error.draft_card", draft.Edit("remove", 1, "main", 1));
        Assert.Null(draft.Edit("remove", 1, "main", 3));
        Assert.Null(draft.Reorder("main", 3, 0));
        Assert.Equal([3, 1, 2, 1], draft.Main);
        Assert.Null(draft.Edit("sort", 0, ""));
        Assert.Equal([3, 2, 1, 1], draft.Main);
        foreach (var id in new[] { 1, 2, 5, 3 }) Assert.Null(draft.Edit("pickup", id, ""));
        Assert.Equal([2, 5, 3], draft.Pickups);
        Assert.Equal("error.draft_card", draft.Edit("pickup", 4, ""));
        var text = draft.ExportYdk();
        Assert.Null(draft.Move(5, "extra", "side"));
        Assert.Equal([2, 3], draft.Pickups);
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Equal(text, draft.ExportYdk());
        var link = draft.ExportYdke();
        Assert.Equal("error.draft_ydk", draft.ImportYdk("ydke://YQ==!!!"));
        Assert.Equal("error.draft_ydk", draft.ImportYdk(text+"#4"));
        Assert.Null(draft.ImportYdk(link));
        Assert.Empty(draft.Pickups);
        Assert.Equal(link, draft.ExportYdke());
        Assert.Null(draft.ImportYdk(text));
        Assert.Equal([2, 5, 3], draft.Pickups);
    }

    private static DeckDraft Empty(IEnumerable<DraftCard> pool) =>
        new(new Deck("draft", "试组", "", "", "", 0, [], [], []), pool);

    [Fact]
    public void ExtendedYdkWithEmptyPickupsAndCosmeticsImportsWithoutRelaxingLegality()
    {
        var starter = Pack.Decks[0];
        string body = "#created by MDPro3\n#main\n" + string.Join("\n", starter.Main) +
            "\n#extra\n" + string.Join("\n", starter.Extra) + "\n!side\n";
        string full = body +
            $"#pickup\n#{starter.Main[0]}\n#0\n#0\n" +
            "#case\n#1080001\n#protector\n#1070001\n#field\n#1090001\n" +
            "#grave\n#1100001\n#stand\n#1110001\n#mate\n#1000001\n##1080001\n###user_01\n";

        string decksDir = Path.Combine(ProfileRoot, "decks");
        Directory.CreateDirectory(decksDir);
        File.WriteAllText(Path.Combine(decksDir, "Sample.ydk"), full);
        var lobby = NewLobby();
        Assert.Equal(0, lobby.Workshop.Unavailable);
        var saved = Assert.Single(lobby.Workshop.Recipes, r => r.Local);
        Assert.Equal([starter.Main[0]], saved.Pickups);

        var draft = Open(starter);
        Assert.Null(draft.ImportYdk(full));
        Assert.Equal([starter.Main[0]], draft.Pickups);
        Assert.Null(draft.ImportYdk(body + "#pickup\n#0\n#0\n#0\n#case\n#0\n##\n###\n"));
        Assert.Empty(draft.Pickups);
        Assert.Null(draft.ImportYdk(body + $"#pickup\n#\n#{starter.Extra[0]}\n#0\n#case\n"));
        Assert.Equal([starter.Extra[0]], draft.Pickups);

        string malformed = $"\uFEFF#main\r\n\r\n{starter.Main[0]}\r\n!side\r\n#pickup\r\n#-1\r\n";
        Assert.Equal("error.draft_ydk", draft.ImportYdk(malformed, out int line));
        Assert.Equal(6, line);
        Assert.Equal([starter.Extra[0]], draft.Pickups);
        Assert.Equal("error.draft_ydk", draft.ImportYdk("ydke://?", out line));
        Assert.Equal(0, line);

        int sideOnly = Pack.Decks[1].Main.First(c => !starter.Main.Contains(c) && !starter.Extra.Contains(c));
        foreach (string bad in new[]
        {
            body + $"#pickup\n#{starter.Main[0]}\n#0\n#0\n#0\n",
            body + $"#pickup\n#{starter.Main[0]}\n#{starter.Main[0]}\n",
            $"#main\n{starter.Main[0]}\n!side\n{sideOnly}\n#pickup\n#{sideOnly}\n",
            body + "#pickup\n#-1\n",
            body + "#pickup\n#00\n",
            body + "#case\n#1080001\n#1080002\n",
            body + "#case\n1080001\n",
            body + "#case\n#-1\n",
            body + "#case\n#1080001\n#case\n#1080001\n",
            body + "#unknown\n#1\n",
            body + "####1080001\n",
            body + "##1080001\n#1080001\n",
            "#main\n0\n"
        })
            Assert.Equal("error.draft_ydk", draft.ImportYdk(bad));
    }
}
