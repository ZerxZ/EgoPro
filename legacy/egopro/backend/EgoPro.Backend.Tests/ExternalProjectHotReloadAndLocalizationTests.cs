using System.IO.Compression;
using System.Text;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ExternalProjectHotReloadAndLocalizationTests
{
    private static string CreateTempDir(string prefix)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"egopro_test_{prefix}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDeleteDir(string dir)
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
    public void CreateExternalProjectScaffold_CreatesCanonicalFiveFoldersAndLocalizationExamples()
    {
        string root = CreateTempDir("scaffold");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(
                root,
                title: "测试外部工程",
                author: "Tester");

            Assert.Equal(2, ws.Manifest.SchemaVersion);
            Assert.True(ws.Manifest.HotReloadEnabled);
            Assert.True(Directory.Exists(ws.ScriptsRoot));
            Assert.True(Directory.Exists(ws.DataRoot));
            Assert.True(Directory.Exists(ws.LocalizationRoot));
            Assert.True(Directory.Exists(ws.PackageRoot));
            Assert.True(Directory.Exists(ws.ModsRoot));
            Assert.True(Directory.Exists(ws.SavesRoot));
            Assert.True(Directory.Exists(ws.ExternalDataRoot));

            IReadOnlyList<string> scripts = ws.EnumerateEraScriptFiles();
            Assert.True(scripts.Count >= 2);
            // .ers 模块应排在 .erk 口上之前加载
            int ersIdx = scripts.ToList().FindIndex(static s => s.EndsWith(".ers", StringComparison.OrdinalIgnoreCase));
            int erkIdx = scripts.ToList().FindIndex(static s => s.EndsWith(".erk", StringComparison.OrdinalIgnoreCase));
            Assert.True(ersIdx >= 0 && erkIdx > ersIdx);

            IReadOnlyList<string> dataFiles = ws.EnumerateDataFiles();
            Assert.Contains(dataFiles, static f => f.EndsWith("monster_genders.json", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(dataFiles, static f => f.EndsWith("characters.erc", StringComparison.OrdinalIgnoreCase));

            IReadOnlyList<string> locFiles = ws.EnumerateLocalizationFiles();
            Assert.Contains(locFiles, static f => f.EndsWith("common.csv", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(locFiles, static f => f.Replace('\\', '/').EndsWith("en-US/ui.json", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(locFiles, static f => f.Replace('\\', '/').EndsWith("ja-JP/ui.po", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void Localization_LoadsEnglishJapaneseCsvPoJsonAndZipPacks_WithModOverride()
    {
        string root = CreateTempDir("loc_zip");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root);
            var loc = new ExternalLocalizationManager("zh-CN");
            loc.ReloadFromFiles(ws.EnumerateLocalizationFiles(), ws.GameRoot);

            // 英语 ParaTranz JSON + 多语种 CSV
            Assert.Equal("Start Duel", loc.Translate("ui.start_duel", null, "en-US"));
            Assert.Equal("Duelist", loc.Translate("role.player", null, "en-US"));
            Assert.Equal("Futanari", loc.Translate("gender.futanari", null, "en-US"));
            Assert.Equal("Genderless", loc.Translate("gender.genderless", null, "en-US"));

            // 日语 GNU Gettext .po + 多语种 CSV
            Assert.Equal("デュエル開始", loc.Translate("ui.start_duel", null, "ja-JP"));
            Assert.Equal("デュエリスト", loc.Translate("role.player", null, "ja-JP"));
            Assert.Equal("ふたなり", loc.Translate("gender.futanari", null, "ja-JP"));
            Assert.Equal("無性別", loc.Translate("gender.genderless", null, "ja-JP"));

            // 导出 ja-JP 为 .zip 语言包，然后删除散文件验证纯 .zip 直读
            string jaZipPath = Path.Combine(ws.LocalizationRoot, "ja-JP-pack.zip");
            (bool ok, string outZip, int fileCount, _) = ExternalLocalizationManager.ExportLocaleToZip(ws.LocalizationRoot, "ja-JP", jaZipPath);
            Assert.True(ok);
            Assert.True(File.Exists(outZip));
            Assert.True(fileCount >= 2);

            Directory.Delete(Path.Combine(ws.LocalizationRoot, "ja-JP"), recursive: true);
            File.Delete(Path.Combine(ws.LocalizationRoot, "common.csv"));

            loc.ReloadFromFiles(ws.EnumerateLocalizationFiles(), ws.GameRoot);
            Assert.Equal(1, loc.ZipPackCount);
            Assert.Equal("デュエル開始", loc.Translate("ui.start_duel", null, "ja-JP"));
            Assert.Equal("ふたなり", loc.Translate("gender.futanari", null, "ja-JP"));

            // Mod .zip 覆盖基础语言包
            string modLocDir = Path.Combine(ws.ModsRoot, "jp_mod", "localization");
            Directory.CreateDirectory(modLocDir);
            string modZip = Path.Combine(modLocDir, "ja-JP-override.zip");
            using (ZipArchive z = ZipFile.Open(modZip, ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = z.CreateEntry("ja-JP/override.json");
                using var sw = new StreamWriter(e.Open(), new UTF8Encoding(false));
                sw.Write("{\"ui.start_duel\": \"モッド・デュエル開始！\"}");
            }

            loc.ReloadFromFiles(ws.EnumerateLocalizationFiles(), ws.GameRoot);
            Assert.Equal(2, loc.ZipPackCount);
            Assert.Equal("モッド・デュエル開始！", loc.Translate("ui.start_duel", null, "ja-JP"));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void UiContent_ThemesAndActionsReloadFromMods()
    {
        string root = CreateTempDir("ui_reload");
        try
        {
            var ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root);
            Directory.CreateDirectory(ws.DataRoot);
            File.WriteAllText(Path.Combine(ws.DataRoot, "base.erc"), """
                ui_theme("blue")
                    set_name("晴空")
                    set_colors({ "Accent": "#125599", "LobbyInk": "#163654" })
                ui_entry("stage_actions")
                    set_kind("stage")
                    set_label("行动总览")
                """);
            string mod = Path.Combine(ws.ModsRoot, "ice");
            Directory.CreateDirectory(Path.Combine(mod, "data"));
            File.WriteAllText(Path.Combine(mod, "mod.json"), """{"id":"ice","name":"冰蓝","enabled":true}""");
            string uiFile = Path.Combine(mod, "data", "colors.erc");
            string source = """
                ui_theme("ice")
                    extends("blue")
                    set_name("冰蓝")
                    set_colors({ "Accent": "#1188AA" })
                ui_entry("stage_actions")
                    set_label("今日行动")
                """;
            File.WriteAllText(uiFile, source);
            using var svc = new DuelBackendService(workspace: ws);
            var first = svc.EraContent;
            var ice = Assert.Single(first.UiThemes, t => t.Id == "ice");
            Assert.Equal("#1188AA", ice.Colors["Accent"]);
            Assert.Equal("#163654", ice.Colors["LobbyInk"]);
            Assert.Contains(first.UiEntries, e => e.Id == "stage_actions" && e.Kind == "stage" && e.Label == "今日行动");
            File.WriteAllText(uiFile, source.Replace("今日行动", "自由行动").Replace("#1188AA", "#4488AA"));
            var result = svc.TriggerHotReloadNow();
            Assert.True(result.Success, result.ErrorMessage);
            Assert.NotSame(first, svc.EraContent);
            Assert.Contains(svc.EraContent.UiThemes, t => t.Id == "ice" && t.Colors["Accent"] == "#4488AA");
            Assert.Contains(svc.EraContent.UiEntries, e => e.Id == "stage_actions" && e.Label == "自由行动");
        }
        finally { TryDeleteDir(root); }
    }

    [Fact]
    public async Task DuelBackendService_HotReloadsScriptsDataAndLocalizationLive_WithSyntaxRollbackSafety()
    {
        string root = CreateTempDir("hot_reload");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(root);
            using var svc = new DuelBackendService(workspace: ws);

            Assert.True(svc.HasExternalEraScript);
            Assert.True(svc.IsHotReloadEnabled);

            // 1. 默认怪兽性别为无性别，且 EraScript 可通过 tr(...) 读取英语/日语翻译
            Assert.Equal("genderless", svc.GetCardDetail(90000101)["gender"]);

            svc.SetLocale("en-US");
            IReadOnlyList<EraCutinMessage> enMsgs = await svc.TriggerEraCutinAsync("duel_start");
            Assert.NotEmpty(enMsgs);
            Assert.Contains("External project scripts loaded!", enMsgs[0].Text);

            svc.SetLocale("ja-JP");
            IReadOnlyList<EraCutinMessage> jaMsgs = await svc.TriggerEraCutinAsync("duel_start");
            Assert.NotEmpty(jaMsgs);
            Assert.Contains("外部プロジェクトのスクリプトを読み込みました", jaMsgs[0].Text);

            // 2. 模拟外部编辑器保存 data/monster_genders.json + scripts/duel_events.erk + localization/ja-JP-hot.zip，测试 FileSystemWatcher 自动热重载
            File.WriteAllText(
                Path.Combine(ws.DataRoot, "monster_genders.json"),
                "{\"default_monster_gender\":\"genderless\",\"overrides\":{\"90000101\":\"female\"}}",
                Encoding.UTF8);

            string hotZip = Path.Combine(ws.LocalizationRoot, "ja-JP-hot.zip");
            using (ZipArchive z = ZipFile.Open(hotZip, ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = z.CreateEntry("ja-JP/hot.json");
                using var sw = new StreamWriter(e.Open(), new UTF8Encoding(false));
                sw.Write("{\"duel.hot_tag\": \"ホットリロード成功！\"}");
            }

            File.WriteAllText(
                Path.Combine(ws.ScriptsRoot, "duel_events.erk"),
                "@EVENT(\"duel_start\")\r\n" +
                "@KOJO on_duel_start\r\n" +
                "\tplayer.normal: V2:${tr(\"duel.hot_tag\", \"fallback\")}:${monster_gender(90000101)}:${monster_gender(90000102)}\r\n" +
                "\t@RETURN true\r\n",
                Encoding.UTF8);

            // 等待文件监听防抖和整份内容快照编译完成，允许全套并发回归期间的调度延迟。
            bool sawHotReloadEvent = false;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
            while (DateTime.UtcNow < deadline && !sawHotReloadEvent)
            {
                while (svc.TryDequeueEvent(out BackendOutboundEvent? ev))
                {
                    if (ev?.EventType == "project_hot_reloaded" &&
                        ev.Payload.TryGetValue("success", out object? okVal) && okVal is true &&
                        svc.MonsterGenders.GetMonsterGender(90000101) == EraGender.Female &&
                        svc.Localization.ZipPackCount >= 1)
                    {
                        sawHotReloadEvent = true;
                        break;
                    }
                }
                if (!sawHotReloadEvent)
                    await Task.Delay(50);
            }

            Assert.True(sawHotReloadEvent, "修改外部脚本/数据/.zip 后应自动触发防抖热重载事件");
            Assert.True(svc.HotReloadCount >= 1);
            Assert.Equal("female", svc.GetCardDetail(90000101)["gender"]);
            Assert.Equal("genderless", svc.GetCardDetail(90000102)["gender"]);

            IReadOnlyList<EraCutinMessage> v2Msgs = await svc.TriggerEraCutinAsync("duel_start");
            Assert.NotEmpty(v2Msgs);
            Assert.Contains("V2:ホットリロード成功！:female:genderless", v2Msgs[0].Text);

            // 不发布半写入的 .erc，也不要因 .ers 编译失败意外切换已加载的原文。
            svc.SetHotReloadEnabled(false);
            var active = svc.EraContent;
            string draft = Path.Combine(ws.DataRoot, "editing.erc");
            File.WriteAllText(draft, "ui_text(\"test.pending\")\n    set_text(\"unfinished", Encoding.UTF8);
            var invalidData = svc.TriggerHotReloadNow();
            Assert.False(invalidData.Success);
            Assert.Same(active, svc.EraContent);
            File.WriteAllText(draft, "ui_text(\"test.pending\")\n    set_text(\"ready\")", Encoding.UTF8);

            // 3. 写入语法错误脚本时应安全报错并保留上一个可用运行时不中断
            File.WriteAllText(
                Path.Combine(ws.ScriptsRoot, "broken_syntax.ers"),
                "export function broken( { @@@ invalid",
                Encoding.UTF8);

            ExternalProjectReloadResult failedRes = svc.TriggerHotReloadNow();
            Assert.False(failedRes.Success);
            Assert.Same(active, svc.EraContent);
            Assert.False(string.IsNullOrWhiteSpace(failedRes.ErrorMessage));

            IReadOnlyList<EraCutinMessage> stillAlive = await svc.TriggerEraCutinAsync("duel_start");
            Assert.NotEmpty(stillAlive);
            Assert.Contains("V2:ホットリロード成功！:female:genderless", stillAlive[0].Text);
            File.Delete(Path.Combine(ws.ScriptsRoot, "broken_syntax.ers"));
            Assert.True(svc.TriggerHotReloadNow().Success);
            Assert.Equal("ready", svc.EraContent.UiText("test.pending"));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void GameDeployService_DeploysFiveFoldersIncludingZipAndPck_AndBlocksKonamiAssets()
    {
        string srcRoot = CreateTempDir("deploy_src");
        string outRoot = CreateTempDir("deploy_out");
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(srcRoot, "绿包五目录测试", "Tester");
            File.WriteAllBytes(Path.Combine(ws.PackageRoot, "original_theme.pck"), [0x47, 0x44, 0x50, 0x43]);
            ExternalLocalizationManager.ExportLocaleToZip(ws.LocalizationRoot, "en-US", Path.Combine(ws.LocalizationRoot, "en-US-pack.zip"));

            // 故意混入违规文件以测试零科乐美过滤器
            File.WriteAllText(Path.Combine(ws.DataRoot, "cards.cdb"), "forbidden");
            File.WriteAllText(Path.Combine(ws.ModsRoot, "bad.ypk"), "forbidden");
            Directory.CreateDirectory(Path.Combine(ws.DataRoot, "pics"));
            File.WriteAllText(Path.Combine(ws.DataRoot, "pics", "12345.jpg"), "forbidden");

            DeployGameResult res = GameDeployService.DeployGame(new DeployGameOptions(
                SourceProjectRoot: srcRoot,
                OutputDirectory: outRoot,
                GameTitle: "绿包五目录测试",
                IncludeModsFolder: true,
                IncludeByodPlaceholder: true));

            Assert.True(res.Success);
            Assert.True(File.Exists(Path.Combine(outRoot, "scripts", "duel_events.erk")));
            Assert.True(File.Exists(Path.Combine(outRoot, "data", "monster_genders.json")));
            Assert.True(File.Exists(Path.Combine(outRoot, "localization", "en-US-pack.zip")));
            Assert.True(File.Exists(Path.Combine(outRoot, "localization", "ja-JP", "ui.po")));
            Assert.True(File.Exists(Path.Combine(outRoot, "package", "original_theme.pck")));
            Assert.True(Directory.Exists(Path.Combine(outRoot, "mods")));

            Assert.False(File.Exists(Path.Combine(outRoot, "data", "cards.cdb")));
            Assert.False(File.Exists(Path.Combine(outRoot, "mods", "bad.ypk")));
            Assert.False(Directory.Exists(Path.Combine(outRoot, "data", "pics")));
        }
        finally
        {
            TryDeleteDir(srcRoot);
            TryDeleteDir(outRoot);
        }
    }

    [Fact]
    public void AboutNoticeAndLocalization_ContainOriginalWorkAttributionAndAgplAcrossLocales()
    {
        // 1. 验证纯 C# 后端真源：原作归属、无官方关联、AGPL-3.0-or-later、素材授权范围
        var about = OpenSourceCreditsCatalog.About;
        Assert.Contains("高桥和希", about.PlainTextNotice);
        Assert.Contains("Studio Dice", about.PlainTextNotice);
        Assert.Contains("集英社", about.PlainTextNotice);
        Assert.Contains("KONAMI", about.PlainTextNotice);
        Assert.Contains("AGPL-3.0-or-later", about.PlainTextNotice);
        Assert.Contains("无任何官方关联", about.PlainTextNotice);
        Assert.Contains("第三方素材", about.PlainTextNotice);
        Assert.DoesNotContain("归创作者所有", about.PlainTextNotice);
        Assert.DoesNotContain("官方授权", about.PlainTextNotice);
        Assert.DoesNotContain("正版同人", about.PlainTextNotice);

        Assert.Contains("高桥和希", EraGenderRules.LauncherComplianceNotice);
        Assert.Contains("AGPL-3.0-or-later", EraGenderRules.LauncherComplianceNotice);

        var egoLicense = OpenSourceCreditsCatalog.FindLicenseById("lic_egopro");
        Assert.NotNull(egoLicense);
        Assert.Equal("AGPL-3.0-or-later", egoLicense!.SpdxIdentifier);
        Assert.Contains("GNU AFFERO GENERAL PUBLIC LICENSE", egoLicense.FullLicenseText);
        Assert.Contains("END OF TERMS AND CONDITIONS", egoLicense.FullLicenseText);
        Assert.Equal("AGPL-3.0-or-later", OpenSourceCreditsCatalog.FindLicenseById("lic_edopro_core_notice")?.SpdxIdentifier);
        Assert.Equal("AGPL-3.0-or-later", OpenSourceCreditsCatalog.FindLicenseById("lic_kcg_core")?.SpdxIdentifier);

        // 2. 验证仓库多语种 localization/ 目录（zh-CN / en-US / ja-JP）同步加载关于与许可词条
        string? repoRoot = FindRepoRootWithLocalization();
        Assert.False(string.IsNullOrEmpty(repoRoot));
        string locDir = Path.Combine(repoRoot!, "localization");
        string[] files = Directory.EnumerateFiles(locDir, "*", SearchOption.AllDirectories)
            .Where(static f =>
            {
                string ext = Path.GetExtension(f);
                return ext.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".json", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".po", StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(static f => f, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var loc = new ExternalLocalizationManager("zh-CN");
        loc.ReloadFromFiles(files, repoRoot!);

        Assert.Equal("关于与许可", loc.Translate("ui.about", null, "zh-CN"));
        Assert.Equal("About & Licenses", loc.Translate("ui.about", null, "en-US"));
        Assert.Equal("このアプリについて・ライセンス", loc.Translate("ui.about", null, "ja-JP"));

        Assert.Contains("高桥和希", loc.Translate("about.original_work", null, "zh-CN"));
        Assert.Contains("Kazuki Takahashi", loc.Translate("about.original_work", null, "en-US"));
        Assert.Contains("高橋和希", loc.Translate("about.original_work", null, "ja-JP"));

        Assert.Contains("AGPL-3.0-or-later", loc.Translate("about.license", null, "zh-CN"));
        Assert.Contains("AGPL-3.0-or-later", loc.Translate("about.license", null, "en-US"));
        Assert.Contains("AGPL-3.0-or-later", loc.Translate("about.license", null, "ja-JP"));

        Assert.Contains("无任何官方关联", loc.Translate("about.non_affiliated", null, "zh-CN"));
        Assert.Contains("no official affiliation", loc.Translate("about.non_affiliated", null, "en-US"));
        Assert.Contains("公式な関係", loc.Translate("about.non_affiliated", null, "ja-JP"));

        Assert.Contains("第三方素材", loc.Translate("about.assets_and_noncommercial", null, "zh-CN"));
        Assert.Contains("third-party assets", loc.Translate("about.assets_and_noncommercial", null, "en-US"));
        Assert.Contains("第三者の素材", loc.Translate("about.assets_and_noncommercial", null, "ja-JP"));
    }

    private static string? FindRepoRootWithLocalization()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "EgoPro.csproj"))
                && Directory.Exists(Path.Combine(dir.FullName, "localization")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
