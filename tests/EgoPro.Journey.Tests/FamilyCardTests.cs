using System.Text.Json.Nodes;
using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyCardTests : StarCityCase
{
    private static StoryPack Priced() => Pack with
    {
        SinglePrices = Pack.BaseCardCodes.Select(code => new SinglePrice(code, "N", 20, 2)).ToArray()
    };

    private static DraftPool Mounted(params DraftCard[] local) =>
        new(Cards.All.Where(c => c.AddonId == null)
            .Select(c => new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode))
            .Concat(local));

    [Fact]
    public void FirstCardAppearsOnlyWithLifeHidesHandWhenAwayAndNeverAltersActions()
    {
        var unstarted = StartDay();
        Assert.Null(unstarted.Family!.FirstCard);
        Reject(unstarted, "intent", "family_act", $"first_card|{Pack.Decks[0].Main[0]}|art");
        AdvanceToDay(unstarted, 10);
        Assert.Null(unstarted.Family!.FirstCard);
        Reject(unstarted, "intent", "family_act", $"first_card|{Pack.Decks[0].Main[0]}|art");
        Assert.Null(unstarted.Current!.Family);

        var game = StartDay();
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|小满|爸爸");
        Assert.Null(game.Family!.FirstCard);
        Do(game, "home_walk", "kitchen");
        Reject(game, "intent", "family_act", $"first_card|{Pack.Decks[0].Main[0]}|art");

        Do(game, "family_act", "draw");
        while (game.Current!.Day < 7)
        {
            Assert.Null(game.Family!.FirstCard);
            Sleep(game);
        }
        Assert.Equal(7, game.Current.Day);
        Assert.Null(game.Family!.FirstCard);
        Do(game, "home_walk", "kitchen");
        Reject(game, "intent", "family_act", $"first_card|{Pack.Decks[0].Main[0]}|art");

        // Day 8（第二周周一 09:00）：刚醒在 bedroom，未与女儿（kitchen）同室，隐藏预抽手牌且不可确认。
        Sleep(game);
        Assert.Equal(8, game.Current.Day);
        string id = game.Current.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] beforeInspect = File.ReadAllBytes(path);

        var away = game.Family!.FirstCard;
        Assert.NotNull(away);
        Assert.Empty(away!.Hand);
        Assert.Equal((0, "art", "", 0, true, false),
            (away.Code, away.Reason, away.Reply, away.Day, away.Starter, away.CanShare));
        Assert.Empty(game.Family.Actions);
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));

        // 走进厨房同室后：展示 5 种互不相同的初始主卡号及女儿选定的 Code，Family.Actions 保持原有报文。
        Do(game, "home_walk", "kitchen");
        var here = game.Family!.FirstCard!;
        Assert.True(here.CanShare);
        Assert.True(here.Starter);
        Assert.Equal(5, here.Hand.Count);
        Assert.Equal(5, here.Hand.Distinct().Count());
        Assert.All(here.Hand, code => Assert.Contains(code, game.ActiveDeck.Main));
        Assert.Contains(here.Code, here.Hand);
        Assert.Equal(("art", "", 0), (here.Reason, here.Reply, here.Day));
        Assert.Equal(["join_art", "join_play"], game.Family.Actions);

        // 重复查看、切房再返回，预览结果稳定且不提前写档。
        int expectedCode = here.Code;
        int[] expectedHand = [.. here.Hand];
        Do(game, "home_walk", "lounge");
        Assert.False(game.Family!.FirstCard!.CanShare);
        Assert.Empty(game.Family.FirstCard.Hand);
        Assert.Equal(0, game.Family.FirstCard.Code);
        Reject(game, "not_here", "family_act", $"first_card|{expectedCode}|art");

        Do(game, "home_walk", "kitchen");
        Assert.Equal(expectedHand, game.Family!.FirstCard!.Hand);
        Assert.Equal(expectedCode, game.Family.FirstCard.Code);

        // 工作日 14:00 女儿在 school，任何房间均不可确认且不展示预抽卡号。
        Do(game, "district_wait");
        Assert.Equal("school", game.Family!.Life!.Location);
        Assert.False(game.Family.FirstCard!.CanShare);
        Assert.Empty(game.Family.FirstCard.Hand);
        Assert.Equal(0, game.Family.FirstCard.Code);
        Reject(game, "not_here", "family_act", $"first_card|{expectedCode}|art");
    }

    [Fact]
    public void SavedStoryDeckPrefersPackageMainCardsIgnoresExternalAndFallsBackToStarterWhenAllExternal()
    {
        var pack = Priced();
        var game = StartDay(pack);
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 8);
        Do(game, "home_walk", "kitchen");

        var starterPreview = game.Family!.FirstCard!;
        Assert.True(starterPreview.Starter);
        Assert.Equal(5, starterPreview.Hand.Count);

        // 购入一张不属于当前初始牌组的包内主卡。
        int extraMain = Cards.All.First(c => c.AddonId == null && !CardBook.IsExtra(c) &&
            !game.ActiveDeck.Main.Contains(c.Id)).Id;
        Do(game, "shop");
        Do(game, "singles");
        Do(game, "single_buy", $"3:{extraMain}");
        Do(game, "single_confirm");
        Do(game, "back");
        Do(game, "back");

        // 准备 14 种外部主卡（共可放 42 张）与 1 种外部额外卡。
        var locals = Enumerable.Range(1, 14)
            .Select(i => new DraftCard(91000100 + i, $"测试外部主卡{i}", 3, false, 0, External: true))
            .ToArray();
        var localExtra = new DraftCard(91000201, "测试外部融合", 3, true, 0, External: true);
        var pool = Mounted([.. locals, localExtra]);

        // 场景 A：主卡组仅含 2 种包内卡（4 张）+ 36 张外部卡 → 忽略外部卡，Starter=false，Hand 仅含这 2 种卡号。
        int starterCard = game.ActiveDeck.Main[0];
        SaveCustomDeck(game, pool, [extraMain, extraMain, starterCard, starterCard, .. Expand(locals, 36)],
            extra: [game.ActiveDeck.Extra[0], localExtra.Id], side: [game.ActiveDeck.Main[1]]);

        Do(game, "home_walk", "kitchen");
        var twoCards = game.Family!.FirstCard!;
        Assert.False(twoCards.Starter);
        Assert.True(twoCards.CanShare);
        Assert.Equal(2, twoCards.Hand.Count);
        Assert.Equal(new[] { extraMain, starterCard }.OrderBy(x => x).ToArray(),
            twoCards.Hand.OrderBy(x => x).ToArray());
        Assert.Contains(twoCards.Code, twoCards.Hand);

        // 场景 B：主卡组仅含 1 种包内卡（3 张同名）+ 37 张外部卡 → Hand 仅含 1 种卡号，女儿必选该卡。
        SaveCustomDeck(game, pool, [extraMain, extraMain, extraMain, .. Expand(locals, 37)]);
        Do(game, "home_walk", "kitchen");
        var singleCard = game.Family!.FirstCard!;
        Assert.False(singleCard.Starter);
        Assert.Equal([extraMain], singleCard.Hand);
        Assert.Equal(extraMain, singleCard.Code);

        // 场景 C：主卡组 40 张全部为外部卡（即使额外/副卡组含包内卡）→ 回退使用初始牌组，Starter=true。
        SaveCustomDeck(game, pool, Expand(locals, 40),
            extra: [game.ActiveDeck.Extra[0]], side: [extraMain]);
        Do(game, "home_walk", "kitchen");
        var fallback = game.Family!.FirstCard!;
        Assert.True(fallback.Starter);
        Assert.Equal(starterPreview.Hand, fallback.Hand);
        Assert.Equal(starterPreview.Code, fallback.Code);
    }

    [Fact]
    public void DaughterInterestSteersSelectionAndConfirmationValidatesInputsWithoutSideEffects()
    {
        // 同一初始牌组下，三种兴趣在同一组预抽 5 张卡中选出各自偏好的卡。
        var codesByInterest = new Dictionary<string, int>();
        IReadOnlyList<int>? referenceHand = null;
        foreach (var (choice, interest) in new[] { ("draw", "art"), ("demo", "play"), ("listen", "voice") })
        {
            var branch = StartDay();
            StartFamilyWeek(branch, choice);
            AdvanceToDay(branch, 8);
            Do(branch, "home_walk", "kitchen");
            var card = branch.Family!.FirstCard!;
            referenceHand ??= card.Hand;
            Assert.Equal(referenceHand, card.Hand);
            Assert.Equal(interest, card.Reason);
            codesByInterest[interest] = card.Code;
        }
        Assert.Equal(3, codesByInterest.Values.Distinct().Count());

        // 同一存档中，先陪伴女儿把兴趣从 art 培养成 play，未登记的预览 Reason 与 Code 随之更新。
        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 8);
        Do(game, "home_walk", "kitchen");
        Assert.Equal(("art", codesByInterest["art"]),
            (game.Family!.FirstCard!.Reason, game.Family.FirstCard.Code));
        Do(game, "family_act", "join_play");

        AdvanceToDay(game, 15);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        Assert.Equal("play", game.Family!.Life!.Interest);
        Assert.Equal(("play", codesByInterest["play"]),
            (game.Family.FirstCard!.Reason, game.Family.FirstCard.Code));

        // 推进到下一周（Day 22，Week 4，本周尚未陪伴），验证非法参数均被拒绝且不写档。
        AdvanceToDay(game, 22);
        Do(game, "home_walk", "kitchen");
        var pending = game.Family!.FirstCard!;
        int selected = pending.Code;
        int otherInHand = pending.Hand.First(c => c != selected);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] cleanBytes = File.ReadAllBytes(path);

        foreach (string bad in new[]
        {
            "first_card",
            "first_card|",
            $"first_card|{selected}",
            $"first_card|{selected}|art|extra",
            $"first_card|0{selected}|art",
            $"first_card|+{selected}|art",
            "first_card|0|art",
            "first_card|-1|art",
            "first_card|abc|art",
            $"first_card|{selected}|",
            $"first_card|{selected}|draw",
            $"first_card|{selected}|unknown",
            $"first_card|{otherInHand}|art",
            "first_card|91000001|art",
            "first_card|99999999|art"
        })
        {
            Reject(game, "intent", "family_act", bad);
        }
        Assert.Equal(cleanBytes, File.ReadAllBytes(path));

        // 合法确认（女儿因 play 选卡，家长以 voice 回应）：原子写档，且不消耗金钱、手牌、库存、时间或当周陪伴额度。
        int dpBefore = game.Current.Dp;
        int dayBefore = game.Current.Day;
        var clockBefore = game.Current.Clock;
        var stageBefore = game.Family.Stage;
        var outcomeBefore = game.Family.Outcome;
        var memoryBefore = game.Family.Memory;
        var actionsBefore = game.Family.Actions.ToArray();
        var lifeBefore = game.Family.Life!;

        Do(game, "family_act", $"first_card|{selected}|voice");

        Assert.Equal(dpBefore, game.Current!.Dp);
        Assert.Equal(dayBefore, game.Current.Day);
        Assert.Equal(clockBefore, game.Current.Clock);
        Assert.Empty(game.Hand);
        Assert.Empty(game.Current.LooseCards());
        Assert.Equal((stageBefore, outcomeBefore, memoryBefore),
            (game.Family!.Stage, game.Family.Outcome, game.Family.Memory));
        Assert.Equal(lifeBefore, game.Family.Life);
        Assert.Equal(actionsBefore, game.Family.Actions);

        var recorded = game.Family.FirstCard!;
        Assert.Equal([selected], recorded.Hand);
        Assert.Equal((selected, "play", "voice", 22, true, false),
            (recorded.Code, recorded.Reason, recorded.Reply, recorded.Day, recorded.Starter, recorded.CanShare));

        // 防重复：已登记后不可再次确认。
        Reject(game, "intent", "family_act", $"first_card|{selected}|art");
        Reject(game, "intent", "family_act", $"first_card|{selected}|voice");

        // 当周陪伴仍可独立执行。
        Do(game, "family_act", actionsBefore[0]);
        Assert.NotEmpty(game.Family!.Life!.Joined);
        Assert.Equal(recorded, game.Family.FirstCard);
    }

    [Fact]
    public void PermanentAlbumMemorySurvivesDeckChangesCardSaleSeasonRolloverMakeupAndPoollessCampaign()
    {
        var pack = Priced();
        var game = StartDay(pack);
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|小满|姐姐");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "draw");
        Sleep(game);
        Sleep(game);
        // 首周先答应周五约定但不去现场，制造失约（missed），验证跨周补约不覆盖相册单卡记忆。
        Do(game, "family_act", "accept");
        AdvanceToDay(game, 8);
        Assert.Equal("missed", game.Family!.Stage);

        // 买一张非初始牌组的包内主卡，用混编卡组让女儿选中它（Starter=false）。
        var targetCard = Cards.All.First(c => c.AddonId == null && !CardBook.IsExtra(c) &&
            !game.ActiveDeck.Main.Contains(c.Id));
        Do(game, "shop");
        Do(game, "singles");
        Do(game, "single_buy", $"1:{targetCard.Id}");
        Do(game, "single_confirm");
        Do(game, "back");
        Do(game, "back");

        var locals = Enumerable.Range(1, 14)
            .Select(i => new DraftCard(91000300 + i, $"私密本地卡名_{i}", 3, false, 0, External: true))
            .ToArray();
        var pool = Mounted(locals);
        SaveCustomDeck(game, pool, [targetCard.Id, .. Expand(locals, 39)]);

        Do(game, "home_walk", "kitchen");
        Assert.Equal((targetCard.Id, "art", false, true),
            (game.Family!.FirstCard!.Code, game.Family.FirstCard.Reason,
                game.Family.FirstCard.Starter, game.Family.FirstCard.CanShare));
        Do(game, "family_act", $"first_card|{targetCard.Id}|play");

        void AssertRecorded(FamilyCardView? view)
        {
            Assert.NotNull(view);
            Assert.Equal([targetCard.Id], view!.Hand);
            Assert.Equal((targetCard.Id, "art", "play", 8, false, false),
                (view.Code, view.Reason, view.Reply, view.Day, view.Starter, view.CanShare));
        }

        // 不在场（bedroom / school / shop）也始终保留完整已登记相册视图。
        Do(game, "home_walk", "lounge");
        AssertRecorded(game.Family!.FirstCard);

        // 换掉故事配方（彻底移除 targetCard 与外部卡，改回纯初始卡）并把散卡 targetCard 卖掉。
        SaveCustomDeck(game, pool, [.. game.ActiveDeck.Main]);
        Do(game, "shop");
        Do(game, "singles");
        Do(game, "single_sell", $"1:{targetCard.Id}");
        Do(game, "single_confirm");
        Do(game, "back");
        Do(game, "back");
        Assert.Equal(0, game.Current!.LooseCards().GetValueOrDefault(targetCard.Id));
        AssertRecorded(game.Family!.FirstCard);

        // 道歉并在周六（Day 13）14:00 到 shop 完成补约（repaired），同时多周陪伴改兴趣、跨季至第 2 季（Day 95）。
        Do(game, "family_act", "apologize");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        AdvanceToDay(game, 13);
        Do(game, "district_wait");
        Do(game, "district_move", "shop");
        AssertRecorded(game.Family!.FirstCard);
        Do(game, "family_act", "repair");
        Assert.Equal("repaired", game.Family!.Stage);
        AssertRecorded(game.Family.FirstCard);

        AdvanceToDay(game, 15);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        AdvanceToDay(game, 29);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        AdvanceToDay(game, 95);
        Assert.Equal((2, "play"), (game.Family!.Life!.Season, game.Family.Life.Interest));
        AssertRecorded(game.Family.FirstCard);

        // 人物档 JSON 内绝不保存卡名或路径文本，且重载后相册记忆保持不变。
        string id = game.Current!.Id.ToString("N");
        string json = File.ReadAllText(Path.Combine(ProfileRoot, id + ".json"));
        Assert.DoesNotContain(targetCard.Name, json);
        Assert.DoesNotContain("私密本地卡名", json);
        Assert.DoesNotContain(".erc", json);
        Assert.DoesNotContain(".png", json);
        Assert.DoesNotContain(".webp", json);

        var reloaded = new Prologue(pack, Cards, ProfileRoot);
        Do(reloaded, "resume", id);
        AssertRecorded(reloaded.Family!.FirstCard);

        // 单独验证 CampaignRules 不含 DraftPool（cards: null）时的完整预览、确认与跨会话读档。
        var poolless = new Campaign(Pack, ProfileRoot);
        var solo = poolless.Create("无池验证", EraGender.Female, Pack.Decks[1].Id);
        poolless.AtHome("home_walk", "lounge");
        poolless.ActFamily("start|小满|妈妈");
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily("listen");
        while (poolless.Current!.Day < 8) poolless.NextDay();
        Assert.False(poolless.Family!.FirstCard!.CanShare);
        poolless.AtHome("home_walk", "kitchen");
        var soloPreview = poolless.Family!.FirstCard!;
        Assert.True(soloPreview.CanShare);
        Assert.True(soloPreview.Starter);
        Assert.Equal(5, soloPreview.Hand.Count);
        poolless.ActFamily($"first_card|{soloPreview.Code}|voice");

        var poollessReload = new Campaign(Pack, ProfileRoot);
        poollessReload.Resume(solo.Id);
        var soloSaved = poollessReload.Family!.FirstCard!;
        Assert.Equal([soloPreview.Code], soloSaved.Hand);
        Assert.Equal((soloPreview.Code, "voice", "voice", 8, true, false),
            (soloSaved.Code, soloSaved.Reason, soloSaved.Reply, soloSaved.Day, soloSaved.Starter, soloSaved.CanShare));
    }

    [Fact]
    public void LegacyWeekTwoSaveLoadsCleanlyAndTamperedFirstCardFieldsAreRejected()
    {
        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 10);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        var legacyNode = JsonNode.Parse(File.ReadAllText(path))!;
        legacyNode["Profile"]!["Family"] = JsonNode.Parse(
            """
            {
              "Name": "星奈",
              "Address": "妈妈",
              "StartDay": 1,
              "Choice": "draw",
              "Reply": "",
              "Meeting": "",
              "Outcome": "ignored",
              "MeetingDay": 0,
              "MeetingMinute": 0
            }
            """);
        File.WriteAllText(path, legacyNode.ToJsonString());
        byte[] legacyBytes = File.ReadAllBytes(path);

        var resumed = NewGame();
        Do(resumed, "resume", id);
        Assert.Equal(legacyBytes, File.ReadAllBytes(path));
        Assert.Equal((0, "art", "", 0, true, false),
            (resumed.Family!.FirstCard!.Code, resumed.Family.FirstCard.Reason, resumed.Family.FirstCard.Reply,
                resumed.Family.FirstCard.Day, resumed.Family.FirstCard.Starter, resumed.Family.FirstCard.CanShare));

        // 走到厨房真实登记一次，再逐项篡改 JSON 验证坏档拦截。
        Do(resumed, "home_walk", "kitchen");
        var preview = resumed.Family!.FirstCard!;
        int chosen = preview.Code;
        int unchosenStarter = preview.Hand.First(c => c != chosen);
        int extraDeckCode = resumed.ActiveDeck.Extra[0];
        int nonStarterPackageMain = Cards.All.First(c => c.AddonId == null && !CardBook.IsExtra(c) &&
            !resumed.ActiveDeck.Main.Contains(c.Id)).Id;

        Do(resumed, "family_act", $"first_card|{chosen}|art");
        string clean = File.ReadAllText(path);

        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["Day"] = 7,
            doc => doc["Profile"]!["Day"] = 9,
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = 0,
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = -1,
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = 99999999,
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = 91000001,
            doc =>
            {
                doc["Profile"]!["Family"]!["FirstCardStarter"] = false;
                doc["Profile"]!["Family"]!["FirstCardCode"] = extraDeckCode;
            },
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = unchosenStarter,
            doc => doc["Profile"]!["Family"]!["FirstCardCode"] = nonStarterPackageMain,
            doc => doc["Profile"]!["Family"]!["FirstCardReason"] = "",
            doc => doc["Profile"]!["Family"]!["FirstCardReason"] = "draw",
            doc => doc["Profile"]!["Family"]!["FirstCardReason"] = "play",
            doc => doc["Profile"]!["Family"]!["FirstCardReply"] = "",
            doc => doc["Profile"]!["Family"]!["FirstCardReply"] = "listen",
            doc => doc["Profile"]!["Family"]!["FirstCardDay"] = 0,
            doc => doc["Profile"]!["Family"]!["FirstCardDay"] = 7,
            doc => doc["Profile"]!["Family"]!["FirstCardDay"] = 11,
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["FirstCardCode"] = 0;
                f["FirstCardReason"] = "";
                f["FirstCardReply"] = "";
                f["FirstCardDay"] = 0;
                f["FirstCardStarter"] = true;
            }
        })
        {
            var node = JsonNode.Parse(clean)!;
            corrupt(node);
            File.WriteAllText(path, node.ToJsonString());
            Reject(NewGame(), "profile", "resume", id);
        }
    }

    private static int[] Expand(DraftCard[] cards, int count)
    {
        var list = new List<int>(count);
        foreach (var card in cards)
        {
            for (int copy = 0; copy < 3 && list.Count < count; copy++)
                list.Add(card.Id);
            if (list.Count == count) break;
        }
        Assert.Equal(count, list.Count);
        return [.. list];
    }

    private static void SaveCustomDeck(Prologue game, DraftPool pool, int[] main,
        int[]? extra = null, int[]? side = null)
    {
        Do(game, "challenge");
        var table = game.Table!;
        var draft = table.EditPersonal(pool);
        Assert.Null(draft.Edit("clear", 0, ""));
        foreach (int code in main)
            Assert.Null(draft.Edit("add", code, "main"));
        foreach (int code in extra ?? [])
            Assert.Null(draft.Edit("add", code, "extra"));
        foreach (int code in side ?? [])
            Assert.Null(draft.Edit("add", code, "side"));
        table.SavePersonal(draft, pool);
        Do(game, "back");
    }

    private static void StartFamilyWeek(Prologue game, string choice)
    {
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|星奈|妈妈");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", choice);
    }

    private static void AdvanceToDay(Prologue game, int targetDay)
    {
        while (game.Current!.Day < targetDay)
            Sleep(game);
    }

    private static void Sleep(Prologue game)
    {
        Do(game, "rest");
        Do(game, "confirm");
    }
}
