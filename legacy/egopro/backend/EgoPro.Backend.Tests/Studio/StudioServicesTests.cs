using System.Text;
using EgoPro.Backend;
using EgoPro.Backend.Studio;
using Xunit;

namespace EgoPro.Backend.Tests.Studio;

public sealed class StudioServicesTests
{
    private static string CreateTempDir(string suffix)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"egopro_studio_test_{suffix}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryCleanup(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch
        {
        }
    }

    [Fact]
    public void ModScaffold_LoadOrderAndWorkspaceLocatorRuntimeEnforcement()
    {
        string root = CreateTempDir("mods");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root, "星光测试工程", "Tester");

            var (ok1, mAlpha, _) = StudioManifestService.CreateModScaffold(ws.ModsRoot, "alpha_mod", "阿尔法扩展", "Tester", "content");
            var (ok2, mBeta, _) = StudioManifestService.CreateModScaffold(ws.ModsRoot, "beta_mod", "贝塔角色包", "Tester", "character");
            var (ok3, mGamma, _) = StudioManifestService.CreateModScaffold(ws.ModsRoot, "gamma_mod", "伽玛立绘包", "Tester", "visual");
            Assert.True(ok1 && mAlpha is not null);
            Assert.True(ok2 && mBeta is not null);
            Assert.True(ok3 && mGamma is not null);

            // Reorder: gamma -> alpha (disabled) -> beta
            mAlpha!.Enabled = false;
            mGamma!.Enabled = true;
            mBeta!.Enabled = true;
            StudioManifestService.SaveModOrderConfig(ws.ModsRoot, [mGamma, mAlpha, mBeta]);

            List<StudioModManifest> scanned = StudioManifestService.ScanMods(ws.ModsRoot);
            Assert.Equal(3, scanned.Count);
            Assert.Equal(["gamma_mod", "alpha_mod", "beta_mod"], scanned.Select(static m => m.FolderName).ToArray());
            Assert.True(scanned[0].Enabled);
            Assert.False(scanned[1].Enabled);
            Assert.True(scanned[2].Enabled);

            // Runtime locator must strictly skip disabled mods and honor load order!
            IReadOnlyList<string> enabledModDirs = ws.EnumerateOrderedEnabledModDirectories();
            Assert.Equal(2, enabledModDirs.Count);
            Assert.Equal("gamma_mod", Path.GetFileName(enabledModDirs[0]));
            Assert.Equal("beta_mod", Path.GetFileName(enabledModDirs[1]));

            IReadOnlyList<string> allScripts = ws.EnumerateEraScriptFiles();
            int gammaIdx = -1, betaIdx = -1;
            for (int i = 0; i < allScripts.Count; i++)
            {
                string p = allScripts[i].Replace('\\', '/');
                Assert.DoesNotContain("/mods/alpha_mod/", p, StringComparison.OrdinalIgnoreCase);
                if (p.Contains("/mods/gamma_mod/", StringComparison.OrdinalIgnoreCase)) gammaIdx = i;
                if (p.Contains("/mods/beta_mod/", StringComparison.OrdinalIgnoreCase)) betaIdx = i;
            }
            Assert.True(gammaIdx >= 0 && betaIdx > gammaIdx, "Expected gamma_mod scripts to load strictly before beta_mod scripts.");

            // Path traversal guard on DeleteMod
            var (badDel, _) = StudioManifestService.DeleteMod(ws.ModsRoot, "..\\escape");
            Assert.False(badDel);

            var (goodDel, _) = StudioManifestService.DeleteMod(ws.ModsRoot, "alpha_mod");
            Assert.True(goodDel);
            Assert.Equal(2, StudioManifestService.ScanMods(ws.ModsRoot).Count);
        }
        finally
        {
            TryCleanup(root);
        }
    }

    [Fact]
    public void LaunchManifests_SnapshotApplyExportImportRoundTrip()
    {
        string root = CreateTempDir("manifests");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root, "星光清单工程", "Tester");
            StudioManifestService.CreateModScaffold(ws.ModsRoot, "story_pack", "物语模组", "Tester", "content");
            StudioManifestService.CreateModScaffold(ws.ModsRoot, "duel_ai_pack", "决斗强化", "Tester", "duel_ai");
            List<StudioModManifest> mods = StudioManifestService.ScanMods(ws.ModsRoot);

            StudioLaunchManifestStoreFile store = StudioManifestService.LoadLaunchManifests(ws.SavesRoot, ws.GameRoot, mods);
            Assert.Single(store.Manifests);
            Assert.Equal("default_workspace", store.ActiveManifestId);

            StudioLaunchManifest custom = StudioManifestService.CreateSnapshotManifest(
                "剧情纯享清单", "story", "仅启用物语模组，禁用决斗强化", ws, mods);
            custom.EnabledModFolders = ["story_pack"];
            custom.DisabledModFolders = ["duel_ai_pack"];
            custom.Pinned = true;
            custom.DefaultLocale = "ja-JP";
            store.Manifests.Add(custom);
            StudioManifestService.SaveLaunchManifests(ws.SavesRoot, store);

            // Reload from disk
            StudioLaunchManifestStoreFile reloaded = StudioManifestService.LoadLaunchManifests(ws.SavesRoot, ws.GameRoot, mods);
            Assert.Equal(2, reloaded.Manifests.Count);
            StudioLaunchManifest? hit = reloaded.Manifests.FirstOrDefault(m => m.Id == custom.Id);
            Assert.NotNull(hit);
            Assert.Equal("story", hit!.Category);
            Assert.True(hit.Pinned);
            Assert.Equal("ja-JP", hit.DefaultLocale);

            // Apply manifest mod order (with portable relative ProjectRoot ".") and verify runtime locator honors it
            Assert.Equal(".", hit!.ProjectRoot);
            var (appliedOk, _) = StudioManifestService.ApplyManifestModOrder(hit, ws.GameRoot);
            Assert.True(appliedOk);
            IReadOnlyList<string> enabledDirs = ws.EnumerateOrderedEnabledModDirectories();
            Assert.Single(enabledDirs);
            Assert.Equal("story_pack", Path.GetFileName(enabledDirs[0]));

            // Export & Import JSON
            string exportFile = Path.Combine(root, "exported_story_manifest.json");
            var (expOk, _) = StudioManifestService.ExportSingleManifest(hit, exportFile);
            Assert.True(expOk);

            var (impOk, imported, _) = StudioManifestService.ImportSingleManifest(exportFile);
            Assert.True(impOk && imported is not null);
            Assert.Equal(hit.Name, imported!.Name);
            Assert.Equal(hit.Category, imported.Category);
            Assert.Equal(hit.EnabledModFolders, imported.EnabledModFolders);
            Assert.Equal(hit.DisabledModFolders, imported.DisabledModFolders);
        }
        finally
        {
            TryCleanup(root);
        }
    }

    [Fact]
    public void ScriptBlockEngine_RoundTripsAllBlockKindsLosslessly()
    {
        const string source = """
            # 序章注释说明
            @EVENT("chapter_prologue")
            // @SCENE name="学园天台 · 夕阳" transition="fade" ms="750"
            // @BGM file="bgm/sunset_star.ogg" volume="82" loop="true"
            @TALK(speaker: "player", expr: "happy", text: "准备好了吗，开始**第一场决斗**！")
            vn_spine_cue("right", "chara_starlight", "idle", "happy", "wave")
            @CHOICE(prompt: "决定先手策略", options: "全力展开|稳健过牌")
            @DUEL(opponent: "vanguard_leon", deck: "builtin:vanguard_leon", mode: "single_1v1")
            // @VAR key="aria.favor" op="+=" value="20"
            custom_erascript_call(42)
            """;

        List<StudioScriptBlock> parsed = StudioScriptAndAssetService.ParseBlocks(source);
        Assert.Equal(10, parsed.Count);
        Assert.Equal(StudioBlockKind.Comment, parsed[0].Kind);
        Assert.Equal(StudioBlockKind.EventHeader, parsed[1].Kind);
        Assert.Equal("chapter_prologue", parsed[1].Title);
        Assert.Equal(StudioBlockKind.SceneBg, parsed[2].Kind);
        Assert.Equal("学园天台 · 夕阳", parsed[2].Param1);
        Assert.Equal(StudioBlockKind.Audio, parsed[3].Kind);
        Assert.Equal("bgm/sunset_star.ogg", parsed[3].Param1);
        Assert.Equal(StudioBlockKind.Dialogue, parsed[4].Kind);
        Assert.Equal("player", parsed[4].Speaker);
        Assert.Equal("happy", parsed[4].Expression);
        Assert.Equal(StudioBlockKind.SpineCue, parsed[5].Kind);
        Assert.Equal("right", parsed[5].Param1);
        Assert.Equal("chara_starlight", parsed[5].Param2);
        Assert.Equal("wave", parsed[5].Param3);
        Assert.Equal(StudioBlockKind.Choice, parsed[6].Kind);
        Assert.Equal("全力展开|稳健过牌", parsed[6].Param1);
        Assert.Equal(StudioBlockKind.DuelTrigger, parsed[7].Kind);
        Assert.Equal("vanguard_leon", parsed[7].Param1);
        Assert.Equal(StudioBlockKind.Variable, parsed[8].Kind);
        Assert.Equal("aria.favor", parsed[8].Param1);
        Assert.Equal("+=", parsed[8].Param2);
        Assert.Equal("20", parsed[8].Param3);
        Assert.Equal(StudioBlockKind.RawCode, parsed[9].Kind);

        string serialized = StudioScriptAndAssetService.SerializeBlocks(parsed);
        List<StudioScriptBlock> reparsed = StudioScriptAndAssetService.ParseBlocks(serialized);
        Assert.Equal(parsed.Count, reparsed.Count);
        for (int i = 0; i < parsed.Count; i++)
        {
            Assert.Equal(parsed[i].Kind, reparsed[i].Kind);
            Assert.Equal(parsed[i].Title, reparsed[i].Title);
            Assert.Equal(parsed[i].Speaker, reparsed[i].Speaker);
            Assert.Equal(parsed[i].Expression, reparsed[i].Expression);
            Assert.Equal(parsed[i].Text, reparsed[i].Text);
            Assert.Equal(parsed[i].Param1, reparsed[i].Param1);
            Assert.Equal(parsed[i].Param2, reparsed[i].Param2);
            Assert.Equal(parsed[i].Param3, reparsed[i].Param3);
        }
    }

    [Fact]
    public void NarrativeMap_VariableCatalog_AndAssetReferenceAudit()
    {
        string root = CreateTempDir("assets");
        try
        {
            var (ok, doc, _) = StudioScriptAndAssetService.CreateScriptFile(root, "ch01_opening", "第一章 · 星光启程");
            Assert.True(ok && doc is not null);

            doc!.Blocks.Add(new StudioScriptBlock
            {
                Kind = StudioBlockKind.DuelTrigger,
                Param1 = "rival_kael",
                Param2 = "builtin:vanguard_leon",
                Param3 = "single_1v1",
            });
            doc.Blocks.Add(new StudioScriptBlock
            {
                Kind = StudioBlockKind.Variable,
                Param1 = "story.chapter_flag",
                Param2 = "=",
                Param3 = "1",
            });
            var (saveOk, _) = StudioScriptAndAssetService.SaveDocument(doc, syncBlocksToSource: true);
            Assert.True(saveOk);

            // Create 1 referenced audio file (matches starter @BGM theme.ogg) and 1 unreferenced orphan PNG
            string bgmDir = Path.Combine(root, "assets", "bgm");
            string imgDir = Path.Combine(root, "assets", "images");
            Directory.CreateDirectory(bgmDir);
            Directory.CreateDirectory(imgDir);
            File.WriteAllBytes(Path.Combine(bgmDir, "theme.ogg"), new byte[4096]);
            File.WriteAllBytes(Path.Combine(imgDir, "unused_draft_bg.png"), new byte[8192]);

            List<StudioScriptDocument> scanned = StudioScriptAndAssetService.ScanScripts(root);
            Assert.Single(scanned);

            StudioNarrativeMap map = StudioScriptAndAssetService.BuildNarrativeMap(scanned);
            Assert.Contains(map.Nodes, static n => n.Kind == "chapter");
            Assert.Contains(map.Nodes, static n => n.Kind == "branch");
            Assert.Contains(map.Nodes, static n => n.Kind == "duel");
            Assert.True(map.Edges.Count >= 2);
            Assert.Single(map.BranchIndex);
            Assert.Equal(["继续展开剧情！", "直接开始立体决斗试炼！"], map.BranchIndex[0].OptionLabels);

            var charas = new List<ErcCharacterRecord>
            {
                new() { Key = "starlight_guide", Name = "星光向导", Gender = EraGender.Genderless }
            };
            List<StudioVariableEntry> vars = StudioScriptAndAssetService.BuildVariableCatalog(scanned, charas);
            Assert.Contains(vars, static v => v.Key == "player.name" && v.Scope == "系统变量");
            Assert.Contains(vars, static v => v.Key == "story.chapter_flag" && v.Scope == "项目变量");

            StudioAssetReport report = StudioScriptAndAssetService.ScanProjectAssets(root, scanned, charas);
            Assert.Equal(3, report.TotalFiles); // ch01_opening.erk + theme.ogg + unused_draft_bg.png
            Assert.Equal(2, report.ReferencedFiles);
            Assert.Equal(1, report.OrphanFiles);
            Assert.Equal("unused_draft_bg.png", report.TopLargest[0].FileName);
            Assert.True(report.TotalBytes > 12000);
        }
        finally
        {
            TryCleanup(root);
        }
    }

    [Fact]
    public void PortableRelativePaths_NormalizeAndResolveAcrossWorkspaceAndSiblings()
    {
        string root = CreateTempDir("relpath");
        try
        {
            string childScript = Path.Combine(root, "scripts", "intro.erk");
            string siblingRelease = Path.Combine(Path.GetDirectoryName(root)!, "EgoPro_Release");

            Assert.Equal(".", StudioManifestService.ToPortableRelativePath(root, root));
            Assert.Equal("scripts/intro.erk", StudioManifestService.ToPortableRelativePath(childScript, root));
            Assert.Equal("../EgoPro_Release", StudioManifestService.ToPortableRelativePath(siblingRelease, root));

            Assert.Equal(Path.GetFullPath(root), StudioManifestService.ResolvePortablePath(".", root));
            Assert.Equal(Path.GetFullPath(childScript), StudioManifestService.ResolvePortablePath("scripts/intro.erk", root));
            Assert.Equal(Path.GetFullPath(siblingRelease), StudioManifestService.ResolvePortablePath("../EgoPro_Release", root));
        }
        finally
        {
            TryCleanup(root);
        }
    }

    [Fact]
    public void EraScriptV1_KojoDotDialogue_IfElse_ChoiceFlowchart_ZeroOverlap()
    {
        const string eraSrc = """
            @EVENT("duel_talk")
            @KOJO on_duel_talk
            	@IF duel.self_lp <= 3500
            		aria.surprised: 我方生命值只剩 ${duel.self_lp} 了！
            	@ELSE
            		aria.smile: 第 ${duel.turn} 回合，有什么战术指示吗？
            	@CHOICE "encourage" 「相信你的卡组！」
            		aria.excited: 星芒回路瞬间充满力量了！
            		@DO aria.favor += 4
            	@CHOICE "tactics" 「先冷静观察对手。」
            		aria.normal: 明白，已记录连锁点。
            		@DO aria.favor += 2
            	@CHOICE "affection" 「决斗后去喝热可可吧。」
            		aria.blush: 突、突然约我这种事……
            		@DO aria.favor += 5
            	@RETURN true
            """;

        List<StudioScriptBlock> blocks = StudioScriptAndAssetService.ParseBlocks(eraSrc);
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.EventHeader && b.Param1 == "EVENT" && b.Title == "duel_talk");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.EventHeader && b.Param1 == "KOJO" && b.Title == "on_duel_talk");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.Condition && b.Param1 == "IF");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.Condition && b.Param1 == "ELSE");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.Dialogue && b.Speaker == "aria" && b.Expression == "blush");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.Variable && b.Title == "DO" && b.Param1 == "aria.favor" && b.Param3 == "5");
        Assert.Contains(blocks, static b => b.Kind == StudioBlockKind.FlowControl && b.Param1 == "RETURN");

        // Round-trip serialization preserves EraScript v1.0 syntax & block kinds
        string roundTripped = StudioScriptAndAssetService.SerializeBlocks(blocks);
        List<StudioScriptBlock> reparsed = StudioScriptAndAssetService.ParseBlocks(roundTripped);
        Assert.Equal(blocks.Count, reparsed.Count);
        for (int i = 0; i < blocks.Count; i++)
            Assert.Equal(blocks[i].Kind, reparsed[i].Kind);

        // Choice group extraction for playable preview & flowchart
        int firstChoiceIdx = blocks.FindIndex(static b => b.Kind == StudioBlockKind.Choice);
        var opts = StudioScriptAndAssetService.CollectEraChoiceGroup(blocks, firstChoiceIdx);
        Assert.Equal(3, opts.Count);
        Assert.Equal(["encourage", "tactics", "affection"], opts.Select(static o => o.Id).ToArray());
        Assert.Equal(blocks.Count - 1, opts[0].NextSiblingOrEndBlockIndex); // points to @RETURN true

        // Build fine-grained Story Flowchart in both Horizontal & Vertical orientations and verify ZERO node overlap!
        var doc = StudioScriptAndAssetService.BuildDocument("content/kojo/aria/duel_cutin.erk", "content/kojo/aria/duel_cutin.erk", "core", eraSrc);
        foreach (bool horiz in new[] { true, false })
        {
            StudioNarrativeMap flow = StudioScriptAndAssetService.BuildStoryFlowchart(doc, horizontalLayout: horiz);
            Assert.Contains(flow.Nodes, static n => n.Kind == "event");
            Assert.Contains(flow.Nodes, static n => n.Kind == "condition");
            Assert.Contains(flow.Nodes, static n => n.Kind == "branch");
            Assert.Contains(flow.Nodes, static n => n.Kind == "dialogue");
            Assert.Contains(flow.Nodes, static n => n.Kind == "ending");
            Assert.Contains(flow.Edges, static e => e.Kind == "cond_true");
            Assert.Contains(flow.Edges, static e => e.Kind == "cond_false");
            Assert.Contains(flow.Edges, static e => e.Kind == "branch");
            Assert.Single(flow.BranchIndex);
            Assert.Equal(3, flow.BranchIndex[0].OptionLabels.Count);

            // Assert no two nodes overlap (node footprint 196 x 74)
            for (int a = 0; a < flow.Nodes.Count; a++)
            {
                for (int b = a + 1; b < flow.Nodes.Count; b++)
                {
                    var na = flow.Nodes[a];
                    var nb = flow.Nodes[b];
                    bool overlapX = MathF.Abs(na.X - nb.X) < 196f;
                    bool overlapY = MathF.Abs(na.Y - nb.Y) < 74f;
                    Assert.False(overlapX && overlapY, $"Nodes '{na.Id}' and '{nb.Id}' overlapped in horiz={horiz} layout.");
                }
            }
        }
    }

    [Fact]
    public void CharacterExpressionPortraits_RoundTripErcCompilerZeroErrors()
    {
        var rec = new ErcCharacterRecord
        {
            Key = "starlight_guide",
            Id = 3001,
            Category = "partner",
            Name = "星光向导",
            Gender = EraGender.Female,
            PortraitPath = "assets/portraits/starlight_default.png",
            Expressions = ["normal", "smile", "blush", "surprised"],
            ExpressionPortraits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["normal"] = "assets/portraits/starlight_normal.png",
                ["blush"] = "assets/portraits/starlight_blush.png",
                ["surprised"] = "assets/portraits/starlight_surprised.png",
            },
        };

        string ercSrc = ErcCharacterCodec.EmitSource(rec);
        Assert.Contains("set_expr_portraits(", ercSrc, StringComparison.Ordinal);
        Assert.Contains("assets/portraits/starlight_blush.png", ercSrc, StringComparison.Ordinal);

        var (parsed, diags) = ErcCharacterCodec.ParseCharactersFromSource(ercSrc, "data/characters/partner/starlight_guide.erc");
        Assert.DoesNotContain(diags, static d => d.IsError);
        Assert.Single(parsed);

        var loaded = parsed[0];
        Assert.Equal("assets/portraits/starlight_blush.png", loaded.ResolvePortraitPathForExpression("blush"));
        Assert.Equal("assets/portraits/starlight_normal.png", loaded.ResolvePortraitPathForExpression("smile")); // falls back to normal
        Assert.Equal(3, loaded.ExpressionPortraits.Count);
    }

    [Fact]
    public async Task StudioTemplates_CompileAndExecuteLiveInEraDuelCutinEngine()
    {
        string root = CreateTempDir("live_playtest");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root, "实机试玩工程", "Tester");
            var (modOk, _, _) = StudioManifestService.CreateModScaffold(ws.ModsRoot, "story_mod", "星光测试模组", "Tester", "content");
            var (scOk, doc, _) = StudioScriptAndAssetService.CreateScriptFile(ws.GameRoot, "chapter_live", "实机第一章");
            Assert.True(modOk && scOk && doc is not null);

            IReadOnlyList<string> scripts = ws.EnumerateEraScriptFiles();
            Assert.Contains(scripts, static p => p.EndsWith("story_mod_events.erk", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(scripts, static p => p.EndsWith("chapter_live.erk", StringComparison.OrdinalIgnoreCase));

            using var engine = new EraDuelCutinEngine(externalScriptPaths: scripts);
            Assert.True(engine.HasExternalScriptLoaded);

            var eventsSeen = new List<string>();
            engine.VnEventEmitted += (evType, _) =>
            {
                eventsSeen.Add(evType);
                if (evType == "era_vn_line")
                    engine.AdvanceVn();
                else if (evType == "era_vn_choice")
                    engine.SubmitVnChoice("explore");
            };

            bool played = await engine.RunInteractiveVnEventAsync("story_mod_intro", new DuelEraContext(Turn: 2, SelfLp: 3200));
            Assert.True(played);
            Assert.Contains("era_vn_open", eventsSeen);
            Assert.Contains("era_vn_line", eventsSeen);
            Assert.Contains("era_vn_choice", eventsSeen);
            Assert.Contains("era_vn_close", eventsSeen);
            Assert.Equal(53, engine.CurrentAriaFavor); // 50 + 3 from "explore" choice!
        }
        finally
        {
            TryCleanup(root);
        }
    }
}
