using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EraScript.Diagnostics;
using EraScript.Runtime;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class Phase3EraScriptFormulasAndKojoTests
{
    private static string ResolveRepoRoot()
    {
        string? cur = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
        {
            if (File.Exists(Path.Combine(cur, "EgoPro.csproj")))
                return cur;
            cur = Directory.GetParent(cur)?.FullName;
        }
        return Directory.GetCurrentDirectory();
    }

    [Fact]
    public void AllShippedEraScriptsAndKojoFiles_CompileWithZeroErrorsAndZeroWarnings()
    {
        string repoRoot = ResolveRepoRoot();
        string scriptsDir = Path.Combine(repoRoot, "scripts");
        Assert.True(Directory.Exists(scriptsDir), $"scripts directory missing: {scriptsDir}");

        List<string> files = Directory.EnumerateFiles(scriptsDir, "*.*", SearchOption.AllDirectories)
            .Where(EraScriptFileLocator.IsEraScriptOrKojo)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.Contains(files, f => f.EndsWith("world_story.ers", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("world_gameplay.ers", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("shop_rules.ers", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("dungeon_rules.ers", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("starlight_world.erk", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("starlight_vn_theater.erk", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith("duel_callouts.erk", StringComparison.OrdinalIgnoreCase));

        using var rt = new EraRuntime().UseCoreStd(rngSeed: 2026);
        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt, new EraPlayerProfile("玩家", EraGender.Genderless));

        var unexpectedDiagnostics = new List<string>();
        foreach (string file in files)
        {
            string src = File.ReadAllText(file);
            var compiled = rt.Compiler.Compile(src, file);
            foreach (EraDiagnostic diag in compiled.Diagnostics)
            {
                if (diag.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
                    unexpectedDiagnostics.Add($"{Path.GetFileName(file)}:{diag.Span.Line} [{diag.Code}] {diag.Severity}: {diag.Message}");
            }
        }

        Assert.True(unexpectedDiagnostics.Count == 0, string.Join("\n", unexpectedDiagnostics));
    }

    [Fact]
    public void ExplorationFormulasAndCharacterKojo_CanBeOverriddenByModScripts_AndPreservePlayerIdentity()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p3_world_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var namedCards = OriginalStarlightPack.CreateNamedCardRepository();
            var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedCards, static (_, _) => null, deterministicSeed: 42);
            var st = new EgoDuelStorytellerService(shop, seed: 42);
            var profile = new EraPlayerProfile("星海旅人", EraGender.Futanari);
            var world = new EraRpgWorldService(
                Path.Combine(tempDir, "world.json"),
                shop,
                st,
                () => profile,
                seed: 42);

            Assert.NotNull(world.WorldScriptEngine);
            Assert.Equal("", world.WorldScriptEngine!.LastError);
            Assert.True(world.WorldScriptEngine.LoadedScriptCount >= 5);

            // 1. Fresh opening scene & talk beats come from scripts/kojo/starlight_world.erk and address "星海旅人"
            ExplorationUiSnapshot initialSnap = world.GetExplorationSnapshot();
            Assert.Contains(initialSnap.NarrativeLogs, e => e.Kind == "npc_speech" && e.Text.Contains("星海旅人"));
            Assert.Contains("性别·扶她", initialSnap.PlayerTalents!);

            var talkOut = world.ExecuteAction("talk", "aria");
            Assert.True((bool)talkOut["success"]!);

            // Numbered SLG commands delegated to scripts/world_gameplay.ers
            ExplorationActionOutcome cafeOut = world.ExecuteCommandByCode(105);
            Assert.True(cafeOut.Success, cafeOut.Message);
            ExplorationActionOutcome drillOut = world.ExecuteCommandByCode(124);
            Assert.True(drillOut.Success, drillOut.Message);
            ExplorationActionOutcome intelOut = world.ExecuteCommandByCode(217);
            Assert.True(intelOut.Success, intelOut.Message);
            ExplorationActionOutcome inspectOut = world.ExecuteCommandByCode(454);
            Assert.True(inspectOut.Success, inspectOut.Message);

            // 2. Inject Mod .ers formula overrides & Mod .erk PRIORITY: 200 kojo override without touching C#!
            var (modErsOk, modErsErr) = world.WorldScriptEngine.ExecuteSource("""
                export function calc_gift_cost() {
                    return 25
                }
                export function calc_gift_favor_gain() {
                    return 88
                }
                export function calc_duelist_rank_title(rep: int) {
                    return "模组星冕宗师"
                }
                """, "mod_world_override.ers");
            Assert.True(modErsOk, modErsErr);

            var (modErkOk, modErkErr) = world.WorldScriptEngine.ExecuteSource("""
                @EVENT("world_talk_aria", PRIORITY: 200)
                @KOJO mod_custom_aria_talk
                    @DO Story.narrate_quote("模组覆写旁白生效！", "“外置脚本接管一切”")
                    aria.excited: 模组专属口上问候，{player}！
                    @DO Story.thought("心声也由模组 .erk 驱动。")
                    player.smile: 收到模组口上讯号！
                    @RETURN true
                """, "mod_aria_kojo.erk");
            Assert.True(modErkOk, modErkErr);

            Assert.Equal("模组星冕宗师", world.GetExplorationSnapshot().DuelistRankTitle);

            // Ensure Aria is in the current room after autonomous time-advance routines
            ((IEraWorldScriptHost)world).MoveCharaToRoom("aria", ((IEraWorldScriptHost)world).CurrentRoomId);

            int dpBeforeGift = shop.GetEconomySummary().Coins;
            int favBeforeGift = ((IEraWorldScriptHost)world).GetCharaFavor("aria");
            var giftRes = world.ExecuteAction("gift", "aria");
            Assert.True((bool)giftRes["success"]!);
            Assert.Equal(dpBeforeGift - 25, shop.GetEconomySummary().Coins);
            Assert.Equal(favBeforeGift + 88, ((IEraWorldScriptHost)world).GetCharaFavor("aria"));

            ((IEraWorldScriptHost)world).MoveCharaToRoom("aria", ((IEraWorldScriptHost)world).CurrentRoomId);
            var modTalkRes = world.ExecuteAction("talk", "aria");
            Assert.True((bool)modTalkRes["success"]!);
            ExplorationUiSnapshot afterModTalk = world.GetExplorationSnapshot();
            Assert.Contains(afterModTalk.NarrativeLogs, e => e.Kind == "npc_speech" && e.Text.Contains("模组专属口上问候，星海旅人！"));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void CardShopEconomyAndPackRarityFormulas_AreDrivenByShopRulesErs_AndSupportModOverrides()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p3_shop_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var namedCards = OriginalStarlightPack.CreateNamedCardRepository();
            var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedCards, static (_, _) => null, deterministicSeed: 7);
            Assert.Equal("", shop.RulesEngine.LastError);

            // Inject Mod economy overrides in shop.RulesEngine
            var (ok, err) = shop.RulesEngine.ExecuteSource("""
                export function roll_pack_rarity(pack_id: string, min_rarity: string, guaranteed: bool, roll_100: int) {
                    return "SER"
                }
                export function calc_daily_staff_member_coins(favorability: int, shop_level: int) {
                    return 777
                }
                export function calc_recycle_unit_price(market_price: int, logistics_lv: int) {
                    return 50
                }
                """, "mod_shop_override.ers");
            Assert.True(ok, err);

            var openRes = shop.BuyAndOpenPack("starter_pack");
            Assert.True((bool)openRes["success"]!);
            Assert.Equal("SER", (string)openRes["best_rarity"]!);
            var pulled = (List<object?>)openRes["pulled_cards"]!;
            Assert.All(pulled, item =>
            {
                var dict = (IReadOnlyDictionary<string, object?>)item!;
                Assert.Equal("SER", (string)dict["rarity"]!);
            });

            shop.ToggleShopStaff("aria", "艾莉娅", "#38E1FF", 200);
            var (staffCoins, _, staffCount, _) = shop.ApplyDailyStaffPassiveRevenue();
            Assert.Equal(1, staffCount);
            Assert.Equal(777, staffCoins);

            // Grant 3 explicit N-rarity copies and recycle keeping 1 -> at least 2 surplus * 50 DP = 100+ DP (exact multiple of 50)!
            shop.GrantStorytellerReward(0, 0, 90000102, CardShopRarity.N, "测试散卡1");
            shop.GrantStorytellerReward(0, 0, 90000102, CardShopRarity.N, "测试散卡2");
            shop.GrantStorytellerReward(0, 0, 90000102, CardShopRarity.N, "测试散卡3");
            var recycleRes = shop.RecycleSurplusCommonCards(keepPerStack: 1);
            Assert.True((bool)recycleRes["success"]!);
            int recycleCoins = (int)recycleRes["coins_gained"]!;
            Assert.True(recycleCoins >= 100 && recycleCoins % 50 == 0, $"Expected >= 100 multiple of 50, got {recycleCoins}");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void RoguelikeDungeonMysteriesAndRewards_AreDrivenByDungeonRulesErs_AndSupportCustomModMysteries()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p3_dungeon_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string repoData = Path.Combine(ResolveRepoRoot(), "data");
            string modDataDir = Path.Combine(tempDir, "mod_data");
            Directory.CreateDirectory(modDataDir);
            File.WriteAllText(Path.Combine(modDataDir, "mod_mystery.erc"), """
                dungeon_mystery("mys_mod_star_well")
                    set_title("模组星泉奇遇")
                    set_body("一口由外部 Mod 脚本定义的星辉甘泉。")
                    set_option_a("痛饮星泉（最大LP +3000，DP +500）")
                    set_option_b("礼貌离开")
                    set_option_c("静坐冥想")
                """);

            EraGameContentSnapshot merged = EraGameContentRegistry.LoadFromDirectories([repoData, modDataDir]);
            Assert.Empty(merged.Diagnostics);

            var namedCards = OriginalStarlightPack.CreateNamedCardRepository(merged);
            var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedCards, static (_, _) => null);
            var dungeon = new RoguelikeDungeonService(Path.Combine(tempDir, "dungeon.json"), namedCards, shop, initialContent: merged);
            Assert.Equal("", dungeon.RulesEngine.LastError);

            var (ok, err) = dungeon.RulesEngine.ExecuteSource("""
                export function on_dungeon_mystery_choice(mystery_id: string, mystery_title: string, choice_key: string) {
                    if (mystery_id == "mys_mod_star_well") {
                        const next_max = Dungeon.add_max_lp(3000, 3000)
                        const dp = Dungeon.grant_dp(500, 10, "UR", mystery_title)
                        Dungeon.set_outcome_message("模组星泉共鸣：最大 LP 升至 " + next_max + "，入账 +" + dp + " DP！")
                        return true
                    }
                    return false
                }
                """, "mod_dungeon_rules.ers");
            Assert.True(ok, err);

            int[] mainCodes = Enumerable.Range(0, 40).Select(static i => 90000201 + (i % 6)).ToArray();
            var starterDeck = new YGOProSharp.Core.YdkDeckData("Ego远征测试", mainCodes, [], [], []);

            DungeonActionOutcome started = dungeon.StartNewRun("builtin:ego_resonance", starterDeck, explicitSeed: 2026);
            Assert.True(started.Success);

            // Force active run into our Mod mystery pending state via JSON save round-trip or mystery node
            string saveJson = File.ReadAllText(Path.Combine(tempDir, "dungeon.json"));
            saveJson = saveJson
                .Replace("\"pendingEventKind\": \"\"", "\"pendingEventKind\": \"mystery\"")
                .Replace("\"pendingMysteryId\": \"\"", "\"pendingMysteryId\": \"mys_mod_star_well\"");
            File.WriteAllText(Path.Combine(tempDir, "dungeon.json"), saveJson);

            var reloadedDungeon = new RoguelikeDungeonService(Path.Combine(tempDir, "dungeon.json"), namedCards, shop, initialContent: merged);
            reloadedDungeon.RulesEngine.ExecuteSource("""
                export function on_dungeon_mystery_choice(mystery_id: string, mystery_title: string, choice_key: string) {
                    if (mystery_id == "mys_mod_star_well") {
                        const next_max = Dungeon.add_max_lp(3000, 3000)
                        const dp = Dungeon.grant_dp(500, 10, "UR", mystery_title)
                        Dungeon.set_outcome_message("模组星泉共鸣：最大 LP 升至 " + next_max + "，入账 +" + dp + " DP！")
                        return true
                    }
                    return false
                }
                """, "mod_dungeon_rules.ers");

            int dpBefore = shop.GetEconomySummary().Coins;
            DungeonActionOutcome mysOut = reloadedDungeon.ResolveMysteryChoice("option_a");
            Assert.True(mysOut.Success, mysOut.Message);
            Assert.Contains("模组星泉共鸣", mysOut.Message);
            Assert.Equal(11000, mysOut.Snapshot.MaxLp);
            Assert.True(shop.GetEconomySummary().Coins >= dpBefore + 500);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void DuelBridgeThreeTierCallouts_AndWorkspaceHotReload_WorkEndToEnd()
    {
        string tempWs = Path.Combine(Path.GetTempPath(), $"egopro_p3_hotreload_{Guid.NewGuid():N}");
        string wsScripts = Path.Combine(tempWs, "scripts", "kojo");
        Directory.CreateDirectory(wsScripts);
        Directory.CreateDirectory(Path.Combine(tempWs, "data"));
        File.WriteAllText(Path.Combine(tempWs, "data", "project.erc"), """
            project("p3_hot_test")
                set_title("Phase3 HotReload Test")
                set_hot_reload(true)
            """);

        try
        {
            var genders = new EraMonsterGenderRegistry();
            var bridge = new EraDuelBridgeService(genders);
            Assert.Equal("", bridge.RulesEngine.LastError);

            // 1. Shipped duel_callouts.erk resolves Tier-1 Ace 90000208, Tier-2 Spirit 90000103, and Heavy Damage with custom player name
            DuelSpiritCallout? aceCallout = bridge.EvaluateSummon(
                "self",
                OriginalEgoArchetypePack.EgoAceDragonCode,
                "Ego·终焉箱庭龙",
                atk: 3000,
                level: 8,
                isAce: true,
                turn: 2,
                playerName: "星轨牌手");
            Assert.NotNull(aceCallout);
            Assert.True(
                aceCallout!.Text.Contains("Ego·终焉箱庭龙") || aceCallout.Text.Contains("星轨牌手"),
                $"Unexpected ace callout text: {aceCallout.Text}");

            string energeticLine = bridge.ResolveThreeTierKojo("duel_card_summon", "energetic", "星光见习生·琥珀", "星轨牌手", 1500, isSelfSide: true);
            Assert.Contains("星轨牌手", energeticLine);

            // Reset cooldown via new instance for immediate heavy-damage callout check
            var bridgeDmg = new EraDuelBridgeService(genders);
            DuelSpiritCallout? dmgCallout = bridgeDmg.EvaluateHeavyDamage("self", 2600, remainingLp: 1400, playerName: "星轨牌手");
            Assert.NotNull(dmgCallout);
            Assert.Contains("2600", dmgCallout!.Text);
            Assert.Contains("星轨牌手", dmgCallout.Text);

            // 2. Full workspace hot-reload updates DuelBridge & RpgWorld kojo/formulas live!
            EgoProWorkspaceLocator locator = EgoProWorkspaceLocator.CreateExternalProjectScaffold(tempWs, "Phase3 HotReload Test");
            string customErk = Path.Combine(locator.ScriptsRoot, "kojo", "custom_callout.erk");
            Directory.CreateDirectory(Path.GetDirectoryName(customErk)!);
            File.WriteAllText(customErk, """
                @EVENT("duel_callout_self_energetic", PRIORITY: 250)
                @KOJO custom_energetic_v1
                    spirit_amber.happy: 【热重载V1】{player}，让「{card_name}」闪耀登场！
                    @RETURN true
                """);

            using var backend = new DuelBackendService(
                allowAutoDetectExternal: false,
                workspace: locator);
            backend.SetPlayerProfile("自定义牌手", EraGender.Female);

            string v1 = backend.DuelBridge.ResolveThreeTierKojo("duel_card_summon", "energetic", "测试星灵", backend.PlayerProfile.Name, 1800, isSelfSide: true);
            Assert.Contains("【热重载V1】自定义牌手", v1);

            File.WriteAllText(customErk, """
                @EVENT("duel_callout_self_energetic", PRIORITY: 250)
                @KOJO custom_energetic_v2
                    spirit_amber.excited: 【热重载V2】{player}，「{card_name}」已完成实时覆写！
                    @RETURN true
                """);

            ExternalProjectReloadResult reloadRes = backend.TriggerHotReloadNow();
            Assert.True(reloadRes.Success, reloadRes.ErrorMessage);

            string v2 = backend.DuelBridge.ResolveThreeTierKojo("duel_card_summon", "energetic", "测试星灵", backend.PlayerProfile.Name, 1800, isSelfSide: true);
            Assert.Contains("【热重载V2】自定义牌手", v2);
        }
        finally
        {
            if (Directory.Exists(tempWs)) Directory.Delete(tempWs, recursive: true);
        }
    }
}
