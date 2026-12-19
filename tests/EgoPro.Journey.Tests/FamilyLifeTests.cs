using System.Text.Json.Nodes;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyLifeTests : StarCityCase
{
    [Fact]
    public void UnstartedFamilyNeverCreatesDataAndLifeStartsOnlyAtStartDayPlusSeven()
    {
        var unstarted = StartDay();
        AdvanceToDay(unstarted, 95);
        Assert.Null(unstarted.Current!.Family);
        Assert.Equal("off", unstarted.Family!.Stage);
        Assert.Null(unstarted.Family.Life);
        Assert.Equal(Pack.StartingDp, unstarted.Current.Dp);

        var game = StartDay();
        Do(game, "home_walk", "lounge");
        // 五间空卧全部住满室友，也不影响女儿首周后的居家日程。
        Do(game, "home_invite", "shiori|bedroom2");
        Do(game, "home_invite", "hayate|bedroom3");
        Do(game, "home_invite", "tushan_qingzhi|bedroom4");
        Do(game, "home_invite", "tushan_feiying|bedroom5");

        Do(game, "family_act", "start|星奈|妈妈");
        Assert.Null(game.Family!.Life);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "draw");
        Reject(game, "intent", "family_act", "join_art");

        while (game.Current!.Day < 7)
        {
            Assert.Null(game.Family!.Life);
            Sleep(game);
        }
        Assert.Equal(7, game.Current.Day);
        Assert.Null(game.Family!.Life);
        Do(game, "home_walk", "kitchen");
        Reject(game, "intent", "family_act", "join_art");

        int dpBefore = game.Current.Dp;
        Sleep(game);
        Assert.Equal(8, game.Current.Day);
        Assert.NotNull(game.Family!.Life);
        var life = game.Family.Life!;
        Assert.Equal((2, "kitchen", false, "lounge", 8, 1080),
            (life.Week, life.Location, life.Here, life.NextLocation, life.NextDay, life.NextMinute));
        Assert.Equal(("art", "", 1, 0, 0, 0, 0, 0, 0, 0, "art"),
            (life.Topic, life.Joined, life.Season, life.Art, life.Play, life.Voice,
                life.PreviousSeason, life.PreviousArt, life.PreviousPlay, life.PreviousVoice, life.Interest));
        Assert.Equal(dpBefore, game.Current.Dp);
        Assert.Equal(4, game.Current.Housemates.Count);
        Assert.Empty(game.Current.Tenancy.Leases);
    }

    [Fact]
    public void DailyAndWeekendScheduleProjectsKitchenSchoolCardsAndLoungeWithAccurateNextHomeSlot()
    {
        var game = StartDay();
        StartFamilyWeek(game, "demo");
        AdvanceToDay(game, 8);

        // 周一 09:00：女儿在 kitchen，玩家刚醒在 bedroom；工作日 14:00 去 school，故下一个 201 相遇时段为今日 18:00 lounge。
        var monMorning = game.Family!.Life!;
        Assert.Equal(("kitchen", false, "lounge", 8, 1080),
            (monMorning.Location, monMorning.Here, monMorning.NextLocation, monMorning.NextDay, monMorning.NextMinute));
        Assert.Empty(game.Family.Actions);

        Do(game, "home_walk", "kitchen");
        Assert.True(game.Family!.Life!.Here);
        Assert.Equal(["join_play", "join_voice"], game.Family.Actions);

        // 工作日 14:00：女儿去 school（仅表去向，无地图入口），任何房间 Here 均为 false。
        Do(game, "district_wait");
        var monAfternoon = game.Family!.Life!;
        Assert.Equal(("school", false, "lounge", 8, 1080),
            (monAfternoon.Location, monAfternoon.Here, monAfternoon.NextLocation, monAfternoon.NextDay, monAfternoon.NextMinute));
        Assert.Empty(game.Family.Actions);
        Reject(game, "not_here", "family_act", "join_play");

        // 每天 18:00：女儿回 201 lounge，下一个 201 相遇时段为次日 09:00 kitchen。
        Do(game, "district_wait");
        Assert.Equal(("lounge", false, "kitchen", 9, 540),
            (game.Family!.Life!.Location, game.Family.Life.Here, game.Family.Life.NextLocation,
                game.Family.Life.NextDay, game.Family.Life.NextMinute));
        Do(game, "home_walk", "lounge");
        Assert.True(game.Family!.Life!.Here);
        Assert.Equal(["join_play", "join_voice"], game.Family.Actions);

        // 周六（Day 13）：09:00 在 kitchen 时预测今日 14:00 在 201 卡牌房 cards；14:00 实际进入 cards 可当面陪伴。
        AdvanceToDay(game, 13);
        var satMorning = game.Family!.Life!;
        Assert.Equal(("kitchen", "cards", 13, 840),
            (satMorning.Location, satMorning.NextLocation, satMorning.NextDay, satMorning.NextMinute));

        Do(game, "district_wait");
        Assert.Equal(("cards", false, "lounge", 13, 1080),
            (game.Family!.Life!.Location, game.Family.Life.Here, game.Family.Life.NextLocation,
                game.Family.Life.NextDay, game.Family.Life.NextMinute));
        Do(game, "home_walk", "entry");
        Do(game, "home_walk", "cards");
        Assert.True(game.Family!.Life!.Here);
        Assert.Equal(["join_play", "join_voice"], game.Family.Actions);
    }

    [Fact]
    public void BookedMakeupPrioritizesShopOverWeekendCardsAndRecoversAfterExpiryOrCompletion()
    {
        var game = StartDay();
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|小满|店长");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "listen");
        Sleep(game);
        Sleep(game);
        Do(game, "family_act", "accept");
        AdvanceToDay(game, 8);

        // 首周失约进入第二周：保留原 apologize 动作，并在同一房间追加本周 join_*。
        Assert.Equal("missed", game.Family!.Stage);
        Assert.Equal(["apologize"], game.Family.Actions);
        Do(game, "home_walk", "kitchen");
        Assert.Equal(["apologize", "join_voice", "join_art"], game.Family!.Actions);

        // 道歉约在周六（Day 13）14:00 到 shop 补约。
        Do(game, "family_act", "apologize");
        Assert.Equal(("repair", "sat14"), (game.Family!.Stage, game.Family.Meeting));

        AdvanceToDay(game, 13);
        // 周六 09:00：因 14:00 已约去 shop 补约，下一个可在 201 相遇的房间跳过 14:00 直指 18:00 lounge。
        Assert.Equal(("kitchen", "lounge", 13, 1080),
            (game.Family!.Life!.Location, game.Family.Life.NextLocation,
                game.Family.Life.NextDay, game.Family.Life.NextMinute));

        Do(game, "district_wait");
        Do(game, "home_walk", "entry");
        Do(game, "home_walk", "cards");
        Assert.Equal(("shop", false, "lounge", 13, 1080),
            (game.Family!.Life!.Location, game.Family.Life.Here, game.Family.Life.NextLocation,
                game.Family.Life.NextDay, game.Family.Life.NextMinute));
        Assert.Empty(game.Family.Actions);
        Reject(game, "not_here", "family_act", "join_voice");

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] satAfternoonSnapshot = File.ReadAllBytes(path);

        // 分支 A：补约时段过期未到场 → 18:00 回 lounge，周日（Day 14）及下周六（Day 20）14:00 均恢复为 cards。
        Do(game, "district_wait");
        Assert.Equal(("missed", "lounge"), (game.Family!.Stage, game.Family.Life!.Location));
        Sleep(game);
        Do(game, "district_wait");
        Assert.Equal("cards", game.Family!.Life!.Location);
        AdvanceToDay(game, 20);
        Do(game, "district_wait");
        Assert.Equal("cards", game.Family!.Life!.Location);

        // 分支 B：周六 14:00 下楼到 shop 兑现补约 → shop 只提供原 repair，后续周末 14:00 恢复 cards。
        var repaired = ResumeSnapshot(path, satAfternoonSnapshot, id);
        Do(repaired, "district_move", "shop");
        Assert.Equal(("shop", false), (repaired.Family!.Life!.Location, repaired.Family.Life.Here));
        Assert.Equal(["repair"], repaired.Family.Actions);
        Reject(repaired, "not_here", "family_act", "join_voice");
        Do(repaired, "family_act", "repair");
        Assert.Equal("repaired", repaired.Family!.Stage);
        Sleep(repaired);
        Do(repaired, "district_wait");
        Assert.Equal("cards", repaired.Family!.Life!.Location);
    }

    [Fact]
    public void WeeklyTopicsRotateIndependentlyAndVoluntaryJoinWritesOncePerWeekWithoutPenalty()
    {
        foreach (var (choice, firstTopic, secondTopic, thirdTopic) in new[]
        {
            ("draw", "art", "play", "voice"),
            ("demo", "play", "voice", "art"),
            ("listen", "voice", "art", "play")
        })
        {
            var solo = StartDay();
            StartFamilyWeek(solo, choice);
            AdvanceToDay(solo, 8);
            Assert.Equal((2, firstTopic, firstTopic),
                (solo.Family!.Life!.Week, solo.Family.Life.Topic, solo.Family.Life.Interest));
            AdvanceToDay(solo, 15);
            Assert.Equal((3, secondTopic), (solo.Family!.Life!.Week, solo.Family.Life.Topic));
            AdvanceToDay(solo, 22);
            Assert.Equal((4, thirdTopic), (solo.Family!.Life!.Week, solo.Family.Life.Topic));
            AdvanceToDay(solo, 29);
            Assert.Equal((5, firstTopic, 0, 0, 0),
                (solo.Family!.Life!.Week, solo.Family.Life.Topic,
                    solo.Family.Life.Art, solo.Family.Life.Play, solo.Family.Life.Voice));
        }

        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 8);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] beforeInspect = File.ReadAllBytes(path);
        // 仅查看投影不写档。
        _ = game.Family;
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));

        // 房间不符时拒绝且不写档；不在本周二选一列表内的第三项（join_voice）直接报 intent。
        Reject(game, "not_here", "family_act", "join_art");
        Reject(game, "intent", "family_act", "join_voice");
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));

        Do(game, "home_walk", "kitchen");
        Assert.Equal(["join_art", "join_play"], game.Family!.Actions);
        int dpBefore = game.Current.Dp;

        // 选择备选 join_play 同样一次记一次完成，零 DP 消耗，当周不可重复陪伴。
        Do(game, "family_act", "join_play");
        Assert.Equal(dpBefore, game.Current.Dp);
        Assert.Equal("play", game.Family!.Life!.Joined);
        Assert.Equal((0, 1, 0), (game.Family.Life.Art, game.Family.Life.Play, game.Family.Life.Voice));
        Assert.Empty(game.Family.Actions);
        Reject(game, "intent", "family_act", "join_play");
        Reject(game, "intent", "family_act", "join_art");

        // 同周跨天（周二 18:00 客厅）仍保持本周已完成，读档一致。
        Sleep(game);
        Do(game, "district_wait");
        Do(game, "district_wait");
        Do(game, "home_walk", "lounge");
        var reloaded = NewGame();
        Do(reloaded, "resume", id);
        Assert.Equal((2, "play"), (reloaded.Family!.Life!.Week, reloaded.Family.Life.Joined));
        Assert.Empty(reloaded.Family.Actions);

        // 进入下一周（Day 15，Week 3），完成状态清空并开放新一轮主题 + 备选。
        AdvanceToDay(reloaded, 15);
        Do(reloaded, "home_walk", "kitchen");
        Assert.Equal((3, "play", ""),
            (reloaded.Family!.Life!.Week, reloaded.Family.Life.Topic, reloaded.Family.Life.Joined));
        Assert.Equal(["join_play", "join_voice"], reloaded.Family.Actions);
    }

    [Fact]
    public void NinetyDaySeasonsRetainPreviousCountsDynamicInterestAndMidWeekCompletion()
    {
        // 0 次陪伴跨季：依然保有本人初始倾向，且跨季记录上一季为第 1 季（0/0/0）。
        var quiet = StartDay();
        StartFamilyWeek(quiet, "listen");
        AdvanceToDay(quiet, 90);
        Assert.Equal((1, 0, "voice"),
            (quiet.Family!.Life!.Season, quiet.Family.Life.PreviousSeason, quiet.Family.Life.Interest));
        Sleep(quiet);
        Assert.Equal(91, quiet.Current!.Day);
        Assert.Equal((2, 1, 0, 0, 0, "voice"),
            (quiet.Family!.Life!.Season, quiet.Family.Life.PreviousSeason,
                quiet.Family.Life.PreviousArt, quiet.Family.Life.PreviousPlay, quiet.Family.Life.PreviousVoice,
                quiet.Family.Life.Interest));

        // 实际陪伴改变兴趣 + 周中跨季（Day 85 周一至 Day 90 周六属第 1 季，Day 91 周日属第 2 季，同为第 13 周）。
        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 8);
        Assert.Equal("art", game.Family!.Life!.Interest);

        // Week 2 陪她 art（1,0,0 -> art）；Week 3 陪她 play（1,1,0 -> 平局时保留本人偏好 art）；Week 5 再陪 play（1,2,0 -> 转向 play）。
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_art");
        Assert.Equal("art", game.Family!.Life!.Interest);

        AdvanceToDay(game, 15);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        Assert.Equal((1, 1, 0, "art"),
            (game.Family!.Life!.Art, game.Family.Life.Play, game.Family.Life.Voice, game.Family.Life.Interest));

        AdvanceToDay(game, 29);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_play");
        Assert.Equal((1, 2, 0, "play"),
            (game.Family!.Life!.Art, game.Family.Life.Play, game.Family.Life.Voice, game.Family.Life.Interest));

        // Day 85（Week 13 周一，第 1 季末尾）：本周主题为 voice（Week 13: (0 + 11) % 3 = 2 -> voice，备选 art），先完成陪伴。
        AdvanceToDay(game, 85);
        Do(game, "home_walk", "kitchen");
        Assert.Equal((13, 1, "voice", ""),
            (game.Family!.Life!.Week, game.Family.Life.Season, game.Family.Life.Topic, game.Family.Life.Joined));
        Do(game, "family_act", "join_voice");
        Assert.Equal((1, 2, 1, "play"),
            (game.Family!.Life!.Art, game.Family.Life.Play, game.Family.Life.Voice, game.Family.Life.Interest));

        // 推进到 Day 90（周六，第 1 季最后一天）再到 Day 91（周日，进入第 2 季但仍是 Week 13！）。
        AdvanceToDay(game, 90);
        Assert.Equal((13, 1, "voice"),
            (game.Family!.Life!.Week, game.Family.Life.Season, game.Family.Life.Joined));

        Sleep(game);
        Assert.Equal(91, game.Current!.Day);
        var s2Sunday = game.Family!.Life!;
        Assert.Equal((13, 2, "voice"), (s2Sunday.Week, s2Sunday.Season, s2Sunday.Joined));
        Assert.Equal((0, 0, 0), (s2Sunday.Art, s2Sunday.Play, s2Sunday.Voice));
        Assert.Equal((1, 1, 2, 1, "play"),
            (s2Sunday.PreviousSeason, s2Sunday.PreviousArt, s2Sunday.PreviousPlay,
                s2Sunday.PreviousVoice, s2Sunday.Interest));

        // 周中跨季不重置本周完成状态：Day 91 周日去厨房或卡牌房均不可再次触发 Week 13 的 join_*。
        Do(game, "home_walk", "kitchen");
        Assert.Empty(game.Family!.Actions);
        Reject(game, "intent", "family_act", "join_voice");
        Reject(game, "intent", "family_act", "join_art");

        // Day 92（周一，进入 Week 14）：新的一周重新开放陪伴，且在第 2 季重点陪 voice 可将倾向继续转向 voice 留到第 3 季。
        Sleep(game);
        Assert.Equal(92, game.Current.Day);
        Do(game, "home_walk", "kitchen");
        Assert.Equal((14, ""), (game.Family!.Life!.Week, game.Family.Life.Joined));
        Assert.Equal(["join_art", "join_play"], game.Family.Actions);

        AdvanceToDay(game, 99);
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "join_voice");
        Assert.Equal((0, 0, 1, "voice"),
            (game.Family!.Life!.Art, game.Family.Life.Play, game.Family.Life.Voice, game.Family.Life.Interest));

        AdvanceToDay(game, 181);
        var s3 = game.Family!.Life!;
        Assert.Equal((3, 0, 0, 0, 2, 0, 0, 1, "voice"),
            (s3.Season, s3.Art, s3.Play, s3.Voice,
                s3.PreviousSeason, s3.PreviousArt, s3.PreviousPlay, s3.PreviousVoice, s3.Interest));

        // 第 2 季才晚开启家庭线时，首季（Season 2）无上一季记录（PreviousSeason == 0），进入第 3 季后 PreviousSeason == 2。
        var lateSeason = StartDay();
        AdvanceToDay(lateSeason, 92);
        StartFamilyWeek(lateSeason, "demo");
        AdvanceToDay(lateSeason, 99);
        Assert.Equal((2, 2, 0, "play"),
            (lateSeason.Family!.Life!.Week, lateSeason.Family.Life.Season,
                lateSeason.Family.Life.PreviousSeason, lateSeason.Family.Life.Interest));
        AdvanceToDay(lateSeason, 181);
        Assert.Equal((3, 2, "play"),
            (lateSeason.Family!.Life!.Season, lateSeason.Family.Life.PreviousSeason, lateSeason.Family.Life.Interest));
    }

    [Fact]
    public void LegacyFirstWeekSaveLoadsWithoutBackfillAndTamperedLifeFieldsAreRejected()
    {
        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 13);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        var legacyNode = JsonNode.Parse(File.ReadAllText(path))!;
        // 模拟仅包含旧版 9 个首周字段的存档 JSON。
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
        // 读档不补写：磁盘原文件字节保持完全一致。
        Assert.Equal(legacyBytes, File.ReadAllBytes(path));
        Assert.Equal((2, "kitchen", "art", "art", 1, 0),
            (resumed.Family!.Life!.Week, resumed.Family.Life.Location, resumed.Family.Life.Topic,
                resumed.Family.Life.Interest, resumed.Family.Life.Season, resumed.Family.Life.PreviousSeason));

        // 真实执行一次陪伴后落盘，再逐项篡改新字段，验证坏档必被拒绝。
        Do(resumed, "home_walk", "kitchen");
        Do(resumed, "family_act", "join_play");
        string clean = File.ReadAllText(path);

        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => { doc["Profile"]!["Day"] = 5; },
            doc => doc["Profile"]!["Family"]!["Art"] = -1,
            doc => doc["Profile"]!["Family"]!["Play"] = 9,
            doc => doc["Profile"]!["Family"]!["PreviousSeason"] = 1,
            doc => doc["Profile"]!["Family"]!["PreviousPlay"] = 1,
            doc => doc["Profile"]!["Family"]!["SeasonInterest"] = "voice",
            doc => doc["Profile"]!["Family"]!["SeasonInterest"] = "invalid",
            doc => doc["Profile"]!["Family"]!["JoinedWeek"] = 1,
            doc => doc["Profile"]!["Family"]!["JoinedWeek"] = 3,
            doc => doc["Profile"]!["Family"]!["JoinedTopic"] = "voice",
            doc => { doc["Profile"]!["Family"]!["Play"] = 0; }
        })
        {
            var node = JsonNode.Parse(clean)!;
            corrupt(node);
            File.WriteAllText(path, node.ToJsonString());
            Reject(NewGame(), "profile", "resume", id);
        }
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

    private Prologue ResumeSnapshot(string path, byte[] bytes, string id)
    {
        File.WriteAllBytes(path, bytes);
        var game = NewGame();
        Do(game, "resume", id);
        return game;
    }

    private static void Sleep(Prologue game)
    {
        Do(game, "rest");
        Do(game, "confirm");
    }
}
