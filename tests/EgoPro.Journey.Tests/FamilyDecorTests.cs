using System.Collections.Immutable;
using System.Text.Json.Nodes;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyDecorTests : StarCityCase
{
    private static readonly string[] MementoIds =
        ["memory.postcard", "memory.card", "memory.cover", "memory.spread"];

    [Fact]
    public void UnlocksMementosByRealProgressAndPersistsAcrossOvernightReloadWithoutDpChange()
    {
        var game = StartDay();
        int initialDp = game.Current!.Dp;
        int starterCode = game.ActiveDeck.Main[0];
        string starterPrint = RoomItem.PrintId(starterCode);

        // 空家庭投影与非纪念摆件 ID 在 CanDisplay 上恒为 false；普通摆件和初始卡画保持原校验。
        foreach (string id in (string[])["", "plant", starterPrint, "memory.", "memory.unknown", .. MementoIds])
        {
            Assert.False(RoomItem.CanDisplay(id, null));
            Assert.False(RoomItem.CanDisplay(id, game.Family));
        }
        Assert.False(RoomItem.CanDisplay(null!, game.Family));

        foreach (string id in MementoIds)
            RejectDecor(game, "intent", "bedroom", Place((id, 500, 500, 180)));

        // 普通摆件与初始卡画仍可正常保存，且受所在房间、坐标、尺寸与 8 件上限约束。
        RejectDecor(game, "not_here", "lounge", Place(("plant", 200, 300, 150)));
        game.DecorateRoom(game.Revision, "bedroom", Place(("plant", 200, 300, 150), (starterPrint, 700, 400, 220)));
        Assert.Equal(initialDp, game.Current!.Dp);

        // 第 1 周：开启家庭线并答应周五 18:00 到店；周五当晚刚签到（Memory 仍为空）时不可抢跑摆放明信片。
        Do(game, "home_walk", "lounge");
        Do(game, "family_act", "start|星奈|妈妈");
        Do(game, "home_walk", "kitchen");
        Do(game, "family_act", "draw");
        AdvanceToDay(game, 3);
        Do(game, "family_act", "accept");
        AdvanceToDay(game, 5);
        Do(game, "district_wait");
        Do(game, "district_wait");
        Do(game, "district_move", "shop");
        Do(game, "family_act", "attend");
        Assert.Equal("", game.Family!.Memory);
        Do(game, "district_move", "home");
        Assert.False(RoomItem.CanDisplay("memory.postcard", game.Family));
        RejectDecor(game, "intent", "entry", Place(("memory.postcard", 400, 500, 180)));

        // 周六（Day 6）：首周记忆落定后仅解锁 memory.postcard，保存、过夜、读档且不改 DP 与散卡库存。
        Sleep(game);
        Assert.Equal("witnessed", game.Family!.Memory);
        Assert.True(RoomItem.CanDisplay("memory.postcard", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.card", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.cover", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.spread", game.Family));
        Assert.False(RoomItem.CanDisplay("plant", game.Family));
        Assert.False(RoomItem.CanDisplay(starterPrint, game.Family));

        RejectDecor(game, "intent", "bedroom", Place(("memory.card", 500, 500, 180)));
        RejectDecor(game, "intent", "bedroom", Place(("memory.cover", 500, 500, 180)));
        RejectDecor(game, "intent", "bedroom", Place(("memory.spread", 500, 500, 180)));
        RejectDecor(game, "intent", "bedroom", Place(("memory.postcard|witnessed", 500, 500, 180)));

        var bedroomPostcard = Place(("plant", 200, 300, 150), ("memory.postcard", 520, 460, 180));
        game.DecorateRoom(game.Revision, "bedroom", bedroomPostcard);
        Assert.Equal(initialDp, game.Current!.Dp);
        Assert.Empty(game.Current.LooseCards());

        Sleep(game);
        string slotId = game.Current!.Id.ToString("N");
        var afterWeekOne = NewGame();
        Do(afterWeekOne, "resume", slotId);
        AssertSameDesign(bedroomPostcard, afterWeekOne.Current!.RoomDesigns["bedroom"]);
        Assert.Equal(initialDp, afterWeekOne.Current.Dp);

        // 第 2 周（Day 8）：在厨房看到首张单卡预览但未确认（Day == 0）前仍不可摆放 memory.card。
        game = afterWeekOne;
        AdvanceToDay(game, 8);
        Do(game, "home_walk", "kitchen");
        var cardPreview = game.Family!.FirstCard!;
        Assert.True(cardPreview.CanShare);
        Assert.Equal(0, cardPreview.Day);
        Assert.False(RoomItem.CanDisplay("memory.card", game.Family));
        RejectDecor(game, "intent", "kitchen", Place(("memory.card", 480, 480, 180)));

        Do(game, "family_act", $"first_card|{cardPreview.Code}|art");
        Assert.Equal(8, game.Family!.FirstCard!.Day);
        Assert.True(RoomItem.CanDisplay("memory.card", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.cover", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.spread", game.Family));

        Do(game, "home_walk", "lounge");
        var loungeMementos = Place(("memory.postcard", 360, 420, 160), ("memory.card", 640, 420, 170));
        game.DecorateRoom(game.Revision, "lounge", loungeMementos);
        Assert.Equal(initialDp, game.Current!.Dp);

        Sleep(game);
        game = ResumeSlot(slotId);
        AssertSameDesign(loungeMementos, game.Current!.RoomDesigns["lounge"]);
        Assert.Equal(initialDp, game.Current.Dp);

        // 第 4 周（Day 22..27）：社团筹备（preparing）、会面当档（meeting）及刚到场未过时段（witnessed）均不可抢跑。
        AdvanceToDay(game, 22);
        Assert.Equal("preparing", game.Family!.Club!.Stage);
        Assert.False(RoomItem.CanDisplay("memory.cover", game.Family));
        Assert.False(RoomItem.CanDisplay("memory.spread", game.Family));
        RejectDecor(game, "intent", "bedroom", Place(("memory.cover", 500, 500, 180)));

        AdvanceToDay(game, 27);
        Do(game, "district_wait");
        Assert.Equal("meeting", game.Family!.Club!.Stage);
        RejectDecor(game, "intent", "bedroom", Place(("memory.spread", 500, 500, 180)));

        string savePath = Path.Combine(ProfileRoot, slotId + ".json");
        byte[] saturdayAfternoon = File.ReadAllBytes(savePath);

        // 分支 A（亲历 seen）：14:00 到咖啡馆出席，同档回自宅时 Stage 仍为 witnessed，跨到 18:00 进入 published 后解锁封面与内页。
        Do(game, "district_move", "cafe");
        Do(game, "family_act", "club_attend");
        Assert.Equal("witnessed", game.Family!.Club!.Stage);
        Do(game, "district_move", "home");
        Assert.False(RoomItem.CanDisplay("memory.cover", game.Family));
        RejectDecor(game, "intent", "entry", Place(("memory.cover", 500, 500, 180)));

        Do(game, "district_wait");
        Assert.Equal(("published", "seen"), (game.Family!.Club!.Stage, game.Family.Club.Memory));
        Assert.True(RoomItem.CanDisplay("memory.cover", game.Family));
        Assert.True(RoomItem.CanDisplay("memory.spread", game.Family));

        // 满 8 件可保存，第 9 件或越界坐标/尺寸仍被拒绝。
        RejectDecor(game, "intent", "entry", Place(("memory.cover", -1, 500, 180)));
        RejectDecor(game, "intent", "entry", Place(("memory.cover", 500, 1001, 180)));
        RejectDecor(game, "intent", "entry", Place(("memory.spread", 500, 500, 89)));
        RejectDecor(game, "intent", "entry", Place(("memory.spread", 500, 500, 401)));
        RejectDecor(game, "intent", "entry", Place(
            ("memory.postcard", 100, 200, 120),
            ("memory.card", 200, 200, 120),
            ("memory.cover", 300, 200, 120),
            ("memory.spread", 400, 200, 120),
            ("plant", 500, 200, 120),
            ("lamp", 600, 200, 120),
            ("clock", 700, 200, 120),
            ("whale", 800, 200, 120),
            ("boat", 900, 200, 120)));

        var fullEntry = Place(
            ("memory.postcard", 120, 260, 140),
            ("memory.card", 260, 260, 150),
            ("memory.cover", 420, 260, 180),
            ("memory.spread", 600, 260, 200),
            ("plant", 740, 320, 150),
            ("lamp", 840, 320, 150),
            ("whale", 500, 620, 180),
            (starterPrint, 240, 620, 200));
        game.DecorateRoom(game.Revision, "entry", fullEntry);
        Assert.Equal(initialDp, game.Current!.Dp);

        // 存档 RoomDesigns 内只落稳定 ID、坐标和大小，不携带图片地址、题材、称呼或额外文本。
        var savedJson = JsonNode.Parse(File.ReadAllText(savePath))!;
        var entryItems = savedJson["Profile"]!["RoomDesigns"]!["entry"]!["Items"]!.AsArray();
        Assert.Equal(8, entryItems.Count);
        foreach (var node in entryItems)
        {
            var obj = node!.AsObject();
            Assert.Equal(["Id", "Size", "X", "Y"], obj.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
        }
        string rawDesigns = savedJson["Profile"]!["RoomDesigns"]!.ToJsonString();
        Assert.DoesNotContain("res://", rawDesigns);
        Assert.DoesNotContain(".png", rawDesigns);
        Assert.DoesNotContain(".webp", rawDesigns);
        Assert.DoesNotContain("星奈", rawDesigns);
        Assert.DoesNotContain("妈妈", rawDesigns);

        Sleep(game);
        var witnessedReload = ResumeSlot(slotId);
        AssertSameDesign(fullEntry, witnessedReload.Current!.RoomDesigns["entry"]);
        AssertSameDesign(loungeMementos, witnessedReload.Current.RoomDesigns["lounge"]);
        AssertSameDesign(bedroomPostcard, witnessedReload.Current.RoomDesigns["bedroom"]);
        Assert.Equal(initialDp, witnessedReload.Current.Dp);

        // 分支 B（转述 heard）：未出席社团当档，次日进入 published（heard）后同样可摆放 memory.cover 与 memory.spread 并跨夜读档。
        File.WriteAllBytes(savePath, saturdayAfternoon);
        var heardBranch = ResumeSlot(slotId);
        Sleep(heardBranch);
        Assert.Equal(("published", "heard"), (heardBranch.Family!.Club!.Stage, heardBranch.Family.Club.Memory));
        Assert.True(RoomItem.CanDisplay("memory.cover", heardBranch.Family));
        Assert.True(RoomItem.CanDisplay("memory.spread", heardBranch.Family));

        var clubBedroom = Place(("memory.cover", 350, 440, 190), ("memory.spread", 650, 440, 190));
        heardBranch.DecorateRoom(heardBranch.Revision, "bedroom", clubBedroom);
        Assert.Equal(initialDp, heardBranch.Current!.Dp);
        Sleep(heardBranch);

        var heardReload = ResumeSlot(slotId);
        AssertSameDesign(clubBedroom, heardReload.Current!.RoomDesigns["bedroom"]);
        Assert.Equal(initialDp, heardReload.Current.Dp);
    }

    [Fact]
    public void RejectsUnknownMementoIdsPrematurePlacementsAndCrossProfileRoomDesignForgeryOnLoad()
    {
        // 档 A：从未开启家庭线的洁净存档。
        var unstarted = StartDay();
        string unstartedId = unstarted.Current!.Id.ToString("N");
        string unstartedPath = Path.Combine(ProfileRoot, unstartedId + ".json");
        string unstartedClean = File.ReadAllText(unstartedPath);

        // 档 B：推进到第 4 周末解锁全部 4 件纪念摆件（首周采用转述 hearsay 验证非亲历同样解锁 postcard）。
        var unlocked = StartDay();
        Do(unlocked, "home_walk", "lounge");
        Do(unlocked, "family_act", "start|小满|爸爸");
        Do(unlocked, "home_walk", "kitchen");
        Do(unlocked, "family_act", "listen");

        string unlockedId = unlocked.Current!.Id.ToString("N");
        string unlockedPath = Path.Combine(ProfileRoot, unlockedId + ".json");
        string dayOneBeforeMemory = File.ReadAllText(unlockedPath);

        AdvanceToDay(unlocked, 8);
        Assert.Equal("hearsay", unlocked.Family!.Memory);
        Assert.True(RoomItem.CanDisplay("memory.postcard", unlocked.Family));
        string weekTwoBeforeCard = File.ReadAllText(unlockedPath);

        Do(unlocked, "home_walk", "kitchen");
        int firstCode = unlocked.Family!.FirstCard!.Code;
        Do(unlocked, "family_act", $"first_card|{firstCode}|voice");
        AdvanceToDay(unlocked, 22);
        string weekFourBeforePublish = File.ReadAllText(unlockedPath);

        AdvanceToDay(unlocked, 28);
        Assert.Equal("published", unlocked.Family!.Club!.Stage);
        unlocked.DecorateRoom(unlocked.Revision, "bedroom", Place(
            ("memory.postcard", 200, 300, 150),
            ("memory.card", 400, 300, 150),
            ("memory.cover", 600, 300, 150),
            ("memory.spread", 800, 300, 150)));
        string unlockedClean = File.ReadAllText(unlockedPath);
        string forgedDesignsJson = JsonNode.Parse(unlockedClean)!["Profile"]!["RoomDesigns"]!.ToJsonString();

        // 已全部解锁时，未知或夹带参数的 memory.* ID 在保存时也一律拒绝。
        foreach (string badId in new[]
        {
            "memory.",
            "memory.unknown",
            "memory.Postcard",
            $"memory.card|{firstCode}",
            "memory.cover|voice",
            "memory.spread|heard",
            "memory.postcard.png",
            "res://art/memory.postcard.webp"
        })
        {
            RejectDecor(unlocked, "intent", "bedroom", Place((badId, 500, 500, 180)));
        }

        // 1. 跨档案伪造：把已解锁档的 RoomDesigns 拷入未开启家庭线的其他档案 → 读档拒绝。
        var forgedOther = JsonNode.Parse(unstartedClean)!;
        forgedOther["Profile"]!["RoomDesigns"] = JsonNode.Parse(forgedDesignsJson);
        File.WriteAllText(unstartedPath, forgedOther.ToJsonString());
        Reject(NewGame(), "profile", "resume", unstartedId);

        // 2. 同档抢跑篡改：在首周尚未形成 Memory 时写入 memory.postcard → 读档拒绝。
        WriteTamperedItem(unlockedPath, dayOneBeforeMemory, "memory.postcard");
        Reject(NewGame(), "profile", "resume", unlockedId);

        // 3. 同档抢跑篡改：第 2 周未登记首张单卡时写入 memory.card → 读档拒绝。
        WriteTamperedItem(unlockedPath, weekTwoBeforeCard, "memory.card");
        Reject(NewGame(), "profile", "resume", unlockedId);

        // 4. 同档抢跑篡改：第 4 周社团尚未 published 时写入 memory.cover 或 memory.spread → 读档拒绝。
        foreach (string clubItem in new[] { "memory.cover", "memory.spread" })
        {
            WriteTamperedItem(unlockedPath, weekFourBeforePublish, clubItem);
            Reject(NewGame(), "profile", "resume", unlockedId);
        }

        // 5. 坏档篡改：即便家庭进度全部完成，未知 memory.* ID 或越界尺寸写进存档也一律拒绝读档。
        foreach (Action<JsonNode> corrupt in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["RoomDesigns"]!["bedroom"]!["Items"]![0]!["Id"] = "memory.",
            doc => doc["Profile"]!["RoomDesigns"]!["bedroom"]!["Items"]![0]!["Id"] = "memory.unknown",
            doc => doc["Profile"]!["RoomDesigns"]!["bedroom"]!["Items"]![0]!["Id"] = $"memory.card|{firstCode}",
            doc => doc["Profile"]!["RoomDesigns"]!["bedroom"]!["Items"]![0]!["Id"] = "memory.cover|voice",
            doc => doc["Profile"]!["RoomDesigns"]!["bedroom"]!["Items"]![0]!["Size"] = 401
        })
        {
            var node = JsonNode.Parse(unlockedClean)!;
            corrupt(node);
            File.WriteAllText(unlockedPath, node.ToJsonString());
            Reject(NewGame(), "profile", "resume", unlockedId);
        }

        // 恢复合法存档仍正常加载。
        File.WriteAllText(unlockedPath, unlockedClean);
        var restored = ResumeSlot(unlockedId);
        Assert.Equal(4, restored.Current!.RoomDesigns["bedroom"].Items.Length);
    }

    private Prologue ResumeSlot(string id)
    {
        var game = NewGame();
        Do(game, "resume", id);
        return game;
    }

    private static void WriteTamperedItem(string path, string baseJson, string itemId)
    {
        var doc = JsonNode.Parse(baseJson)!;
        doc["Profile"]!["RoomDesigns"] = JsonNode.Parse(
            $$"""
            {
              "bedroom": {
                "Title": "",
                "Layout": "",
                "Light": "natural",
                "Items": [
                  { "Id": "{{itemId}}", "X": 500, "Y": 500, "Size": 180 }
                ]
              }
            }
            """);
        File.WriteAllText(path, doc.ToJsonString());
    }

    private static RoomDesign Place(params (string Id, int X, int Y, int Size)[] items) =>
        new("", "", "natural", [.. items.Select(i => new RoomItem(i.Id, i.X, i.Y, i.Size))]);

    private static void AssertSameDesign(RoomDesign expected, RoomDesign actual)
    {
        Assert.Equal((expected.Title, expected.Layout, expected.Light), (actual.Title, actual.Layout, actual.Light));
        Assert.Equal(expected.Items.AsEnumerable(), actual.Items.AsEnumerable());
    }

    private static void RejectDecor(Prologue game, string key, string room, RoomDesign design)
    {
        long before = game.Revision;
        int dp = game.Current!.Dp;
        var designs = game.Current.RoomDesigns;
        var error = Assert.Throws<CampaignException>(() => game.DecorateRoom(before, room, design));
        Assert.Equal($"error.{key}", error.Key);
        Assert.Equal(before, game.Revision);
        Assert.Equal(dp, game.Current!.Dp);
        Assert.Equal(designs, game.Current.RoomDesigns);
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
