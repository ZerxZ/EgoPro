using System.Text.Json.Nodes;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyTests : StarCityCase
{
    [Fact]
    public void OptInRequiresLoungeValidNamesAndNeverTouchesBedroomsLeasesOrDp()
    {
        var lobby = NewLobby();
        Assert.Null(lobby.Story.Family);
        lobby.Act(lobby.Revision, "enter");
        lobby.Act(lobby.Revision, "new");
        if (lobby.Area == EgoPro.Lobby.Area.Conversation)
            lobby.Act(lobby.Revision, "skip");
        Assert.Null(lobby.Story.Family);
        lobby.Act(lobby.Revision, "register", "决斗者", "female");
        Assert.Null(lobby.Story.Family);
        lobby.Act(lobby.Revision, "skip");
        Assert.Null(lobby.Story.Family);
        lobby.Act(lobby.Revision, "choose", Pack.Decks[0].Id);
        lobby.Act(lobby.Revision, "skip");

        var game = lobby.Story;
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal("off", game.Family!.Stage);
        Assert.Equal(0, game.Family.StartDay);
        Assert.Empty(game.Family.Actions);

        Reject(game, "not_here", "family_act", "start|星奈|妈妈");
        lobby.Act(lobby.Revision, "home_walk", "lounge");
        Assert.Equal(["start"], game.Family!.Actions);

        // 即使把其余五间空卧全部安排给室友，也不妨碍开启家庭线。
        lobby.Act(lobby.Revision, "home_invite", "shiori|bedroom2");
        lobby.Act(lobby.Revision, "home_invite", "hayate|bedroom3");
        lobby.Act(lobby.Revision, "home_invite", "tushan_qingzhi|bedroom4");
        lobby.Act(lobby.Revision, "home_invite", "tushan_feiying|bedroom5");

        Reject(game, "intent", "family_act", "start");
        Reject(game, "intent", "family_act", "start|星奈");
        Reject(game, "name", "family_act", "start||妈妈");
        Reject(game, "name", "family_act", "start|星奈|   ");
        Reject(game, "name", "family_act", "start|一二三四五六七八九十一二三|妈妈");

        int dpBefore = game.Current!.Dp;
        long stale = lobby.Revision;
        lobby.Act(lobby.Revision, "family_act", "start| 星奈 | 妈妈 ");
        Assert.Equal("error.stale",
            Assert.Throws<CampaignException>(() => lobby.Act(stale, "family_act", "start|星奈|妈妈")).Key);
        Reject(game, "intent", "family_act", "start|星奈|妈妈");

        var family = game.Family!;
        Assert.Equal(("星奈", "妈妈", "breakfast", 1), (family.Name, family.Address, family.Stage, family.StartDay));
        Assert.Empty(family.Actions);
        Assert.Equal(dpBefore, game.Current!.Dp);
        Assert.Empty(game.Current.Tenancy.Leases);
        Assert.Equal(4, game.Current.Housemates.Count);

        // 离开沙盒 City 页面时 Family 为空引用，返回后恢复并可跨读档保留。
        Do(game, "rest");
        Assert.Null(game.Family);
        Do(game, "back");
        Assert.NotNull(game.Family);

        var resumed = NewGame();
        Do(resumed, "resume", game.Current.Id.ToString("N"));
        Assert.Equal(("星奈", "妈妈", "breakfast", 1),
            (resumed.Family!.Name, resumed.Family.Address, resumed.Family.Stage, resumed.Family.StartDay));
    }

    [Fact]
    public void LateEnablementOrSkippedMondayBreakfastWaitsCleanlyForNextMondayWithoutPenalty()
    {
        var unstarted = StartDay();
        for (int day = 1; day < 8; day++) Sleep(unstarted);
        Assert.Equal("off", unstarted.Family!.Stage);
        Assert.Equal(Pack.StartingDp, unstarted.Current!.Dp);

        var late = StartDay();
        Sleep(late);
        Sleep(late);
        Assert.Equal(3, late.Current!.Day);
        Do(late, "home_walk", "lounge");
        Do(late, "family_act", "start|初夏|爸爸");
        Assert.Equal(("waiting", 8), (late.Family!.Stage, late.Family.StartDay));
        Assert.Empty(late.Family.Actions);
        Do(late, "home_walk", "kitchen");
        Reject(late, "intent", "family_act", "draw");

        while (late.Current!.Day < 8)
        {
            Assert.Equal("waiting", late.Family!.Stage);
            Sleep(late);
        }
        Assert.Equal("breakfast", late.Family!.Stage);
        Do(late, "home_walk", "kitchen");
        Assert.Equal(["draw", "demo", "listen"], late.Family!.Actions);
        Do(late, "family_act", "demo");
        Assert.Equal(("preparing", "demo"), (late.Family!.Stage, late.Family.Choice));

        // 周一开启但未去厨房吃早餐，跨日同次存档顺延至下周一，不记失约。
        var skipped = StartDay();
        Do(skipped, "home_walk", "lounge");
        Do(skipped, "family_act", "start|初夏|爸爸");
        Sleep(skipped);
        var reloaded = NewGame();
        Do(reloaded, "resume", skipped.Current!.Id.ToString("N"));
        Assert.Equal(("waiting", 8, "", ""),
            (reloaded.Family!.Stage, reloaded.Family.StartDay, reloaded.Family.Outcome, reloaded.Family.Memory));
    }

    [Fact]
    public void FourBranchesAndMakeupProduceAccurateSingleCardMemoryFromOneWednesdaySave()
    {
        var baseGame = StartDay();
        Do(baseGame, "home_walk", "lounge");
        Do(baseGame, "family_act", "start|小星|姐姐");
        Reject(baseGame, "not_here", "family_act", "draw");
        Do(baseGame, "home_walk", "kitchen");
        Assert.Equal(["draw", "demo", "listen"], baseGame.Family!.Actions);
        Do(baseGame, "family_act", "draw");
        Reject(baseGame, "intent", "family_act", "listen");
        Assert.Equal("preparing", baseGame.Family!.Stage);
        Sleep(baseGame);
        Assert.Equal("preparing", baseGame.Family!.Stage);
        Sleep(baseGame);
        Assert.Equal("invitation", baseGame.Family!.Stage);
        Assert.Equal(["accept", "reschedule", "reschedule_sat", "decline"], baseGame.Family!.Actions);

        string id = baseGame.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] wednesdaySnapshot = File.ReadAllBytes(path);

        // 分支 1：明确答应周五 18:00，到点身处 shop 手动到场 → 亲历（witnessed）
        var witnessed = ResumeSnapshot(path, wednesdaySnapshot, id);
        Do(witnessed, "family_act", "accept");
        Assert.Equal(("booked", "accept", "fri18"),
            (witnessed.Family!.Stage, witnessed.Family.Reply, witnessed.Family.Meeting));
        Reject(witnessed, "intent", "family_act", "accept");
        Reject(witnessed, "intent", "family_act", "attend");
        Sleep(witnessed);
        Sleep(witnessed);
        // 周五上午/下午或不在 shop 均不可提前签到
        Do(witnessed, "district_move", "shop");
        Reject(witnessed, "intent", "family_act", "attend");
        Do(witnessed, "district_wait");
        Reject(witnessed, "intent", "family_act", "attend");
        Do(witnessed, "district_wait");
        Do(witnessed, "district_move", "street");
        Assert.DoesNotContain("attend", witnessed.Family!.Actions);
        Reject(witnessed, "not_here", "family_act", "attend");
        Do(witnessed, "district_move", "shop");
        Assert.Contains("attend", witnessed.Family!.Actions);
        Assert.Contains("spectate", witnessed.Family.Actions);
        int dp = witnessed.Current!.Dp;
        Do(witnessed, "family_act", "attend");
        Reject(witnessed, "intent", "family_act", "attend");
        Assert.Equal(("attended", "witnessed", ""),
            (witnessed.Family!.Stage, witnessed.Family.Outcome, witnessed.Family.Memory));
        Assert.Equal(dp, witnessed.Current.Dp);
        Sleep(witnessed);
        Assert.Equal(("memory", "witnessed", "witnessed"),
            (witnessed.Family!.Stage, witnessed.Family.Outcome, witnessed.Family.Memory));
        Assert.Empty(witnessed.Family.Actions);
        Sleep(witnessed);
        var witnessedReload = NewGame();
        Do(witnessedReload, "resume", id);
        Assert.Equal(("memory", "witnessed", "witnessed"),
            (witnessedReload.Family!.Stage, witnessedReload.Family.Outcome, witnessedReload.Family.Memory));

        // 分支 2：尊重她决定只旁观 → 陪她旁观（spectate）
        var spectate = ResumeSnapshot(path, wednesdaySnapshot, id);
        Do(spectate, "family_act", "reschedule");
        Assert.Equal(("booked", "reschedule", "fri14"),
            (spectate.Family!.Stage, spectate.Family.Reply, spectate.Family.Meeting));
        Sleep(spectate);
        Sleep(spectate);
        Do(spectate, "district_wait");
        Do(spectate, "district_move", "shop");
        Do(spectate, "family_act", "spectate");
        Assert.Equal(("attended", "spectate", ""),
            (spectate.Family!.Stage, spectate.Family.Outcome, spectate.Family.Memory));
        Sleep(spectate);
        Assert.Equal(("memory", "spectate", "spectate"),
            (spectate.Family!.Stage, spectate.Family.Outcome, spectate.Family.Memory));

        // 分支 3A：提前说明缺席（含预约后改取消） → 转述（hearsay）
        var declined = ResumeSnapshot(path, wednesdaySnapshot, id);
        Do(declined, "family_act", "accept");
        Do(declined, "family_act", "decline");
        Assert.Equal(("declined", "decline", "", "declined", ""),
            (declined.Family!.Stage, declined.Family.Reply, declined.Family.Meeting,
                declined.Family.Outcome, declined.Family.Memory));
        Reject(declined, "intent", "family_act", "accept");
        Sleep(declined);
        Sleep(declined);
        Sleep(declined);
        Assert.Equal(("memory", "declined", "hearsay"),
            (declined.Family!.Stage, declined.Family.Outcome, declined.Family.Memory));

        // 分支 3B：忽略可选星讯不回复 → 不罚、不计失约，周六记转述（hearsay）
        var ignored = ResumeSnapshot(path, wednesdaySnapshot, id);
        Sleep(ignored);
        Sleep(ignored);
        Sleep(ignored);
        var ignoredReload = NewGame();
        Do(ignoredReload, "resume", id);
        Assert.Equal(("memory", "", "ignored", "hearsay"),
            (ignoredReload.Family!.Stage, ignoredReload.Family.Reply,
                ignoredReload.Family.Outcome, ignoredReload.Family.Memory));
        Assert.Empty(ignoredReload.Family.Actions);

        // 分支 4：答应后即便站在 shop 未手动到场即入睡也计失约 → 道歉并赴真实补约（missed → repair → repaired）
        var missed = ResumeSnapshot(path, wednesdaySnapshot, id);
        Do(missed, "family_act", "accept");
        Sleep(missed);
        Sleep(missed);
        Do(missed, "district_move", "shop");
        Do(missed, "district_wait");
        Do(missed, "district_wait");
        Sleep(missed);
        Assert.Equal(("missed", "missed", "missed"),
            (missed.Family!.Stage, missed.Family.Outcome, missed.Family.Memory));
        Reject(missed, "intent", "family_act", "decline");
        Assert.Equal(["apologize"], missed.Family.Actions);
        Do(missed, "family_act", "apologize");
        Assert.Equal(("repair", "sat14", "missed", "missed"),
            (missed.Family!.Stage, missed.Family.Meeting, missed.Family.Outcome, missed.Family.Memory));
        Reject(missed, "intent", "family_act", "repair");
        Do(missed, "district_wait");
        Reject(missed, "not_here", "family_act", "repair");
        Do(missed, "district_move", "shop");
        Assert.Equal(["repair"], missed.Family!.Actions);
        Do(missed, "family_act", "repair");
        Reject(missed, "intent", "family_act", "repair");
        var repairedReload = NewGame();
        Do(repairedReload, "resume", id);
        Assert.Equal(("repaired", "repaired", "missed"),
            (repairedReload.Family!.Stage, repairedReload.Family.Outcome, repairedReload.Family.Memory));
        Assert.Empty(repairedReload.Family.Actions);
    }

    [Fact]
    public void ReschedulingAndMakeupCoordinateWithTwoRivalPracticeBookingsWithoutDoubleBooking()
    {
        var game = StartDay();
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|星奈|爸爸");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "listen");
        Sleep(game);
        Sleep(game);
        Sleep(game);
        // 周四（Day 4）：先约今日再改约至周五 14:00（next_840）和周五 18:00（next_1080）
        Do(game, "invite_book", "shiori|840");
        Do(game, "invite_book", "shiori|next_840");
        Do(game, "invite_book", "hayate|1080");
        Do(game, "invite_book", "hayate|next_1080");
        Assert.DoesNotContain("accept", game.Family!.Actions);
        Assert.DoesNotContain("reschedule", game.Family.Actions);
        Assert.Contains("reschedule_sat", game.Family.Actions);
        Reject(game, "invite_busy", "family_act", "accept");
        Reject(game, "invite_busy", "family_act", "reschedule");

        // 改约到周六白天 sat14（Day 6, 840）后，周五可反向占用周六 840 之前的锁，避免同档双约
        Do(game, "family_act", "reschedule_sat");
        Assert.Equal(("booked", "sat14"), (game.Family!.Stage, game.Family.Meeting));
        Sleep(game);
        // 周五（Day 5）：由于周六 14:00 已约女儿，白栞/林飒的 next_840 不再开放
        Assert.All(game.Neighborhood!.Invitations,
            inv => Assert.DoesNotContain(inv.Options, opt => opt.Id == "next_840"));
        Reject(game, "intent", "invite_book", "shiori|next_840");

        // 若周五取消林飒 18:00 约练，女儿可改回周五 18:00（accept），立即释放周六 14:00
        Do(game, "invite_decline", "hayate");
        Assert.Contains("accept", game.Family!.Actions);
        Do(game, "family_act", "accept");
        Assert.Contains(game.Neighborhood!.Invitations.Single(i => i.RivalId == "shiori").Options,
            opt => opt.Id == "next_840");

        // 错过周五 18:00 后，若周六先约白栞 14:00（840），道歉会自动避开同档冲突改排周日 sun14；若连周日补约也错过，退回 missed 再约下周六 sat14 兑现
        Sleep(game);
        Assert.Equal("missed", game.Family!.Stage);
        Do(game, "invite_book", "shiori|840");
        Do(game, "family_act", "apologize");
        Assert.Equal(("repair", "sun14"), (game.Family!.Stage, game.Family.Meeting));
        Sleep(game);
        Do(game, "district_wait");
        Do(game, "district_wait");
        Assert.Equal(("missed", "missed"), (game.Family!.Stage, game.Family.Outcome));
        Do(game, "family_act", "apologize");
        Assert.Equal(("repair", "sat14"), (game.Family!.Stage, game.Family.Meeting));
        while (game.Current!.Day < 13) Sleep(game);
        Do(game, "district_wait");
        Do(game, "district_move", "shop");
        Do(game, "family_act", "repair");
        Assert.Equal(("repaired", "repaired", "missed"),
            (game.Family!.Stage, game.Family.Outcome, game.Family.Memory));
    }

    [Fact]
    public void SaturdayRescheduledMeetingCanBeAttendedOrCancelledBeforeAfternoon()
    {
        var game = StartDay();
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|星奈|爸爸");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "demo");
        Sleep(game);
        Sleep(game);
        Do(game, "family_act", "reschedule_sat");
        Sleep(game);
        Sleep(game);
        Sleep(game);
        Assert.Equal(6, game.Current!.Day);
        Assert.Equal(("booked", "sat14", ""),
            (game.Family!.Stage, game.Family.Meeting, game.Family.Memory));

        string id = game.Current.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        byte[] saturdayMorning = File.ReadAllBytes(path);

        // 周六上午仍可在 14:00 前提前说明缺席
        Do(game, "family_act", "decline");
        Assert.Equal(("memory", "declined", "hearsay"),
            (game.Family!.Stage, game.Family.Outcome, game.Family.Memory));

        // 周六 14:00 到店赴约：当日为 attended 且已可回顾手绘卡，次日进入 memory
        var attended = ResumeSnapshot(path, saturdayMorning, id);
        Do(attended, "district_wait");
        Do(attended, "district_move", "shop");
        Do(attended, "family_act", "attend");
        Assert.Equal(("attended", "witnessed", "witnessed"),
            (attended.Family!.Stage, attended.Family.Outcome, attended.Family.Memory));
        Sleep(attended);
        Assert.Equal(("memory", "witnessed", "witnessed"),
            (attended.Family!.Stage, attended.Family.Outcome, attended.Family.Memory));
    }

    [Fact]
    public void TamperedFamilySaveIsRejectedOnResume()
    {
        var game = StartDay();
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|星奈|爸爸");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "draw");
        Sleep(game);
        Sleep(game);
        Do(game, "family_act", "accept");

        string id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        string clean = File.ReadAllText(path);

        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["Family"]!["StartDay"] = 2,
            doc => doc["Profile"]!["Family"]!["MeetingMinute"] = 1170,
            doc => doc["Profile"]!["Family"]!["Outcome"] = "repaired",
            doc => doc["Profile"]!["Family"]!["Name"] = "坏|名",
            doc =>
            {
                doc["Profile"]!["Day"] = 5;
                doc["Profile"]!["Practice"] = JsonNode.Parse(
                    """{"RivalId":"hayate","Minute":1080,"Place":"shop","State":0}""");
            }
        })
        {
            var node = JsonNode.Parse(clean)!;
            corrupt(node);
            File.WriteAllText(path, node.ToJsonString());
            Reject(NewGame(), "profile", "resume", id);
        }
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
