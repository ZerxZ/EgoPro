using System.Collections.Frozen;
using System.Text.Json.Nodes;
using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyDeckTests : StarCityCase
{
    private static StoryPack Priced() => Pack with
    {
        SinglePrices = Pack.BaseCardCodes.Select(code => new SinglePrice(code, "N", 20, 2)).ToArray()
    };

    private static DraftPool Mounted(params DraftCard[] extra) =>
        new(Cards.All.Where(c => c.AddonId == null)
            .Select(c => new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode))
            .Concat(extra));

    [Fact]
    public void DeckUnlocksOnNextMondayAfterFirstCardAtLeastWeekThreeAndTracksPresence()
    {
        // 未开家庭线，或已到第 4 周但从未登记第一张牌时，Deck 始终为空。
        var noCard = StartDay();
        StartFamilyWeek(noCard, "draw");
        AdvanceToDay(noCard, 22);
        Do(noCard, "home_walk", "kitchen");
        Assert.Null(noCard.Family!.Deck);
        Reject(noCard, "intent", "family_act", "deck_advice|hand");

        // 分支 A：第 2 周周一（Day 8）挑牌 → Day 8..14 仍为空，第 3 周周一（Day 15）解锁。
        var weekTwoPick = StartDay();
        StartFamilyWeek(weekTwoPick, "draw");
        AdvanceToDay(weekTwoPick, 8);
        Do(weekTwoPick, "home_walk", "kitchen");
        int keepsake = weekTwoPick.Family!.FirstCard!.Code;
        Do(weekTwoPick, "family_act", $"first_card|{keepsake}|art");

        while (weekTwoPick.Current!.Day < 14)
        {
            Assert.Null(weekTwoPick.Family!.Deck);
            Reject(weekTwoPick, "intent", "family_act", "deck_advice|hand");
            Sleep(weekTwoPick);
        }
        Assert.Equal(14, weekTwoPick.Current.Day);
        Do(weekTwoPick, "home_walk", "kitchen");
        Assert.Null(weekTwoPick.Family!.Deck);
        Reject(weekTwoPick, "intent", "family_act", "deck_advice|swap");

        Sleep(weekTwoPick);
        Assert.Equal(15, weekTwoPick.Current.Day);
        string id = weekTwoPick.Current.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] beforeInspect = File.ReadAllBytes(path);

        // Day 15 09:00 刚醒在 bedroom（女儿在 kitchen）：Here 等于 Life.Here（false），异室拒绝确认且不写档。
        var away = weekTwoPick.Family!.Deck;
        Assert.NotNull(away);
        Assert.False(away!.Here);
        Assert.Equal(weekTwoPick.Family.Life!.Here, away.Here);
        Assert.Equal(("", "", 0), (away.Advice, away.Decision, away.Day));
        Assert.Equal(away.Original, away.Final);
        var reopened = weekTwoPick.Family.Deck!;
        Assert.Equal(away, reopened);
        Assert.NotSame(away.Original.Main, reopened.Original.Main);
        Assert.NotSame(away.Suggested.Main, reopened.Suggested.Main);
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));
        Reject(weekTwoPick, "not_here", "family_act", "deck_advice|hand");

        Do(weekTwoPick, "home_walk", "kitchen");
        Assert.True(weekTwoPick.Family!.Deck!.Here);

        // 工作日 14:00 女儿在 school，不可远程确认；18:00 回 201 lounge 后同在 201 即可确认。
        Do(weekTwoPick, "district_wait");
        Assert.Equal(("school", false), (weekTwoPick.Family!.Life!.Location, weekTwoPick.Family.Deck!.Here));
        Reject(weekTwoPick, "not_here", "family_act", "deck_advice|listen");

        Do(weekTwoPick, "district_wait");
        Do(weekTwoPick, "home_walk", "lounge");
        Assert.True(weekTwoPick.Family!.Deck!.Here);

        // 分支 B：若第 3 周周一（Day 15）才挑第一张牌，当周（Day 15..21）仍不投影，须等到挑牌后的下一个周一（Day 22）。
        var weekThreePick = StartDay();
        StartFamilyWeek(weekThreePick, "demo");
        AdvanceToDay(weekThreePick, 15);
        Do(weekThreePick, "home_walk", "kitchen");
        Assert.Null(weekThreePick.Family!.Deck);
        int lateCode = weekThreePick.Family.FirstCard!.Code;
        Do(weekThreePick, "family_act", $"first_card|{lateCode}|play");

        while (weekThreePick.Current!.Day < 21)
        {
            Assert.Null(weekThreePick.Family!.Deck);
            Reject(weekThreePick, "intent", "family_act", "deck_advice|swap");
            Sleep(weekThreePick);
        }
        Assert.Equal(21, weekThreePick.Current.Day);
        Assert.Null(weekThreePick.Family!.Deck);

        Sleep(weekThreePick);
        Assert.Equal(22, weekThreePick.Current.Day);
        Assert.NotNull(weekThreePick.Family!.Deck);
    }

    [Fact]
    public void AdviceRoutesCoverDisagreedSwapAcceptedSwapHandListenLifetimeOnceAndZeroSideEffects()
    {
        // swap 由女儿按第一张牌选牌理由自主决定：art / voice 不同意换牌（keep），play 采纳换牌（swap）；hand / listen 均保留原稿（keep）。
        foreach (var (breakfast, advice, expectedReason, expectedDecision) in new[]
        {
            ("draw", "swap", "art", "keep"),
            ("listen", "swap", "voice", "keep"),
            ("demo", "swap", "play", "swap"),
            ("demo", "hand", "play", "keep"),
            ("demo", "listen", "play", "keep")
        })
        {
            var game = StartDay();
            StartFamilyWeek(game, breakfast);
            AdvanceToDay(game, 8);
            Do(game, "home_walk", "kitchen");
            int firstCode = game.Family!.FirstCard!.Code;
            Assert.Equal(expectedReason, game.Family.FirstCard.Reason);
            Do(game, "family_act", $"first_card|{firstCode}|art");

            AdvanceToDay(game, 15);
            Do(game, "home_walk", "kitchen");
            var before = game.Family!.Deck!;
            AssertLegalPair(before, firstCode);

            if (breakfast == "draw" && advice == "swap")
            {
                string savePath = Path.Combine(ProfileRoot, game.Current!.Id.ToString("N") + ".json");
                byte[] cleanBytes = File.ReadAllBytes(savePath);
                foreach (string bad in new[]
                {
                    "deck_advice",
                    "deck_advice|",
                    "deck_advice|keep",
                    "deck_advice|art",
                    "deck_advice|HAND",
                    "deck_advice|swap|extra",
                    "deck_advice| swap"
                })
                {
                    Reject(game, "intent", "family_act", bad);
                }
                Assert.Equal(cleanBytes, File.ReadAllBytes(savePath));
            }

            int dpBefore = game.Current!.Dp;
            var clockBefore = game.Current.Clock;
            var actionsBefore = game.Family.Actions.ToArray();
            var lifeBefore = game.Family.Life!;

            Do(game, "family_act", $"deck_advice|{advice}");

            Assert.Equal(dpBefore, game.Current!.Dp);
            Assert.Equal(15, game.Current.Day);
            Assert.Equal(clockBefore, game.Current.Clock);
            Assert.Null(game.Current.Challenge);
            Assert.Empty(game.Current.LooseCards());
            Assert.Equal(lifeBefore, game.Family!.Life);
            Assert.Equal(actionsBefore, game.Family.Actions);

            var after = game.Family.Deck!;
            Assert.Equal((advice, expectedDecision, 15, true),
                (after.Advice, after.Decision, after.Day, after.Here));
            var expected = expectedDecision == "swap" ? before.Suggested : before.Original;
            Assert.Equal(before with { Final = expected, Day = 15, Decision = expectedDecision, Advice = advice }, after);

            // 终身一次：同日、次日或跨周均不可再次提交。
            Reject(game, "intent", "family_act", "deck_advice|hand");
            Reject(game, "intent", "family_act", "deck_advice|swap");
            AdvanceToDay(game, 22);
            Do(game, "home_walk", "kitchen");
            Reject(game, "intent", "family_act", "deck_advice|listen");
        }
    }

    [Fact]
    public void BorrowedRecipesRespectPresetsNonPresetFallbackCardRulesExternalIsolationAndUnsupportedPools()
    {
        // 1. 选到另一套故事预组（ego_resonance 封面卡 90000208）时，优先采用与之相关的故事预组为基础。
        var pack = Priced();
        var game = StartDay(pack);
        StartFamilyWeek(game, "demo");
        AdvanceToDay(game, 8);

        const int resonanceCover = 90000208;
        BuySingle(game, resonanceCover);
        var locals = Enumerable.Range(1, 14)
            .Select(i => new DraftCard(91000500 + i, $"本地外部测试卡_{i}", 3, false, 0, External: true))
            .ToArray();
        var mounted = Mounted(locals);
        SaveCustomDeck(game, mounted, [resonanceCover, .. Expand(locals, 39)]);

        Do(game, "home_walk", "kitchen");
        Assert.Equal(resonanceCover, game.Family!.FirstCard!.Code);
        Do(game, "family_act", $"first_card|{resonanceCover}|play");

        AdvanceToDay(game, 15);
        Do(game, "home_walk", "kitchen");
        var presetBased = game.Family!.Deck!;
        AssertLegalPair(presetBased, resonanceCover);
        var expectedPreset = Pack.FreeDecks.Single(d => d.Id == "ego_resonance");
        Assert.Equal(expectedPreset.Main, presetBased.Original.Main);
        Assert.Equal(expectedPreset.Extra, presetBased.Original.Extra);
        Cards.ValidateDeck(presetBased.Original);
        Cards.ValidateDeck(presetBased.Suggested);
        var basePool = StreetTable.BuildPool(Cards);
        Assert.True(new DeckDraft(presetBased.Original, basePool).CanPractice);
        Assert.True(new DeckDraft(presetBased.Suggested, basePool).CanPractice);
        Assert.All(presetBased.Original.Main.Concat(presetBased.Suggested.Main),
            code => Assert.DoesNotContain(locals, l => l.Id == code));

        // 2. 不在任何预组中的包内主卡 + 禁限(0/1/2)、额外、同名异画、AlsoCode 共享配额与外部卡隔离。
        const int nonPresetKeepsake = 90009001;
        const int aliasPartnerA = 90009002;
        const int aliasPartnerB = 90009003;
        const int sameNameA = 90009004;
        const int sameNameB = 90009005;
        const int bannedCode = 90000301;
        const int extraMonster = 90009099;
        const int externalLeak = 91009999;

        var customCards = new List<DraftCard>
        {
            new(nonPresetKeepsake, "孤星纪念龙", 1, Extra: false, AlsoCode: 89631139),
            new(aliasPartnerA, "同源白龙甲", 3, Extra: false, AlsoCode: 89631139),
            new(aliasPartnerB, "同源白龙乙", 3, Extra: false, AlsoCode: 89631139),
            new(sameNameA, "星辉双子", 3, Extra: false, AlsoCode: 0),
            new(sameNameB, " 星辉双子 ", 3, Extra: false, AlsoCode: 0),
            new(extraMonster, "测试额外融合", 3, Extra: true, AlsoCode: 0),
            new(externalLeak, "外部私密卡", 3, Extra: false, AlsoCode: 0, External: true)
        };
        // 将全部故事预组都包含的某几张卡设为禁卡(Limit=0)，迫使进入非预组纯池合成路径，再补足合法包内主卡。
        var bannedInAllPresets = Pack.PlayDecks.Select(d => d.Main[0]).ToHashSet();
        bannedInAllPresets.Add(bannedCode);
        foreach (var c in Cards.All.Where(c => c.AddonId == null))
        {
            int limit = bannedInAllPresets.Contains(c.Id) ? 0 : Math.Min(c.Limit, 2);
            customCards.Add(new DraftCard(c.Id, c.Name, limit, CardBook.IsExtra(c), c.AlsoCode));
        }

        var customPool = new DraftPool(customCards);
        var customPack = Priced() with
        {
            BaseCardCodes = Priced().BaseCardCodes
                .Concat([nonPresetKeepsake, aliasPartnerA, aliasPartnerB, sameNameA, sameNameB])
                .ToFrozenSet(),
            SinglePrices = [.. Priced().SinglePrices, new SinglePrice(nonPresetKeepsake, "SR", 20, 2)]
        };
        var customCampaign = new Campaign(customPack, ProfileRoot, customPool);
        customCampaign.Create("规则验证", EraGender.Female, customPack.Decks[0].Id);
        customCampaign.AtHome("home_walk", "lounge");
        customCampaign.ActFamily("start|小满|妈妈");
        customCampaign.AtHome("home_walk", "kitchen");
        customCampaign.ActFamily("demo");
        while (customCampaign.Current!.Day < 8) customCampaign.NextDay();

        var singleQuote = customCampaign.QuoteSingle(SingleAction.Buy, nonPresetKeepsake, 1);
        customCampaign.ConfirmSingle(singleQuote);
        var draft = new DeckDraft(
            customPack.Decks[0] with { Id = StoryStock.DeckId(customCampaign.Current.Id), Main = [], Extra = [] },
            new DraftPool(customCards.Concat(locals)));
        Assert.Null(draft.Edit("add", nonPresetKeepsake, "main"));
        foreach (int ext in Expand(locals, 39))
            Assert.Null(draft.Edit("add", ext, "main"));
        customCampaign.SaveStoryDeck(customCampaign.Current.Id, draft, new DraftPool(customCards.Concat(locals)));

        customCampaign.AtHome("home_walk", "kitchen");
        Assert.Equal(nonPresetKeepsake, customCampaign.Family!.FirstCard!.Code);
        customCampaign.ActFamily($"first_card|{nonPresetKeepsake}|play");
        while (customCampaign.Current!.Day < 15) customCampaign.NextDay();

        var synthesized = customCampaign.Family!.Deck!;
        AssertLegalPair(synthesized, nonPresetKeepsake);
        foreach (var candidate in new[] { synthesized.Original, synthesized.Suggested })
        {
            Assert.Equal(1, candidate.Main.Count(c => c == nonPresetKeepsake));
            Assert.DoesNotContain(extraMonster, candidate.Main);
            Assert.DoesNotContain(externalLeak, candidate.Main);
            Assert.All(bannedInAllPresets, banned => Assert.DoesNotContain(banned, candidate.Main));
            Assert.True(candidate.Main.Count(c => c is nonPresetKeepsake or aliasPartnerA or aliasPartnerB) <= 3);
            Assert.True(candidate.Main.Count(c => c is sameNameA or sameNameB) <= 3);
            Assert.All(candidate.Main.CountBy(c => c), pair => Assert.True(pair.Value <= 2));
        }

        // 3. 无受支持的合法牌库（总可用主卡容量不足以构成 40 张 + 1 张合法替换）时，自动隐藏该功能。
        var tinyStarter = Pack.Decks[0].Main.Distinct().Take(10).ToArray();
        var tinyPool = new DraftPool(tinyStarter.Select(id => new DraftCard(id, $"卡{id}", 3, false, 0)));
        var tinyCampaign = new Campaign(Pack, ProfileRoot, tinyPool);
        tinyCampaign.Create("小池隐藏", EraGender.Male, Pack.Decks[0].Id);
        tinyCampaign.AtHome("home_walk", "lounge");
        tinyCampaign.ActFamily("start|小满|爸爸");
        tinyCampaign.AtHome("home_walk", "kitchen");
        tinyCampaign.ActFamily("draw");
        while (tinyCampaign.Current!.Day < 8) tinyCampaign.NextDay();
        tinyCampaign.AtHome("home_walk", "kitchen");
        int tinyFirst = tinyCampaign.Family!.FirstCard!.Code;
        tinyCampaign.ActFamily($"first_card|{tinyFirst}|art");
        while (tinyCampaign.Current!.Day < 15) tinyCampaign.NextDay();
        tinyCampaign.AtHome("home_walk", "kitchen");
        Assert.Null(tinyCampaign.Family!.Deck);
        Assert.Equal("error.intent",
            Assert.Throws<CampaignException>(() => tinyCampaign.ActFamily("deck_advice|hand")).Key);
    }

    [Fact]
    public void ConfirmedDeckPersistsAnywhereAcrossEditsSeasonsReloadValueEqualityAndRejectsTamperedSaves()
    {
        var pack = Priced();
        var game = StartDay(pack);
        StartFamilyWeek(game, "demo");
        AdvanceToDay(game, 8);

        int bought = Cards.All.First(c => c.AddonId == null && !CardBook.IsExtra(c) &&
            !game.ActiveDeck.Main.Contains(c.Id)).Id;
        BuySingle(game, bought);
        var locals = Enumerable.Range(1, 14)
            .Select(i => new DraftCard(91000700 + i, $"外部混淆卡_{i}", 3, false, 0, External: true))
            .ToArray();
        var pool = Mounted(locals);
        SaveCustomDeck(game, pool, [bought, .. Expand(locals, 39)]);

        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", $"first_card|{bought}|voice");

        AdvanceToDay(game, 15);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "deck_advice|swap");

        var snapshotAtKitchen = game.Family!;
        var confirmed = snapshotAtKitchen.Deck!;
        Assert.Equal(("swap", "swap", 15, true),
            (confirmed.Advice, confirmed.Decision, confirmed.Day, confirmed.Here));
        Assert.Equal(confirmed.Suggested, confirmed.Final);

        // FamilyView 值相等：即便重新构造拥有全新数组引用的 Deck 与 Hand，FamilyView / FamilyDeckView 仍按值相等。
        var clonedDeckView = new FamilyDeckView(
            CloneDeck(confirmed.Original),
            CloneDeck(confirmed.Suggested),
            CloneDeck(confirmed.Final),
            [.. confirmed.Hand],
            confirmed.OutCode,
            confirmed.InCode,
            confirmed.Advice,
            confirmed.Decision,
            confirmed.Day,
            confirmed.Here);
        var clonedFamilyView = snapshotAtKitchen with
        {
            Actions = [.. snapshotAtKitchen.Actions],
            FirstCard = snapshotAtKitchen.FirstCard! with { Hand = [.. snapshotAtKitchen.FirstCard.Hand] },
            Deck = clonedDeckView
        };
        Assert.Equal(confirmed, clonedDeckView);
        Assert.Equal(snapshotAtKitchen, clonedFamilyView);

        // 已确认后随处可重读（异室、上学时段、外出到店），且卖卡、换卡组、跨季改兴趣与读档均不改变原稿和采纳结果。
        SaveCustomDeck(game, pool, [.. game.ActiveDeck.Main]);
        SellSingle(game, bought);
        Do(game, "district_wait");
        Do(game, "district_move", "shop");
        Assert.False(game.Family!.Deck!.Here);
        Assert.Equal(confirmed with { Here = false }, game.Family.Deck);

        AdvanceToDay(game, 22);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_art");
        AdvanceToDay(game, 36);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_art");
        AdvanceToDay(game, 95);
        Assert.Equal((2, "art"), (game.Family!.Life!.Season, game.Family.Life.Interest));
        Assert.Equal(confirmed with { Here = false }, game.Family.Deck);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        string cleanJson = File.ReadAllText(path);
        Assert.DoesNotContain("外部混淆卡", cleanJson);

        var reloaded = new Prologue(pack, Cards, ProfileRoot);
        Do(reloaded, "resume", id);
        Assert.Equal(game.Family, reloaded.Family);

        // 单独验证不含 DraftPool（cards: null）时的建组、确认与读档一致。
        var poolless = new Campaign(Pack, ProfileRoot);
        var solo = poolless.Create("无池借组", EraGender.Female, Pack.Decks[0].Id);
        poolless.AtHome("home_walk", "lounge");
        poolless.ActFamily("start|小满|妈妈");
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily("demo");
        while (poolless.Current!.Day < 8) poolless.NextDay();
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily($"first_card|{poolless.Family!.FirstCard!.Code}|play");
        while (poolless.Current!.Day < 15) poolless.NextDay();
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily("deck_advice|swap");
        var poollessReload = new Campaign(Pack, ProfileRoot);
        poollessReload.Resume(solo.Id);
        Assert.Equal(poolless.Family, poollessReload.Family);

        // 兼容上轮仅含 FirstCard 字段的旧存档，且读档不补写文件。
        var legacyNode = JsonNode.Parse(cleanJson)!;
        var legacyFamily = legacyNode["Profile"]!["Family"]!.AsObject();
        legacyFamily.Remove("DeckAdvice");
        legacyFamily.Remove("DeckDecision");
        legacyFamily.Remove("DeckDay");
        string legacyPath = Path.Combine(ProfileRoot, id + ".json");
        File.WriteAllText(legacyPath, legacyNode.ToJsonString());
        byte[] legacyBytes = File.ReadAllBytes(legacyPath);

        var legacyResumed = new Prologue(pack, Cards, ProfileRoot);
        Do(legacyResumed, "resume", id);
        Assert.Equal(legacyBytes, File.ReadAllBytes(legacyPath));
        Assert.Equal(("", "", 0),
            (legacyResumed.Family!.Deck!.Advice, legacyResumed.Family.Deck.Decision, legacyResumed.Family.Deck.Day));

        // 坏档拦截：篡改建议值、采纳结论、确认日期或回拨人物总天数均拒绝读档。
        File.WriteAllText(path, cleanJson);
        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["Day"] = 14,
            doc => doc["Profile"]!["Family"]!["DeckAdvice"] = "keep",
            doc => doc["Profile"]!["Family"]!["DeckAdvice"] = "",
            doc => doc["Profile"]!["Family"]!["DeckDecision"] = "keep",
            doc => doc["Profile"]!["Family"]!["DeckDecision"] = "",
            doc =>
            {
                doc["Profile"]!["Family"]!["DeckAdvice"] = "hand";
                doc["Profile"]!["Family"]!["DeckDecision"] = "swap";
            },
            doc =>
            {
                doc["Profile"]!["Family"]!["DeckAdvice"] = "listen";
                doc["Profile"]!["Family"]!["DeckDecision"] = "swap";
            },
            doc => doc["Profile"]!["Family"]!["DeckDay"] = 0,
            doc => doc["Profile"]!["Family"]!["DeckDay"] = 14,
            doc => doc["Profile"]!["Family"]!["DeckDay"] = 96,
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["DeckAdvice"] = "";
                f["DeckDecision"] = "keep";
                f["DeckDay"] = 0;
            },
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["DeckAdvice"] = "";
                f["DeckDecision"] = "";
                f["DeckDay"] = 15;
            }
        })
        {
            var node = JsonNode.Parse(cleanJson)!;
            corrupt(node);
            File.WriteAllText(path, node.ToJsonString());
            Reject(new Prologue(pack, Cards, ProfileRoot), "profile", "resume", id);
        }
    }

    private static void AssertLegalPair(FamilyDeckView view, int keepsake)
    {
        Assert.True(IsAsciiId(view.Original.Id));
        Assert.True(IsAsciiId(view.Suggested.Id));
        Assert.NotEqual(view.Original.Id, view.Suggested.Id);
        Assert.DoesNotContain(Pack.PlayDecks, d => d.Id == view.Original.Id || d.Id == view.Suggested.Id);

        Assert.True(Deck.ValidSize(view.Original.Main, view.Original.Extra));
        Assert.True(Deck.ValidCopies(view.Original.Main, view.Original.Extra));
        Assert.True(Deck.ValidSize(view.Suggested.Main, view.Suggested.Extra));
        Assert.True(Deck.ValidCopies(view.Suggested.Main, view.Suggested.Extra));

        Assert.Contains(keepsake, view.Original.Main);
        Assert.Contains(keepsake, view.Suggested.Main);
        Assert.NotEqual(keepsake, view.OutCode);
        Assert.NotEqual(view.OutCode, view.InCode);
        Assert.Contains(view.OutCode, view.Original.Main);
        Assert.Contains(view.InCode, view.Suggested.Main);
        Assert.Equal(view.Original.Extra, view.Suggested.Extra);

        int diffs = 0;
        for (int i = 0; i < view.Original.Main.Length; i++)
        {
            if (view.Original.Main[i] == view.Suggested.Main[i]) continue;
            diffs++;
            Assert.Equal(view.OutCode, view.Original.Main[i]);
            Assert.Equal(view.InCode, view.Suggested.Main[i]);
        }
        Assert.Equal(1, diffs);

        Assert.Equal(5, view.Hand.Count);
        Assert.Equal(5, view.Hand.Distinct().Count());
        Assert.Contains(keepsake, view.Hand);
        Assert.Contains(view.OutCode, view.Hand);
        Assert.All(view.Hand, card => Assert.Contains(card, view.Original.Main));
    }

    private static bool IsAsciiId(string id) =>
        !string.IsNullOrWhiteSpace(id) && id.All(c => c is > ' ' and <= '~');

    private static Deck CloneDeck(Deck d) =>
        d with { Main = [.. d.Main], Extra = [.. d.Extra], RivalDeckIds = [.. d.RivalDeckIds] };

    private static void BuySingle(Prologue game, int code)
    {
        Do(game, "shop");
        Do(game, "singles");
        Do(game, "single_buy", $"1:{code}");
        Do(game, "single_confirm");
        Do(game, "back");
        Do(game, "back");
    }

    private static void SellSingle(Prologue game, int code)
    {
        Do(game, "shop");
        Do(game, "singles");
        Do(game, "single_sell", $"1:{code}");
        Do(game, "single_confirm");
        Do(game, "back");
        Do(game, "back");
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

    private static void SaveCustomDeck(Prologue game, DraftPool pool, int[] main)
    {
        Do(game, "challenge");
        var table = game.Table!;
        var draft = table.EditPersonal(pool);
        Assert.Null(draft.Edit("clear", 0, ""));
        foreach (int code in main)
            Assert.Null(draft.Edit("add", code, "main"));
        table.SavePersonal(draft, pool);
        Do(game, "back");
    }

    private static void StartFamilyWeek(Prologue game, string choice)
    {
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|小满|妈妈");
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
