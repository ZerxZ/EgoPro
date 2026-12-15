using System.Text.Json.Nodes;
using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class StoryDeckTests : StarCityCase
{
    private static string Session() => Guid.NewGuid().ToString("N");

    [Fact]
    public void MissingSideCopyCanBePlannedThenFilledFromASealedPackAndSaved()
    {
        // 每档只给一张不属于星钢开局的卡，任意抽取都能验证副卡组计数。
        var product = Pack.Booster! with
        {
            Size = 1, Common = [90000313], Rare = [90000316], Super = [90000319], Ultra = [90000317], Cover = 90000317
        };
        var pack = Pack with { StartingDp = 0, Booster = product };
        var player = new Campaign(pack, ProfileRoot).Create("一", EraGender.Male, "astral_mecha");
        var story = new Prologue(pack, Cards, ProfileRoot);
        Do(story, "resume", player.Id.ToString("N"));
        Do(story, "challenge");
        var table = story.Table!;
        var draft = table.EditPersonal();
        StoryStock Stock() => StoryStock.For(story.ActiveDeck, story.Current!, draft);
        Assert.Equal(3, Stock().Owned[90000301]);
        Assert.Equal(2, Stock().Owned[90000305]);
        Assert.Null(draft.Edit("add", 90000316, "side"));
        Assert.Equal(1, Stock().Missing[90000316]);
        Assert.False(Stock().CanPlay);
        Assert.Equal("error.story_missing", Assert.Throws<CampaignException>(() => table.SavePersonal(draft)).Key);
        Assert.Null(story.Current!.StoryDeck);
        table.Borrow();
        table.Active!.Finish(Session(), ChallengeOutcome.Win, 4);
        table.Return();
        Assert.Equal(1, Stock().Shortage);
        Do(story, "shop");
        Do(story, "unseal");
        Do(story, "open_pack");
        Do(story, "back");
        Do(story, "back");
        Assert.Same(table, story.Table);
        var pull = Assert.Single(story.Current.Inventory.Last!.Pulls);
        if (pull.Code != 90000316)
        {
            Assert.Null(draft.Edit("undo", 0, ""));
            Assert.Null(draft.Edit("add", pull.Code, "side"));
        }
        Assert.True(Stock().CanPlay);
        Assert.Null(draft.Edit("pickup", 90000301, ""));
        table.SavePersonal(draft);
        Assert.False(draft.Dirty);
        Assert.Equal(1, Stock().Owned[pull.Code]);
        Assert.DoesNotContain(pull.Code, Stock().AvailableFor(draft));
        Assert.Null(draft.Edit("remove", pull.Code, "side", 0));
        Assert.Contains(pull.Code, Stock().AvailableFor(draft));
        var other = new Prologue(pack, Cards, ProfileRoot);
        Do(other, "resume", player.Id.ToString("N"));
        Do(other, "challenge");
        var restored = other.Table!.EditPersonal();
        Assert.Equal(pull.Code, Assert.Single(restored.Side));
        Assert.Equal(90000301, restored.Cover);
        Assert.Equal(draft.Main, restored.Main);
        Assert.Equal(story.ActiveDeck.Main, other.ActiveDeck.Main);
        Assert.DoesNotContain(pull.Code, other.ActiveDeck.Main.Concat(other.ActiveDeck.Extra));
    }

    [Fact]
    public void EachRoutePaysOnlyItsOwnFirstWinAndLastResultKeepsItsOrigin()
    {
        var story = StartDay();
        Do(story, "challenge");
        var player = story.Current!;
        var task = Pack.Challenge!;
        var table = story.Table!;
        table.Borrow();
        table.Active!.Finish(Session(), ChallengeOutcome.Win, 2);
        table.Return();
        table.StartPersonal();
        var self = table.Active!;
        Assert.True(self.Personal);
        Assert.True(self.Matches(table.Personal.Id, table.Opponent.Id));
        Assert.False(self.Matches(table.Loan.Id, table.Opponent.Id));
        self.Finish(Session(), ChallengeOutcome.Loss, 3);
        table.Return();
        Assert.Throws<CampaignException>(() => self.Finish(Session(), ChallengeOutcome.Win, 2));
        var reload = NewGame();
        Do(reload, "resume", player.Id.ToString("N"));
        Assert.True(reload.Current!.Challenge is { Personal: true, Won: true, PersonalWon: false, Outcome: ChallengeOutcome.Loss });
        Do(reload, "challenge");
        table = reload.Table!;
        table.StartPersonal();
        var win = table.Active!;
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => win.Finish(Session(), ChallengeOutcome.Win, 4));
        Assert.True(win.NeedsSave);
        Assert.False(reload.Current.Challenge!.PersonalWon);
        win.Save();
        Assert.Equal(task.PersonalRewardDp, table.Earned);
        table.Return();
        table.StartPersonal();
        table.Active!.Finish(Session(), ChallengeOutcome.Win, 4);
        Assert.Equal(0, table.Earned);
        table.Return();
        table.Borrow();
        table.Active!.Finish(Session(), ChallengeOutcome.Draw, 5);
        table.Return();
        Assert.True(reload.Current.Challenge is { Personal: false, Won: true, PersonalWon: true });
        Assert.Equal(player.Dp + task.RewardDp + task.PersonalRewardDp, reload.Current.Dp);
        Assert.Equal(1, reload.Current.Inventory.Sealed);
    }

    private static DraftPool Mounted(params DraftCard[] local) =>
        new(Cards.All.Where(c => c.AddonId == null)
            .Select(c => new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode))
            .Concat(local));

    [Fact]
    public void MixedStoryDeckPersistsWithoutGrantingInventoryAndRequiresRealCardsForBattle()
    {
        var story = StartDay();
        Do(story, "challenge");
        var table = story.Table!;
        var player = story.Current!;
        var spell = new DraftCard(91000001, "本地卡名不写入档案", 2, false, 91000003, External: true);
        var fusion = new DraftCard(91000002, "远行机车", 3, true, 0, External: true);
        var pool = Mounted(spell, fusion);
        var draft = table.EditPersonal(pool);
        Assert.Null(draft.Edit("add", spell.Id, "main"));
        Assert.Null(draft.Edit("add", spell.Id, "side"));
        Assert.Equal("error.draft_limit", draft.Edit("add", spell.Id, "side"));
        Assert.Null(draft.Edit("add", fusion.Id, "extra"));
        Assert.Null(draft.Edit("pickup", fusion.Id, ""));
        var stock = StoryStock.For(story.ActiveDeck, player, draft);
        Assert.True(stock.CanPlay);
        Assert.False(stock.Owned.ContainsKey(spell.Id));
        Assert.Equal("error.external_export", Assert.Throws<CampaignException>(() => table.SavePersonal(draft)).Key);
        table.SavePersonal(draft, pool);
        var saved = draft.ExportYdk();
        Assert.Equal(2, story.Current!.StoryDeck!.External.Length);
        Assert.DoesNotContain(spell.Name, File.ReadAllText(Path.Combine(ProfileRoot, $"{player.Id:N}.json")));

        var reload = NewGame();
        Do(reload, "resume", player.Id.ToString("N"));
        Do(reload, "challenge");
        table = reload.Table!;
        var offline = table.EditPersonal();
        Assert.Equal(saved, offline.ExportYdk());
        Assert.Equal(fusion.Id, offline.Cover);
        Assert.Equal(3, StoryStock.For(reload.ActiveDeck, reload.Current!, offline).Shortage);
        Assert.Equal("error.external_export", Assert.Throws<CampaignException>(table.StartPersonal).Key);
        Assert.Throws<CampaignException>(() => table.SavePersonal(offline, table.PersonalPool));
        foreach (var other in new[] { Mounted(spell), Mounted(spell with { Limit = 3 }, fusion),
                     Mounted(spell with { AlsoCode = 0 }, fusion), Mounted(spell, fusion with { Extra = false }) })
            Assert.Equal("error.external_export", Assert.Throws<CampaignException>(() => table.StartPersonal(other)).Key);
        Assert.Null(table.Active);
        DeckDraft.ReplaceLocalPool([offline], table.PersonalPool, pool);
        Assert.True(StoryStock.For(reload.ActiveDeck, reload.Current!, offline).CanPlay);
        Assert.Equal(saved, table.EditPersonal(pool).ExportYdk());
        table.StartPersonal(pool);
        var round = table.Active!;
        Assert.True(round.Local && round.Personal);
        Assert.True(round.Matches(table.Personal.Id, player.RivalDecks[table.Task.RivalId]));
        Assert.Contains(spell.Id, round.Player.Main);
        Assert.Contains(fusion.Id, round.Player.Extra);
        round.Finish(Session(), ChallengeOutcome.Win, 5);
        Assert.Equal(table.Task.PersonalRewardDp, table.Earned);
        table.Return();
        Assert.True(reload.Current!.Challenge is { Personal: true, Local: true, PersonalWon: true, Won: false });
        Assert.Empty(reload.Current.Inventory.Cards);
        Assert.Equal(0, reload.Current.Inventory.Sealed);

        var removed = table.EditPersonal();
        Assert.Null(removed.Edit("remove", spell.Id, "side"));
        Assert.Null(removed.Edit("remove", spell.Id, "main"));
        Assert.Null(removed.Edit("remove", fusion.Id, "extra"));
        table.SavePersonal(removed);
        Assert.Empty(reload.Current.StoryDeck!.External);
        table.StartPersonal();
        Assert.False(table.Active!.Local);
        table.Active.Finish(Session(), ChallengeOutcome.Win, 3);
        Assert.Equal(0, table.Earned);
        Assert.Equal(player.Dp + table.Task.PersonalRewardDp, reload.Current!.Dp);
    }

    [Fact]
    public void ExternalRulesCannotDisguisePackageCardsOrForgeMissingCatalogEntries()
    {
        var story = StartDay();
        Do(story, "challenge");
        var table = story.Table!;
        var spell = new DraftCard(91000001, "远行车票", 3, false, 0, External: true);
        var pool = Mounted(spell);
        var draft = table.EditPersonal(pool);
        var owned = StoryStock.For(story.ActiveDeck, story.Current!, draft).Owned;
        int missing = Cards.All.First(c => c.AddonId == null && !owned.ContainsKey(c.Id) && c.Limit > 0).Id;
        Assert.Null(draft.Edit("add", spell.Id, "side"));
        Assert.Null(draft.Edit("add", missing, "side"));
        Assert.Equal("error.story_missing", Assert.Throws<CampaignException>(() => table.SavePersonal(draft, pool)).Key);
        Assert.Null(draft.Edit("remove", missing, "side"));
        table.SavePersonal(draft, pool);
        var id = story.Current!.Id;
        var path = Path.Combine(ProfileRoot, $"{id:N}.json");
        string original = File.ReadAllText(path);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            deck => deck.Remove("External"),
            deck => deck["External"]![0]!["Limit"] = 4,
            deck => deck["External"]![0]!["AlsoCode"] = -1,
            deck => deck["External"]![0]!["Id"] = 0,
            deck => deck["External"]![0]!["Id"] = 91000002,
            deck => { deck["Side"]![0] = missing; deck["External"]![0]!["Id"] = missing; }
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["StoryDeck"]!.AsObject());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() =>
                new Campaign(Pack, ProfileRoot, StreetTable.BuildPool(Cards)).Resume(id)).Key);
        }
    }

    [Fact]
    public void ZeroDpSelfRouteWorksWithoutOpeningPacksAndRejectsOtherPeoplesDrafts()
    {
        var pack = Pack with { StartingDp = 0, Challenge = Pack.Challenge! with { PersonalRewardDp = 75 } };
        var world = new Campaign(pack, ProfileRoot);
        var first = world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        var second = world.Create("夕", EraGender.Male, first.DeckId);
        var story = new Prologue(pack, Cards, ProfileRoot);
        Do(story, "resume", first.Id.ToString("N"));
        Do(story, "challenge");
        var table = story.Table!;
        var draft = table.EditPersonal();
        table.StartPersonal();
        Assert.Throws<CampaignException>(() => table.SavePersonal(draft));
        table.Active!.Finish(Session(), ChallengeOutcome.Win, 3);
        table.Return();
        Assert.Equal(75, story.Current!.Dp);
        Assert.Equal(0, story.Current.Inventory.Sealed);
        Assert.True(story.Current.Challenge is { PersonalWon: true, Won: false });
        var another = new Prologue(pack, Cards, ProfileRoot);
        Do(another, "resume", second.Id.ToString("N"));
        Do(another, "challenge");
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => another.Table!.SavePersonal(draft)).Key);
        Assert.Null(another.Current!.StoryDeck);
        Assert.Equal(0, another.Current.Dp);
    }

    [Fact]
    public void SaveAndLoadValidateOriginalZoneAndCombinedOwnedCount()
    {
        var story = StartDay();
        Do(story, "challenge");
        var table = story.Table!;
        var draft = table.EditPersonal();
        int code = draft.Main[0];
        Assert.Null(draft.Move(code, "main", "side"));
        Assert.Equal("error.draft_size", Assert.Throws<CampaignException>(() => table.SavePersonal(draft)).Key);
        Assert.Null(draft.Edit("undo", 0, ""));
        Assert.Null(draft.Reorder("main", 0, 39));
        var id = story.Current!.Id;
        var path = Path.Combine(ProfileRoot, $"{id:N}.json");
        using (File.Open(path + ".lock", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => table.SavePersonal(draft));
        Assert.True(draft.Dirty);
        Assert.Null(story.Current.StoryDeck);
        table.SavePersonal(draft);
        var original = File.ReadAllText(path);
        int scarce = draft.Main.First(card => draft.Main.Count(x => x == card) < 3);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            deck => deck["Main"]![0] = draft.Extra[0],
            deck => deck["Side"] = new JsonArray(scarce),
            deck => deck["Pickups"] = new JsonArray(-1),
            deck => deck.Remove("Extra")
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["StoryDeck"]!.AsObject());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() =>
                new Campaign(Pack, ProfileRoot, StreetTable.BuildPool(Cards)).Resume(id)).Key);
        }
    }
}
