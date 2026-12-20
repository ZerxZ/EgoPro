using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyClubTests : StarCityCase
{
    [Fact]
    public void UnlocksOnFourthMondayFreezesTopicAcrossMidWeekAndSeasonChangesAndSupportsLateStart()
    {
        // 未开启家庭线时，跨季推进也不会生成任何纸船社状态或扣减 DP。
        var unstarted = StartDay();
        AdvanceToDay(unstarted, 95);
        Assert.Null(unstarted.Current!.Family);
        Assert.Null(unstarted.Family!.Club);
        Assert.Equal(Pack.StartingDp, unstarted.Current.Dp);
        Reject(unstarted, "intent", "family_act", "club_reply|encourage");
        Reject(unstarted, "intent", "family_act", "club_attend");

        // 晚开启与跳过首周早餐：Day 3 开启顺延至 Day 8 吃早餐，第四周起点随之顺延到 Day 29（MeetDay = 34）。
        var late = StartDay();
        AdvanceToDay(late, 3);
        Do(late, "home_walk", "lounge");
        Do(late, "family_act", "start|初夏|爸爸");
        AdvanceToDay(late, 8);
        Do(late, "home_walk", "kitchen");
        Do(late, "family_act", "listen");
        AdvanceToDay(late, 28);
        Assert.Null(late.Family!.Club);
        Do(late, "home_walk", "kitchen");
        Reject(late, "intent", "family_act", "club_reply|encourage");
        Sleep(late);
        Assert.Equal(29, late.Current!.Day);
        Assert.NotNull(late.Family!.Club);
        Assert.Equal(("voice", 34, "preparing", ""),
            (late.Family.Club!.Topic, late.Family.Club.MeetDay, late.Family.Club.Stage, late.Family.Club.Memory));

        // 周一开启但未吃早餐跨日顺延至 Day 8，同样以实际吃早餐的周一 + 21 天为准；第 2 季晚启亦正常计算。
        var skippedBreakfast = StartDay();
        Do(skippedBreakfast, "home_walk", "lounge");
        Do(skippedBreakfast, "family_act", "start|初夏|妈妈");
        Sleep(skippedBreakfast);
        AdvanceToDay(skippedBreakfast, 8);
        Do(skippedBreakfast, "home_walk", "kitchen");
        Do(skippedBreakfast, "family_act", "demo");
        AdvanceToDay(skippedBreakfast, 28);
        Assert.Null(skippedBreakfast.Family!.Club);
        Sleep(skippedBreakfast);
        Assert.Equal(("play", 34), (skippedBreakfast.Family!.Club!.Topic, skippedBreakfast.Family.Club.MeetDay));

        var secondSeasonLate = StartDay();
        AdvanceToDay(secondSeasonLate, 92);
        StartFamilyWeek(secondSeasonLate, "demo");
        AdvanceToDay(secondSeasonLate, 112);
        Assert.Null(secondSeasonLate.Family!.Club);
        Sleep(secondSeasonLate);
        Assert.Equal(113, secondSeasonLate.Current!.Day);
        Assert.Equal(("play", 118), (secondSeasonLate.Family!.Club!.Topic, secondSeasonLate.Family.Club.MeetDay));

        // 标准新档：即使全程不陪伴、不挑纪念牌、不组牌，Day 21 仍关闭，Day 22 按首周倾向准时开启。
        foreach (var (choice, expectedTopic) in new[] { ("draw", "art"), ("demo", "play"), ("listen", "voice") })
        {
            var solo = StartDay();
            StartFamilyWeek(solo, choice);
            while (solo.Current!.Day < 21)
            {
                Assert.Null(solo.Family!.Club);
                Sleep(solo);
            }
            Assert.Equal(21, solo.Current.Day);
            Assert.Null(solo.Family!.Club);
            Do(solo, "home_walk", "kitchen");
            Reject(solo, "intent", "family_act", "club_reply|listen");
            Reject(solo, "intent", "family_act", "club_attend");

            Sleep(solo);
            Assert.Equal(22, solo.Current.Day);
            Assert.Null(solo.Family!.Deck);
            Assert.Equal(0, solo.Family.FirstCard!.Code);
            Assert.Equal((expectedTopic, "", 0, 27, "preparing", "", false, false, false),
                (solo.Family.Club!.Topic, solo.Family.Club.Reply, solo.Family.Club.ReplyDay,
                    solo.Family.Club.MeetDay, solo.Family.Club.Stage, solo.Family.Club.Memory,
                    solo.Family.Club.Here, solo.Family.Club.CanReply, solo.Family.Club.CanAttend));
        }

        // 周中活动改兴趣后选题不变（方向 A：初始倾向 art 冻结在 Day 22，周二 Day 23 陪 voice 把兴趣改为 voice，合刊仍为 art）。
        var freezeFromInnate = StartDay();
        StartFamilyWeek(freezeFromInnate, "draw");
        AdvanceToDay(freezeFromInnate, 22);
        Assert.Equal("art", freezeFromInnate.Family!.Life!.Interest);
        Assert.Equal("art", freezeFromInnate.Family.Club!.Topic);
        Sleep(freezeFromInnate);
        Do(freezeFromInnate, "home_walk", "kitchen");
        Do(freezeFromInnate, "family_act", "join_voice");
        Assert.Equal("voice", freezeFromInnate.Family!.Life!.Interest);
        Assert.Equal("art", freezeFromInnate.Family.Club!.Topic);

        // 周中活动改兴趣后选题不变（方向 B：前两周培养出 play 并冻结在 Day 22，周中陪 art 使兴趣回落为 art，跨季再改 voice，合刊始终为 play）。
        var freezeFromCultivated = StartDay();
        StartFamilyWeek(freezeFromCultivated, "draw");
        AdvanceToDay(freezeFromCultivated, 8);
        Do(freezeFromCultivated, "home_walk", "kitchen");
        Do(freezeFromCultivated, "family_act", "join_play");
        Assert.Equal("play", freezeFromCultivated.Family!.Life!.Interest);

        AdvanceToDay(freezeFromCultivated, 22);
        Assert.Equal(("play", "play"),
            (freezeFromCultivated.Family!.Life!.Interest, freezeFromCultivated.Family.Club!.Topic));
        Do(freezeFromCultivated, "home_walk", "kitchen");
        Do(freezeFromCultivated, "family_act", "join_art");
        Assert.Equal("art", freezeFromCultivated.Family!.Life!.Interest);
        Assert.Equal("play", freezeFromCultivated.Family.Club!.Topic);

        AdvanceToDay(freezeFromCultivated, 99);
        Do(freezeFromCultivated, "home_walk", "kitchen");
        Do(freezeFromCultivated, "family_act", "join_voice");
        Assert.Equal((2, "voice"),
            (freezeFromCultivated.Family!.Life!.Season, freezeFromCultivated.Family.Life.Interest));
        Assert.Equal(("play", "published", "heard"),
            (freezeFromCultivated.Family.Club!.Topic,
                freezeFromCultivated.Family.Club.Stage,
                freezeFromCultivated.Family.Club.Memory));

        var reloaded = NewGame();
        Do(reloaded, "resume", freezeFromCultivated.Current!.Id.ToString("N"));
        Assert.Equal(("voice", "play"),
            (reloaded.Family!.Life!.Interest, reloaded.Family.Club!.Topic));
    }

    [Fact]
    public void CoLocatedReplyCommitsOnceValidatesInputsAndNeverConsumesClockWeeklyJoinOrDp()
    {
        var game = StartDay();
        StartFamilyWeek(game, "demo");
        AdvanceToDay(game, 22);

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] beforeInspect = File.ReadAllBytes(path);

        // 09:00 刚醒在 bedroom（女儿在 kitchen）：查看不写档，异室不可回应。
        Assert.False(game.Family!.Club!.CanReply);
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));
        Reject(game, "not_here", "family_act", "club_reply|encourage");
        Reject(game, "not_here", "family_act", "club_reply|listen");
        Assert.Equal(beforeInspect, File.ReadAllBytes(path));

        // 走进厨房同室后开放 CanReply，且不改写原有 Family.Actions 协议。
        Do(game, "home_walk", "kitchen");
        Assert.True(game.Family!.Club!.CanReply);
        Assert.Equal(["join_art", "join_play"], game.Family.Actions);

        byte[] cleanKitchen = File.ReadAllBytes(path);
        foreach (string bad in new[]
        {
            "club_reply",
            "club_reply|",
            "club_reply|art",
            "club_reply|play",
            "club_reply|voice",
            "club_reply|attend",
            "club_reply|ENCOURAGE",
            "club_reply| encourage",
            "club_reply|listen|extra"
        })
        {
            Reject(game, "intent", "family_act", bad);
        }
        Assert.Equal(cleanKitchen, File.ReadAllBytes(path));

        // 工作日 14:00 女儿在 school，任何房间均不可远程回应；18:00 回 lounge 同室后恢复可回应。
        Do(game, "district_wait");
        Assert.Equal("school", game.Family!.Life!.Location);
        Assert.False(game.Family.Club!.CanReply);
        Reject(game, "not_here", "family_act", "club_reply|encourage");

        Do(game, "district_wait");
        Do(game, "home_walk", "lounge");
        Assert.True(game.Family!.Club!.CanReply);

        byte[] mondayLounge = File.ReadAllBytes(path);

        // 分支 A：鼓励她投稿（encourage），不扣 DP、不推进时钟、不消耗本周创作次数。
        int dpBefore = game.Current.Dp;
        var clockBefore = game.Current.Clock;
        var stageBefore = game.Family.Stage;
        var memoryBefore = game.Family.Memory;

        Do(game, "family_act", "club_reply|encourage");
        Assert.Equal(dpBefore, game.Current!.Dp);
        Assert.Equal(22, game.Current.Day);
        Assert.Equal(clockBefore, game.Current.Clock);
        Assert.Equal("", game.Family!.Life!.Joined);
        Assert.Equal(["join_art", "join_play"], game.Family.Actions);
        Assert.Equal((stageBefore, memoryBefore), (game.Family.Stage, game.Family.Memory));
        Assert.Equal(("encourage", 22, false),
            (game.Family.Club!.Reply, game.Family.Club.ReplyDay, game.Family.Club.CanReply));

        // 仅可回应一次，且本周陪伴仍可正常执行。
        Reject(game, "intent", "family_act", "club_reply|encourage");
        Reject(game, "intent", "family_act", "club_reply|listen");
        Do(game, "family_act", "join_art");
        Assert.Equal("art", game.Family!.Life!.Joined);
        Assert.Equal(("play", "encourage", 22),
            (game.Family.Club!.Topic, game.Family.Club.Reply, game.Family.Club.ReplyDay));

        // 分支 B：周六合刊当天上午 09:00（14:00 开始前）在厨房听她讲完（listen）仍合法；合刊时段到达后未回应档不可补回。
        var listenBranch = ResumeSnapshot(path, mondayLounge, id);
        AdvanceToDay(listenBranch, 27);
        Do(listenBranch, "home_walk", "kitchen");
        Assert.True(listenBranch.Family!.Club!.CanReply);
        byte[] saturdayMorning = File.ReadAllBytes(path);

        Do(listenBranch, "family_act", "club_reply|listen");
        Assert.Equal(("listen", 27, false),
            (listenBranch.Family!.Club!.Reply, listenBranch.Family.Club.ReplyDay, listenBranch.Family.Club.CanReply));
        Reject(listenBranch, "intent", "family_act", "club_reply|encourage");

        var unreplied = ResumeSnapshot(path, saturdayMorning, id);
        Do(unreplied, "district_wait");
        Assert.Equal("meeting", unreplied.Family!.Club!.Stage);
        Assert.False(unreplied.Family.Club.CanReply);
        Reject(unreplied, "intent", "family_act", "club_reply|encourage");
        Do(unreplied, "district_wait");
        Do(unreplied, "home_walk", "lounge");
        Assert.True(unreplied.Family!.Life!.Here);
        Assert.Equal("published", unreplied.Family.Club!.Stage);
        Assert.False(unreplied.Family.Club.CanReply);
        Reject(unreplied, "intent", "family_act", "club_reply|listen");
    }

    [Fact]
    public void CafeAttendancePreviewSkipAndDirectSleepDistinguishSeenFromHeardWithoutSideEffects()
    {
        var game = StartDay();
        StartFamilyWeek(game, "draw");
        AdvanceToDay(game, 27);

        // 合刊周六 09:00：女儿在 kitchen，因 14:00 要去 cafe，下一个 201 在家时段直接指向 18:00 lounge。
        Assert.Equal(("kitchen", "lounge", 27, 1080),
            (game.Family!.Life!.Location, game.Family.Life.NextLocation,
                game.Family.Life.NextDay, game.Family.Life.NextMinute));

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] satMorningSnapshot = File.ReadAllBytes(path);

        // 09:00 即使提前走到咖啡馆也未开场，不可旁听。
        Do(game, "district_move", "cafe");
        Assert.Equal(("preparing", false, false, ""),
            (game.Family!.Club!.Stage, game.Family.Club.Here, game.Family.Club.CanAttend, game.Family.Club.Memory));
        Reject(game, "intent", "family_act", "club_attend");

        // 恢复至 09:00 在家并推进到 14:00（840）：此时她在 cafe，201 卡牌房无分身。
        game = ResumeSnapshot(path, satMorningSnapshot, id);
        Do(game, "district_wait");
        Do(game, "home_walk", "entry");
        Do(game, "home_walk", "cards");
        Assert.Equal(("cafe", false), (game.Family!.Life!.Location, game.Family.Life.Here));
        Assert.Equal(("meeting", false, false, ""),
            (game.Family.Club!.Stage, game.Family.Club.Here, game.Family.Club.CanAttend, game.Family.Club.Memory));
        Reject(game, "not_here", "family_act", "join_voice");
        Reject(game, "not_here", "family_act", "club_attend");

        // 日历与家庭状态预览只读，不移动角色、不写档。
        byte[] satAfternoonHome = File.ReadAllBytes(path);
        _ = game.Outings.ToArray();
        _ = game.Family;
        Assert.Equal("home", game.Current!.Clock.Place);
        Assert.Equal(satAfternoonHome, File.ReadAllBytes(path));

        // 仅到咖啡馆不算亲历；非法指令拒绝且不写档。
        Do(game, "district_move", "cafe");
        Assert.Equal(("meeting", true, true, ""),
            (game.Family!.Club!.Stage, game.Family.Club.Here, game.Family.Club.CanAttend, game.Family.Club.Memory));
        byte[] atCafeBeforeConfirm = File.ReadAllBytes(path);
        foreach (string bad in new[] { "club_attend|", "club_attend|cafe", "club_attend|seen", "CLUB_ATTEND" })
            Reject(game, "intent", "family_act", bad);
        Assert.Equal(atCafeBeforeConfirm, File.ReadAllBytes(path));

        // 分支 1：主动确认旁听 → 记作亲历（seen），不扣时钟、陪伴、DP，跨夜读档一致。
        var seen = ResumeSnapshot(path, atCafeBeforeConfirm, id);
        int dpBefore = seen.Current!.Dp;
        var clockBefore = seen.Current.Clock;
        Do(seen, "family_act", "club_attend");
        Assert.Equal(dpBefore, seen.Current!.Dp);
        Assert.Equal(clockBefore, seen.Current.Clock);
        Assert.Equal("", seen.Family!.Life!.Joined);
        Assert.Equal(("witnessed", "seen", true, false),
            (seen.Family.Club!.Stage, seen.Family.Club.Memory, seen.Family.Club.Here, seen.Family.Club.CanAttend));
        Reject(seen, "intent", "family_act", "club_attend");

        Do(seen, "district_move", "shop");
        Assert.Equal(("witnessed", "seen", false, false),
            (seen.Family!.Club!.Stage, seen.Family.Club.Memory, seen.Family.Club.Here, seen.Family.Club.CanAttend));
        Sleep(seen);
        var seenReload = NewGame();
        Do(seenReload, "resume", id);
        Assert.Equal(("published", "seen", false, false),
            (seenReload.Family!.Club!.Stage, seenReload.Family.Club.Memory,
                seenReload.Family.Club.Here, seenReload.Family.Club.CanAttend));
        Assert.Equal(dpBefore, seenReload.Current!.Dp);

        // 分支 2：已到咖啡馆但未确认旁听即跳过时段（14:00 -> 18:00） → 转述（heard）。
        var skippedPeriod = ResumeSnapshot(path, atCafeBeforeConfirm, id);
        Do(skippedPeriod, "district_wait");
        Assert.Equal(1080, skippedPeriod.Current!.Clock.Minute);
        Assert.Equal(("published", "heard", false, false),
            (skippedPeriod.Family!.Club!.Stage, skippedPeriod.Family.Club.Memory,
                skippedPeriod.Family.Club.Here, skippedPeriod.Family.Club.CanAttend));
        Reject(skippedPeriod, "intent", "family_act", "club_attend");
        Sleep(skippedPeriod);
        var skippedReload = NewGame();
        Do(skippedReload, "resume", id);
        Assert.Equal(("published", "heard"),
            (skippedReload.Family!.Club!.Stage, skippedReload.Family.Club.Memory));

        // 分支 3：14:00 身处咖啡馆未确认旁听直接睡觉 → 转述（heard）。
        var sleptAtCafe = ResumeSnapshot(path, atCafeBeforeConfirm, id);
        Sleep(sleptAtCafe);
        var sleptAtCafeReload = NewGame();
        Do(sleptAtCafeReload, "resume", id);
        Assert.Equal((27, "published", "heard"),
            (sleptAtCafeReload.Family!.Club!.MeetDay,
                sleptAtCafeReload.Family.Club.Stage,
                sleptAtCafeReload.Family.Club.Memory));

        // 分支 4：合刊当天上午 09:00 在卧室直接睡觉跨夜跳过 → 不顺延、不扣费，直接出刊记转述（heard）。
        var sleptFromMorning = ResumeSnapshot(path, satMorningSnapshot, id);
        Sleep(sleptFromMorning);
        var morningReload = NewGame();
        Do(morningReload, "resume", id);
        Assert.Equal((27, "published", "heard"),
            (morningReload.Family!.Club!.MeetDay,
                morningReload.Family.Club.Stage,
                morningReload.Family.Club.Memory));
        Assert.Equal(Pack.StartingDp, morningReload.Current!.Dp);
    }

    [Fact]
    public void MakeupDeferralFutureMakeupProtectionAndRivalPracticeConflictsPreserveReloadValidity()
    {
        // 1. 首周补约先占用第四周周六（Day 27 14:00）时，纸船社自动顺延至 Day 34；若 Day 27 补约再次失约，日后补约亦不可抢已定 Day 34 社团档。
        var earlyMakeup = StartDay();
        StartFamilyWeek(earlyMakeup, "draw");
        Sleep(earlyMakeup);
        Sleep(earlyMakeup);
        Do(earlyMakeup, "family_act", "accept");
        AdvanceToDay(earlyMakeup, 21);
        Do(earlyMakeup, "district_wait");
        Do(earlyMakeup, "district_wait");
        Do(earlyMakeup, "family_act", "apologize");
        Assert.Equal(("repair", "sat14", 27),
            (earlyMakeup.Family!.Stage, earlyMakeup.Family.Meeting, earlyMakeup.Current!.Family!.MeetingDay));

        Sleep(earlyMakeup);
        Assert.Equal(22, earlyMakeup.Current!.Day);
        Assert.Equal(34, earlyMakeup.Family!.Club!.MeetDay);

        AdvanceToDay(earlyMakeup, 27);
        string earlyId = earlyMakeup.Current.Id.ToString("N");
        string earlyPath = Path.Combine(ProfileRoot, earlyId + ".json");
        byte[] day27Morning = File.ReadAllBytes(earlyPath);

        // 分支 1A：Day 27 14:00 去 shop 兑现首周补约（这一时段她在 shop，不在 cafe），Day 34 14:00 再去 cafe 亲历纸船社。
        Do(earlyMakeup, "district_wait");
        Assert.Equal(("shop", "preparing"),
            (earlyMakeup.Family!.Life!.Location, earlyMakeup.Family.Club!.Stage));
        Do(earlyMakeup, "district_move", "cafe");
        Reject(earlyMakeup, "intent", "family_act", "club_attend");
        Do(earlyMakeup, "district_move", "shop");
        Do(earlyMakeup, "family_act", "repair");
        Assert.Equal(("repaired", "missed"), (earlyMakeup.Family!.Stage, earlyMakeup.Family.Memory));

        AdvanceToDay(earlyMakeup, 34);
        Do(earlyMakeup, "district_wait");
        Do(earlyMakeup, "district_move", "cafe");
        Do(earlyMakeup, "family_act", "club_attend");
        Sleep(earlyMakeup);
        var earlyReload = NewGame();
        Do(earlyReload, "resume", earlyId);
        Assert.Equal(("repaired", "missed", 34, "published", "seen"),
            (earlyReload.Family!.Stage, earlyReload.Family.Memory,
                earlyReload.Family.Club!.MeetDay, earlyReload.Family.Club.Stage, earlyReload.Family.Club.Memory));

        // 分支 1B：若 Day 27 补约再次错过，到周日 Day 28 18:00 再次道歉时，不能抢已定的 Day 34 社团档，应排到周日 Day 35（sun14）。
        var missedRepairAgain = ResumeSnapshot(earlyPath, day27Morning, earlyId);
        Sleep(missedRepairAgain);
        Assert.Equal(28, missedRepairAgain.Current!.Day);
        Assert.Equal("missed", missedRepairAgain.Family!.Stage);
        Do(missedRepairAgain, "district_wait");
        Do(missedRepairAgain, "district_wait");
        Do(missedRepairAgain, "family_act", "apologize");
        Assert.Equal(("repair", "sun14", 35, 34),
            (missedRepairAgain.Family!.Stage, missedRepairAgain.Family.Meeting,
                missedRepairAgain.Current!.Family!.MeetingDay, missedRepairAgain.Family.Club!.MeetDay));
        var missedAgainReload = NewGame();
        Do(missedAgainReload, "resume", earlyId);
        Assert.Equal((35, 34),
            (missedAgainReload.Current!.Family!.MeetingDay, missedAgainReload.Family!.Club!.MeetDay));

        // 2. 第四周波段开启后才首次为首周失约道歉：无论在周一、周六上午还是周六 14:00 当场道歉，均避开 Day 27 社团档改排周日 Day 28。
        var lateMakeup = StartDay();
        StartFamilyWeek(lateMakeup, "listen");
        Sleep(lateMakeup);
        Sleep(lateMakeup);
        Do(lateMakeup, "family_act", "accept");
        AdvanceToDay(lateMakeup, 27);
        Do(lateMakeup, "district_wait");
        Assert.Equal(("missed", "meeting", 27),
            (lateMakeup.Family!.Stage, lateMakeup.Family.Club!.Stage, lateMakeup.Family.Club.MeetDay));
        Do(lateMakeup, "family_act", "apologize");
        Assert.Equal(("repair", "sun14", 28, "meeting", 27),
            (lateMakeup.Family!.Stage, lateMakeup.Family.Meeting,
                lateMakeup.Current!.Family!.MeetingDay, lateMakeup.Family.Club!.Stage, lateMakeup.Family.Club.MeetDay));
        Do(lateMakeup, "district_move", "cafe");
        Do(lateMakeup, "family_act", "club_attend");
        Sleep(lateMakeup);
        Do(lateMakeup, "district_wait");
        Do(lateMakeup, "district_move", "shop");
        Do(lateMakeup, "family_act", "repair");
        var lateMakeupReload = NewGame();
        Do(lateMakeupReload, "resume", lateMakeup.Current!.Id.ToString("N"));
        Assert.Equal(("repaired", 27, "published", "seen"),
            (lateMakeupReload.Family!.Stage, lateMakeupReload.Family.Club!.MeetDay,
                lateMakeupReload.Family.Club.Stage, lateMakeupReload.Family.Club.Memory));

        // 3. 宿敌约练冲突、撤回、跨夜跳过，以及真实在场亲历后同一时段改约宿敌的读档校验。
        var rivalFlow = StartDay();
        StartFamilyWeek(rivalFlow, "demo");
        AdvanceToDay(rivalFlow, 26);

        // 周五（Day 26）先把白栞改约到周六 14:00（next_840），此时社团投影顺延至 Day 34；即使周五做了本周陪伴，只要在周六 14:00 前取消约练，社团仍应恢复原档 Day 27。
        Do(rivalFlow, "invite_book", "shiori|840");
        Do(rivalFlow, "invite_book", "shiori|next_840");
        Assert.Equal(34, rivalFlow.Family!.Club!.MeetDay);
        Do(rivalFlow, "home_walk", "kitchen");
        Do(rivalFlow, "family_act", "join_play");
        Do(rivalFlow, "invite_decline", "shiori");
        Assert.Equal(27, rivalFlow.Family!.Club!.MeetDay);

        Sleep(rivalFlow);
        Assert.Equal(27, rivalFlow.Current!.Day);
        string rivalId = rivalFlow.Current.Id.ToString("N");
        string rivalPath = Path.Combine(ProfileRoot, rivalId + ".json");
        byte[] day27CleanMorning = File.ReadAllBytes(rivalPath);

        // 分支 3A：周六上午约白栞 14:00（840）并真正赴约对局 → 约练与社团在场不能分身，同档去咖啡馆不可旁听，读档合法且社团顺延至 Day 34。
        Do(rivalFlow, "invite_book", "shiori|840");
        Assert.Equal(34, rivalFlow.Family!.Club!.MeetDay);
        Do(rivalFlow, "invite_go", "shiori");
        Do(rivalFlow, "district_wait");
        Do(rivalFlow, "invite_join", "shiori");
        Do(rivalFlow, "back");
        Assert.Equal(840, rivalFlow.Current!.Clock.Minute);
        Do(rivalFlow, "district_move", "cafe");
        Assert.Equal(("preparing", 34, false),
            (rivalFlow.Family!.Club!.Stage, rivalFlow.Family.Club.MeetDay, rivalFlow.Family.Club.CanAttend));
        Reject(rivalFlow, "intent", "family_act", "club_attend");
        var afterDuelReload = NewGame();
        Do(afterDuelReload, "resume", rivalId);
        Assert.Equal(34, afterDuelReload.Family!.Club!.MeetDay);

        // 分支 3B：周六上午约白栞 14:00（840）后直接睡觉跨夜跳过 → 白栞记缺席，社团顺延至 Day 34 并保持读档通过。
        var overnightConflict = ResumeSnapshot(rivalPath, day27CleanMorning, rivalId);
        Do(overnightConflict, "invite_book", "shiori|840");
        Sleep(overnightConflict);
        var overnightReload = NewGame();
        Do(overnightReload, "resume", rivalId);
        Assert.Equal(PracticeState.Missed, overnightReload.Current!.YesterdayPractice!.State);
        Assert.Equal((34, "preparing", ""),
            (overnightReload.Family!.Club!.MeetDay,
                overnightReload.Family.Club.Stage,
                overnightReload.Family.Club.Memory));

        // 分支 3C：真实在场亲历纸船社（Day 27 14:00）后，在同一 14:00 时段内对两位宿敌执行预约、跨日改约与取消，立即读档及跨日读档均不得被拒。
        var sameSlotReschedule = ResumeSnapshot(rivalPath, day27CleanMorning, rivalId);
        Do(sameSlotReschedule, "invite_book", "shiori|1080");
        Do(sameSlotReschedule, "district_wait");
        Do(sameSlotReschedule, "district_move", "cafe");
        Do(sameSlotReschedule, "family_act", "club_attend");
        Assert.Equal(("witnessed", "seen"),
            (sameSlotReschedule.Family!.Club!.Stage, sameSlotReschedule.Family.Club.Memory));

        // 同一 14:00 时段：把白栞从今日 18:00 改约至明日 14:00（next_840），再给林飒预约今日 18:00、改约明日 18:00 并取消，每步落盘均可正常读档。
        Do(sameSlotReschedule, "invite_book", "shiori|next_840");
        var midReload1 = NewGame();
        Do(midReload1, "resume", rivalId);
        Assert.Equal(("witnessed", "seen", 27),
            (midReload1.Family!.Club!.Stage, midReload1.Family.Club.Memory, midReload1.Family.Club.MeetDay));

        Do(sameSlotReschedule, "invite_book", "hayate|1080");
        var midReload2 = NewGame();
        Do(midReload2, "resume", rivalId);
        Assert.Equal(("witnessed", "seen"),
            (midReload2.Family!.Club!.Stage, midReload2.Family.Club.Memory));

        Do(sameSlotReschedule, "invite_book", "hayate|next_1080");
        var midReload3 = NewGame();
        Do(midReload3, "resume", rivalId);
        Assert.Equal(("witnessed", "seen"),
            (midReload3.Family!.Club!.Stage, midReload3.Family.Club.Memory));

        Do(sameSlotReschedule, "invite_decline", "hayate");
        var midReload4 = NewGame();
        Do(midReload4, "resume", rivalId);
        Assert.Equal(("witnessed", "seen"),
            (midReload4.Family!.Club!.Stage, midReload4.Family.Club.Memory));

        Sleep(sameSlotReschedule);
        var nextMorningReload = NewGame();
        Do(nextMorningReload, "resume", rivalId);
        Assert.Equal((27, "published", "seen"),
            (nextMorningReload.Family!.Club!.MeetDay,
                nextMorningReload.Family.Club.Stage,
                nextMorningReload.Family.Club.Memory));
        Assert.Equal(840, nextMorningReload.Current!.Practice!.Minute);

        // 4. 连环补约与约练双冲突：Day 27 上午先因周日（Day 28）已约林飒，首周补约排到下周六 Day 34；随后又约白栞占掉今日 Day 27 14:00，纸船社自动跳过已被补约占用的 Day 34 顺延至 Day 41，跨夜读档合法。
        var cascade = StartDay();
        StartFamilyWeek(cascade, "draw");
        Sleep(cascade);
        Sleep(cascade);
        Do(cascade, "family_act", "accept");
        AdvanceToDay(cascade, 27);
        Do(cascade, "invite_book", "hayate|1080");
        Do(cascade, "invite_book", "hayate|next_840");
        Do(cascade, "family_act", "apologize");
        Assert.Equal((34, 27), (cascade.Current!.Family!.MeetingDay, cascade.Family!.Club!.MeetDay));

        Do(cascade, "invite_book", "shiori|840");
        Assert.Equal(41, cascade.Family!.Club!.MeetDay);
        Sleep(cascade);
        var cascadeReload = NewGame();
        Do(cascadeReload, "resume", cascade.Current.Id.ToString("N"));
        Assert.Equal((34, 41, "preparing"),
            (cascadeReload.Current!.Family!.MeetingDay,
                cascadeReload.Family!.Club!.MeetDay,
                cascadeReload.Family.Club.Stage));
    }

    [Fact]
    public void LegacySavesLoadWithoutBackfillPoollessCampaignWorksAndTamperedClubFieldsAreRejected()
    {
        // 1. 旧版存档（无 Club* 字段）：分别在 Day 22（第四周周一）与已越过原第四周周六的 Day 35 读档，均不补写磁盘并正确冻结/顺延。
        var baseGame = StartDay();
        StartFamilyWeek(baseGame, "draw");
        AdvanceToDay(baseGame, 8);
        Do(baseGame, "home_walk", "kitchen");
        Do(baseGame, "family_act", "join_art");
        AdvanceToDay(baseGame, 15);
        Do(baseGame, "home_walk", "kitchen");
        Do(baseGame, "family_act", "join_voice");
        AdvanceToDay(baseGame, 22);

        string id = baseGame.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        var legacyWeek4Node = JsonNode.Parse(File.ReadAllText(path))!;
        var familyObj = legacyWeek4Node["Profile"]!["Family"]!.AsObject();
        familyObj.Remove("ClubTopic");
        familyObj.Remove("ClubReply");
        familyObj.Remove("ClubReplyDay");
        familyObj.Remove("ClubMeetDay");
        familyObj.Remove("ClubAttended");
        File.WriteAllText(path, legacyWeek4Node.ToJsonString());
        byte[] legacyWeek4Bytes = File.ReadAllBytes(path);

        var resumedWeek4 = NewGame();
        Do(resumedWeek4, "resume", id);
        Assert.Equal(legacyWeek4Bytes, File.ReadAllBytes(path));
        Assert.Equal(("art", 27, "preparing", ""),
            (resumedWeek4.Family!.Club!.Topic, resumedWeek4.Family.Club.MeetDay,
                resumedWeek4.Family.Club.Stage, resumedWeek4.Family.Club.Memory));

        // 旧档在未补写状态下直接在 Day 22 做 join_voice 使兴趣翻转为 voice，Club.Topic 仍须先按当日原兴趣冻结为 art。
        Do(resumedWeek4, "home_walk", "kitchen");
        Do(resumedWeek4, "family_act", "join_voice");
        Assert.Equal("voice", resumedWeek4.Family!.Life!.Interest);
        Assert.Equal("art", resumedWeek4.Family.Club!.Topic);

        // 旧档已在 Day 35（第五周周日）升级读入时，不把过去未开放过的 Day 27 判成错过，而是安排最近可用周六 Day 41。
        var legacyDay35Node = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(legacyWeek4Bytes))!;
        legacyDay35Node["Profile"]!["Day"] = 35;
        File.WriteAllText(path, legacyDay35Node.ToJsonString());
        byte[] legacyDay35Bytes = File.ReadAllBytes(path);

        var resumedDay35 = NewGame();
        Do(resumedDay35, "resume", id);
        Assert.Equal(legacyDay35Bytes, File.ReadAllBytes(path));
        Assert.Equal(("art", 41, "preparing", ""),
            (resumedDay35.Family!.Club!.Topic, resumedDay35.Family.Club.MeetDay,
                resumedDay35.Family.Club.Stage, resumedDay35.Family.Club.Memory));

        // 旧档恰在周六 Day 27 14:00（840）已约宿敌时读入：女儿已在 201 卡牌房，陪伴落盘后即便同档把宿敌改到明日，女儿也不得同档瞬移分身去咖啡馆。
        var legacySatAfternoonNode = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(legacyWeek4Bytes))!;
        legacySatAfternoonNode["Profile"]!["Day"] = 27;
        legacySatAfternoonNode["Profile"]!["Clock"]!["Minute"] = 840;
        legacySatAfternoonNode["Profile"]!["Home"]!["Room"] = "cards";
        legacySatAfternoonNode["Profile"]!["Practice"] = JsonNode.Parse(
            """{"RivalId":"shiori","Minute":840,"Place":"shop","State":0}""");
        File.WriteAllText(path, legacySatAfternoonNode.ToJsonString());

        var resumedSatAfternoon = NewGame();
        Do(resumedSatAfternoon, "resume", id);
        Assert.Equal(("cards", 34),
            (resumedSatAfternoon.Family!.Life!.Location, resumedSatAfternoon.Family.Club!.MeetDay));
        Do(resumedSatAfternoon, "family_act", "join_voice");
        Do(resumedSatAfternoon, "invite_book", "shiori|next_840");
        Assert.Equal(("cards", 34),
            (resumedSatAfternoon.Family!.Life!.Location, resumedSatAfternoon.Family.Club!.MeetDay));
        var resumedSatReload = NewGame();
        Do(resumedSatReload, "resume", id);
        Assert.Equal(34, resumedSatReload.Family!.Club!.MeetDay);

        // 2. 无卡池 Campaign(Pack, ProfileRoot) 完整回应、旁听、值相等与跨会话重载。
        var poolless = new Campaign(Pack, ProfileRoot);
        var solo = poolless.Create("无池纸船社", EraGender.Female, Pack.Decks[0].Id);
        poolless.AtHome("home_walk", "lounge");
        poolless.ActFamily("start|小满|妈妈");
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily("draw");
        while (poolless.Current!.Day < 22) poolless.NextDay();
        poolless.AtHome("home_walk", "kitchen");
        poolless.ActFamily("club_reply|encourage");
        while (poolless.Current!.Day < 27) poolless.NextDay();
        poolless.WaitUntilNextPeriod();
        poolless.MoveTo("cafe");
        poolless.ActFamily("club_attend");

        var expectedView = poolless.Family!;
        var clonedView = expectedView with
        {
            Actions = [.. expectedView.Actions],
            Club = expectedView.Club! with { }
        };
        Assert.Equal(expectedView, clonedView);
        Assert.Equal(expectedView.GetHashCode(), clonedView.GetHashCode());

        poolless.NextDay();
        var poollessReload = new Campaign(Pack, ProfileRoot);
        poollessReload.Resume(solo.Id);
        Assert.Equal(("art", "encourage", 22, 27, "published", "seen"),
            (poollessReload.Family!.Club!.Topic, poollessReload.Family.Club.Reply,
                poollessReload.Family.Club.ReplyDay, poollessReload.Family.Club.MeetDay,
                poollessReload.Family.Club.Stage, poollessReload.Family.Club.Memory));

        // 3. 坏档校验：逐项篡改 ClubTopic、ClubReply、ClubReplyDay、ClubMeetDay、ClubAttended 与冲突预约，均须被拒绝。
        string soloId = solo.Id.ToString("N");
        string soloPath = Path.Combine(ProfileRoot, soloId + ".json");
        string cleanJson = File.ReadAllText(soloPath);

        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["Day"] = 21,
            doc =>
            {
                doc["Profile"]!["Day"] = 27;
                doc["Profile"]!["Clock"]!["Minute"] = 540;
            },
            doc => doc["Profile"]!["Family"]!["ClubTopic"] = "",
            doc => doc["Profile"]!["Family"]!["ClubTopic"] = "draw",
            doc => doc["Profile"]!["Family"]!["ClubTopic"] = "play",
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["JoinedWeek"] = 2;
                f["JoinedTopic"] = "art";
                f["LifeSeason"] = 1;
                f["Art"] = 1;
                f["SeasonInterest"] = "art";
                f["ClubTopic"] = "voice";
            },
            doc => doc["Profile"]!["Family"]!["ClubMeetDay"] = 0,
            doc => doc["Profile"]!["Family"]!["ClubMeetDay"] = 20,
            doc => doc["Profile"]!["Family"]!["ClubMeetDay"] = 28,
            doc => doc["Profile"]!["Family"]!["ClubMeetDay"] = 55,
            doc => doc["Profile"]!["Family"]!["ClubReply"] = "art",
            doc => doc["Profile"]!["Family"]!["ClubReply"] = "",
            doc => doc["Profile"]!["Family"]!["ClubReplyDay"] = 0,
            doc => doc["Profile"]!["Family"]!["ClubReplyDay"] = 21,
            doc => doc["Profile"]!["Family"]!["ClubReplyDay"] = 29,
            doc =>
            {
                doc["Profile"]!["Day"] = 29;
                doc["Profile"]!["Family"]!["ClubReplyDay"] = 28;
            },
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["ClubTopic"] = "";
                f["ClubMeetDay"] = 0;
            },
            doc =>
            {
                var f = doc["Profile"]!["Family"]!;
                f["Reply"] = "accept";
                f["Meeting"] = "sat14";
                f["MeetingDay"] = 27;
                f["MeetingMinute"] = 840;
                f["Outcome"] = "repaired";
            },
            doc =>
            {
                doc["Profile"]!["YesterdayPractice"] = JsonNode.Parse(
                    """{"RivalId":"shiori","Minute":840,"Place":"shop","State":1}""");
            },
            doc =>
            {
                doc["Profile"]!["Family"]!["ClubAttended"] = false;
                doc["Profile"]!["YesterdayPractice"] = JsonNode.Parse(
                    """{"RivalId":"shiori","Minute":840,"Place":"shop","State":2}""");
            }
        })
        {
            var node = JsonNode.Parse(cleanJson)!;
            corrupt(node);
            File.WriteAllText(soloPath, node.ToJsonString());
            Reject(NewGame(), "profile", "resume", soloId);
        }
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
