using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class WorkshopLimitsTests : StarCityCase
{
    [Fact]
    public void ReadOnlyLocalFileIsOptionalAndInvalidUtf8DoesNotBreakTheLibrary()
    {
        var directory = Directory.CreateDirectory(Path.Combine(ProfileRoot, "decks"));
        string path = Path.Combine(directory.FullName, "lflist.conf");
        Assert.False(NewLobby().Workshop.Tables.FileError);
        const string text = "!冬季\n90079999 1\n!春季\n90079998 0";
        File.WriteAllText(path, text);
        var library = NewLobby().Workshop;
        Assert.Equal(["冬季", "春季"], library.Tables.Names);
        Assert.Equal(text, File.ReadAllText(path));
        File.WriteAllBytes(path, [0xff, 0x80]);
        var broken = NewLobby().Workshop;
        Assert.True(broken.Tables.FileError);
        Assert.Empty(broken.Tables.Names);
        Assert.Equal(library.Playable.Length, broken.Playable.Length);
        Assert.Equal(["冬季", "春季"], library.Tables.Names);
    }

    [Fact]
    public void TableSwitchIsPerDraftAndAnIllegalDeckCanBeRepairedWithoutLosingHistory()
    {
        var lobby = NewLobby();
        var first = Pack.Decks[0];
        lobby.Act(lobby.Revision, "enter");
        lobby.Act(lobby.Revision, "loadout");
        lobby.Act(lobby.Revision, "edit", first.Id);
        var editor = lobby.Workshop;
        var draft = editor.Current!;
        var original = draft.ExportYdk();
        int id = draft.Main.GroupBy(i => i).First(g => g.Count() >= 2).Key;
        string? Edit(string action, int code = 0, string text = "") =>
            editor.Edit(editor.Current!.Revision, action, code, "", text);

        Assert.Null(Edit("limit_import", text: $"!冬季\n{id} 0\n90079999 1\n!春季\n{id} 3"));
        Assert.Equal("冬季", draft.Table!.Name);
        Assert.Equal("error.stale", editor.Edit(0, "limit_select", 0, "", ""));
        Assert.False(draft.CanPractice);
        Assert.False(draft.CanUndo);
        Assert.False(draft.Dirty);
        Assert.Equal(original, draft.ExportYdk());
        Assert.Equal("error.rules_conflict", Edit("save", text: "超限"));
        Assert.Equal("error.rules_conflict", Assert.Throws<CampaignException>(() =>
            lobby.Act(lobby.Revision, "duel")).Key);
        Assert.Equal(Area.Workshop, lobby.Area);
        Assert.Contains(new LimitRow(90079999, 1, 0), draft.ReadLimits());
        long revision = draft.Revision;
        Assert.Equal("error.rules_invalid", Edit("limit_import", text: "!夏\n90079999 1\n!坏表\nXXX"));
        Assert.Equal("error.rules_duplicate", Edit("limit_import", text: "!秋\n90079999 1\n!冬季\n90079999 2"));
        Assert.Equal("error.draft_limit", Edit("import", text: original));
        Assert.Equal(revision, draft.Revision);
        Assert.Equal(["冬季", "春季"], editor.Tables.Names);
        Assert.Null(Edit("open", text: Pack.Decks[1].Id));
        Assert.Null(editor.Current!.Table);
        Assert.Null(Edit("open", text: first.Id));
        Assert.Same(draft, editor.Current);
        Assert.Equal("冬季", draft.Table.Name);
        while (draft.Main.Contains(id)) Assert.Null(draft.Edit("remove", id, "main"));
        Assert.Equal(0, draft.Violations);
        Assert.Equal("error.draft_limit", draft.Edit("add", id, "side"));
        Assert.Null(Edit("undo"));
        Assert.Equal(1, draft.Violations);
        Assert.Null(Edit("limit_select", 0));
        Assert.True(draft.CanRedo);
        Assert.Equal(0, draft.Violations);
        Assert.Null(Edit("import", text: original));
        Assert.True(draft.CanPractice);
        Assert.Equal(40, first.Main.Length);
    }

    [Fact]
    public void AlternatePrintsShareTheStrictestLimitAndAnAliasInTheGroupCountsOnlyOnce()
    {
        var draft = new DeckDraft(new Deck("mock", "试组", "", "", "", 0, [], [], []), [
            new(90071001, "云", 3, false, 90071002), new(90071002, "云", 3, false, 0),
            new(90071003, "云", 3, false, 90071004), new(90071004, "雨", 3, false, 0)
        ]);
        draft.SelectTable(LimitTable.Parse("!异画\n90071001 3\n90071002 2\n90071004 1")[0]);
        Assert.Null(draft.Edit("add", 90071001, "main"));
        Assert.Null(draft.CheckAddition(90071003, true));
        Assert.Null(draft.Edit("add", 90071003, "side"));
        Assert.Equal([90071001, 90071002, 90071003, 90071004], draft.BlockedCards.Order());
        Assert.Equal("error.draft_limit", draft.CheckAddition(90071002, false));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90071004, "main"));
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Empty(draft.BlockedCards);
    }

    [Fact]
    public void WhitelistCountsSharedNamesAndAliasesAcrossZonesWithoutInventingMissingCards()
    {
        var draft = new DeckDraft(new Deck("mock", "试组", "", "", "", 0, [], [], []), [
            new(90070001, "云", 1, false, 90070999), new(90070002, "霞", 1, false, 90070999),
            new(90070003, "É", 3, true, 0), new(90070004, "e\u0301", 3, false, 0),
            new(90070005, "雨", 3, false, 0), new(90070006, "雪", 3, false, 0)
        ]);
        Assert.Null(draft.Edit("add", 90070005, "side"));
        draft.SelectTable(LimitTable.Parse("!邀请赛\n$whitelist\n90070999 1\n90070001 3\n90070003 1")[0]);
        Assert.Contains(new LimitRow(90070005, 0, 1), draft.ReadLimits());
        Assert.DoesNotContain(draft.ReadLimits(), row => row.Id == 90070006);
        Assert.Null(draft.Edit("remove", 90070005, "side"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90070006, "main"));
        Assert.Null(draft.Edit("add", 90070001, "main"));
        Assert.Contains(new LimitRow(90070999, 1, 1), draft.ReadLimits());
        Assert.Contains(90070002, draft.BlockedCards);
        Assert.Equal("error.draft_limit", draft.Edit("add", 90070002, "side"));
        Assert.Null(draft.Edit("add", 90070004, "main"));
        Assert.Equal("error.draft_limit", draft.Edit("add", 90070003, "extra"));
        draft.SelectTable(LimitTable.Parse("!普通\n90070001 3")[0]);
        Assert.Equal(1, draft.EffectiveLimits[90070001]);
        Assert.Equal("error.draft_limit", draft.Edit("add", 90070001, "side"));
    }
}
