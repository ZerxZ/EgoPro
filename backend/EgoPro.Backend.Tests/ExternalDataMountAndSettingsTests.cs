using System.IO.Compression;
using System.Text;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ExternalDataMountAndSettingsTests
{
    private static string CreateTempDir(string prefix)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"egopro_byod_{prefix}_{Guid.NewGuid():N}");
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
    public void LauncherUserSettings_PersistsExternalPathGenderAndLocaleInSavesFolder()
    {
        string savesDir = CreateTempDir("saves");
        try
        {
            var settings = new LauncherUserSettings
            {
                ExternalDataRoot = @"D:\Games\MDPro3",
                DisableAutoDetectExternalData = false,
                PlayerName = "玩家",
                PlayerGender = "futanari",
                Locale = "ja-JP",
            };
            settings.Save(savesDir);

            Assert.True(File.Exists(LauncherUserSettings.GetSettingsPath(savesDir)));
            LauncherUserSettings loaded = LauncherUserSettings.Load(savesDir);
            Assert.Equal(@"D:\Games\MDPro3", loaded.ExternalDataRoot);
            Assert.False(loaded.DisableAutoDetectExternalData);
            Assert.Equal("玩家", loaded.PlayerName);
            Assert.Equal("futanari", loaded.PlayerGender);
            Assert.Equal("ja-JP", loaded.Locale);
        }
        finally
        {
            TryDeleteDir(savesDir);
        }
    }

    [Fact]
    public void ExternalDataMount_DetectsYgoProAndYpkEmbeddedPicsCoverAndSound_AndNormalizesSubfolder()
    {
        string mockRoot = CreateTempDir("ygopro_mock");
        string extraExpDir = Path.Combine(CreateTempDir("extra_ext"), "expansions");
        try
        {
            // 构建最小合规模拟 YGOPro 结构（100% 原创占位卡号，不含任何第三方素材）
            Directory.CreateDirectory(Path.Combine(mockRoot, "Data"));
            Directory.CreateDirectory(Path.Combine(mockRoot, "pics"));
            Directory.CreateDirectory(Path.Combine(mockRoot, "textures"));
            Directory.CreateDirectory(Path.Combine(mockRoot, "Sound"));
            Directory.CreateDirectory(Path.Combine(mockRoot, "Deck"));
            Directory.CreateDirectory(Path.Combine(mockRoot, "expansions"));

            File.WriteAllBytes(Path.Combine(mockRoot, "textures", "cover.png"), [0x89, 0x50, 0x4E, 0x47]);
            File.WriteAllText(Path.Combine(mockRoot, "Deck", "MyOriginal.ydk"), "#main\n90000101\n#extra\n!side\n", Encoding.UTF8);

            // 创建包含 pics/90000999.png 与 script/c90000999.lua 的模拟 .ypk 扩展包
            string sampleYpk = Path.Combine(mockRoot, "expansions", "sample_diy.ypk");
            using (ZipArchive z = ZipFile.Open(sampleYpk, ZipArchiveMode.Create))
            {
                ZipArchiveEntry artEntry = z.CreateEntry("pics/90000999.png");
                using (Stream s = artEntry.Open())
                    s.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

                ZipArchiveEntry luaEntry = z.CreateEntry("script/c90000999.lua");
                using (var sw = new StreamWriter(luaEntry.Open(), new UTF8Encoding(false)))
                    sw.Write("-- original test script");
            }

            // 即使误选了 Data 子目录，NormalizeSelectedRoot 也会自动识别父级根目录
            ExternalFolderInspection inspect = ExternalDataMount.InspectExternalFolder(Path.Combine(mockRoot, "Data"));
            Assert.True(inspect.IsValid);
            Assert.Equal(Path.GetFullPath(mockRoot), inspect.NormalizedRoot);
            Assert.Equal(1, inspect.SoundDirCount);

            using var mount = new ExternalDataMount(explicitRoot: mockRoot, locale: "zh-CN", allowAutoDetect: false);
            Assert.True(mount.HasExternalData);
            Assert.Equal(Path.GetFullPath(Path.Combine(mockRoot, "textures", "cover.png")), mount.CardBackPath);
            Assert.Single(mount.SoundDirectories);
            Assert.True(mount.ArchiveArtEntryCount >= 1);

            // 懒解压验证 .ypk 内嵌 pics/90000999.png 可按卡号直接解析为可用本地路径
            string? resolvedArt = mount.ResolveCardArtPath(90000999);
            Assert.False(string.IsNullOrWhiteSpace(resolvedArt));
            Assert.True(File.Exists(resolvedArt));

            // 恢复内置原创模式（allowAutoDetect: false + explicitRoot: null）不回退探测本机默认目录
            using var builtinOnly = new ExternalDataMount(explicitRoot: null, locale: "zh-CN", allowAutoDetect: false);
            Assert.False(builtinOnly.HasExternalData);
            Assert.Null(builtinOnly.MountedRoot);
        }
        finally
        {
            TryDeleteDir(mockRoot);
            TryDeleteDir(Path.GetDirectoryName(extraExpDir)!);
        }
    }

    [Fact]
    public void ImportExternalArchive_ValidatesYpkSafelyAndBlocksPathTraversal()
    {
        string tempRoot = CreateTempDir("import_arc");
        string extTarget = Path.Combine(tempRoot, "external_data");
        try
        {
            // 1. 合法 .ypk 应导入到 external_data/expansions/
            string goodYpk = Path.Combine(tempRoot, "custom_pack.ypk");
            using (ZipArchive z = ZipFile.Open(goodYpk, ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = z.CreateEntry("script/c90000888.lua");
                using var sw = new StreamWriter(e.Open(), new UTF8Encoding(false));
                sw.Write("-- valid");
            }

            ExternalArchiveImportResult goodRes = ExternalDataMount.ImportExternalArchive(goodYpk, extTarget);
            Assert.True(goodRes.Success);
            Assert.Equal(1, goodRes.ScriptCount);
            Assert.True(File.Exists(Path.Combine(extTarget, "expansions", "custom_pack.ypk")));

            // 2. 含路径穿越条目的恶意 .ypk 必须拦截拒绝
            string badYpk = Path.Combine(tempRoot, "evil_traversal.ypk");
            using (ZipArchive z = ZipFile.Open(badYpk, ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = z.CreateEntry("../escape.lua");
                using var sw = new StreamWriter(e.Open(), new UTF8Encoding(false));
                sw.Write("-- blocked");
            }

            ExternalArchiveImportResult badRes = ExternalDataMount.ImportExternalArchive(badYpk, extTarget);
            Assert.False(badRes.Success);
            Assert.Contains("路径穿越", badRes.Message);
            Assert.False(File.Exists(Path.Combine(extTarget, "expansions", "evil_traversal.ypk")));
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }

    [Fact]
    public void DuelSkinProfile_DiscoversManifestLooseTexturesAndBlocksTraversal()
    {
        string tempRoot = CreateTempDir("duel_skin");
        try
        {
            // 1. 无皮肤目录时平滑回退到内置程序化默认主题
            DuelSkinProfile fallback = DuelSkinProfile.Discover(tempRoot, null);
            Assert.Equal("builtin_procedural", fallback.SourceKind);
            Assert.False(fallback.HasCustomAssets);

            // 2. 通用 skins/<theme>/duel_skin.json 清单解析 + 路径穿越拦截
            string themeDir = Path.Combine(tempRoot, "skins", "starlight_stone");
            Directory.CreateDirectory(themeDir);
            string matPng = Path.Combine(themeDir, "mat.png");
            string secretOutside = Path.Combine(tempRoot, "outside.png");
            File.WriteAllBytes(matPng, [0x89, 0x50, 0x4E, 0x47]);
            File.WriteAllBytes(secretOutside, [0x89, 0x50, 0x4E, 0x47]);

            File.WriteAllText(Path.Combine(themeDir, "duel_skin.json"),
                """
                {
                  "name": "Starlight Stone",
                  "mat_texture": "mat.png",
                  "card_back": "../../outside.png",
                  "self_accent": "#4AE0FF"
                }
                """);

            DuelSkinProfile skin = DuelSkinProfile.Discover(tempRoot, null);
            Assert.Equal("skin_manifest", skin.SourceKind);
            Assert.Equal("Starlight Stone", skin.SkinName);
            Assert.Equal(Path.GetFullPath(matPng), skin.MatTexturePath);
            Assert.Null(skin.CardBackPath); // ../../outside.png 必须被路径穿越保护拒绝
            Assert.Equal("#4AE0FF", skin.SelfAccentHex);
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }

    [Fact]
    public void ExternalDataMount_FullStandardYgoProStructure_AdaptsScriptsFieldArtTexturesBotConfAndAudio()
    {
        string tempRoot = CreateTempDir("ygopro_full");
        try
        {
            // 模拟标准 YGOPro / MyCard 目录（与 %LOCALAPPDATA%\YGOPro 1:1 对齐，使用纯原创卡号段 90000101+）
            File.WriteAllBytes(Path.Combine(tempRoot, "cards.cdb"), [0x53, 0x51, 0x4C, 0x69, 0x74, 0x65]);
            File.WriteAllText(Path.Combine(tempRoot, "strings.conf"), "!setname 0x999 星光\n");
            File.WriteAllText(Path.Combine(tempRoot, "lflist.conf"), "#2026.01\n");
            File.WriteAllText(Path.Combine(tempRoot, "bot.conf"),
                """
                #bots list
                !苍穹巨龙
                Name=苍穹巨龙 Deck=BlueEyes Dialog=default
                AI_LV4 SUPPORT_MASTER_RULE_2020
                """);

            Directory.CreateDirectory(Path.Combine(tempRoot, "script"));
            File.WriteAllText(Path.Combine(tempRoot, "script", "c90000101.lua"), "-- original test");

            Directory.CreateDirectory(Path.Combine(tempRoot, "pics", "field"));
            File.WriteAllBytes(Path.Combine(tempRoot, "pics", "90000101.jpg"), [0xFF, 0xD8, 0xFF]);
            File.WriteAllBytes(Path.Combine(tempRoot, "pics", "field", "90000101.jpg"), [0xFF, 0xD8, 0xFF]);

            Directory.CreateDirectory(Path.Combine(tempRoot, "textures"));
            File.WriteAllBytes(Path.Combine(tempRoot, "textures", "bg.jpg"), [0xFF, 0xD8, 0xFF]);
            File.WriteAllBytes(Path.Combine(tempRoot, "textures", "cover.jpg"), [0xFF, 0xD8, 0xFF]);
            File.WriteAllBytes(Path.Combine(tempRoot, "textures", "cover2.jpg"), [0xFF, 0xD8, 0xFF]);
            File.WriteAllBytes(Path.Combine(tempRoot, "textures", "field-transparent2.png"), [0x89, 0x50, 0x4E, 0x47]);

            Directory.CreateDirectory(Path.Combine(tempRoot, "sound", "BGM", "duel"));
            Directory.CreateDirectory(Path.Combine(tempRoot, "sound", "BGM", "win"));
            File.WriteAllBytes(Path.Combine(tempRoot, "sound", "summon.wav"), [0x52, 0x49, 0x46, 0x46]);
            File.WriteAllBytes(Path.Combine(tempRoot, "sound", "activate.wav"), [0x52, 0x49, 0x46, 0x46]);
            File.WriteAllBytes(Path.Combine(tempRoot, "sound", "BGM", "duel", "track1.mp3"), [0x49, 0x44, 0x33]);
            File.WriteAllBytes(Path.Combine(tempRoot, "sound", "BGM", "win", "win1.mp3"), [0x49, 0x44, 0x33]);

            Directory.CreateDirectory(Path.Combine(tempRoot, "deck"));
            File.WriteAllText(Path.Combine(tempRoot, "deck", "MyStarter.ydk"), "#main\n90000101\n#extra\n!side\n");
            Directory.CreateDirectory(Path.Combine(tempRoot, "WindBot", "Decks"));
            File.WriteAllText(Path.Combine(tempRoot, "WindBot", "Decks", "AI_BlueEyes.ydk"), "#main\n90000101\n#extra\n!side\n");
            Directory.CreateDirectory(Path.Combine(tempRoot, "single"));
            File.WriteAllText(Path.Combine(tempRoot, "single", "sample1.lua"), "-- puzzle");
            Directory.CreateDirectory(Path.Combine(tempRoot, "pack"));
            File.WriteAllText(Path.Combine(tempRoot, "pack", "Pack1.ydk"), "#main\n90000101\n");

            // 误选 textures/ 或 script/ 子目录时必须自动上探到 YGOPro 根目录
            Assert.Equal(Path.GetFullPath(tempRoot), ExternalDataMount.NormalizeSelectedRoot(Path.Combine(tempRoot, "textures")));
            Assert.Equal(Path.GetFullPath(tempRoot), ExternalDataMount.NormalizeSelectedRoot(Path.Combine(tempRoot, "script")));
            Assert.Equal(Path.GetFullPath(tempRoot), ExternalDataMount.NormalizeSelectedRoot(Path.Combine(tempRoot, "sound")));

            using var mount = new ExternalDataMount(explicitRoot: tempRoot, allowAutoDetect: false);
            Assert.True(mount.HasExternalData);
            Assert.Equal("YGOPro (标准客户端)", mount.DetectedClientKind);
            Assert.Single(mount.ScriptDirectories);
            Assert.Single(mount.FieldArtDirectories);
            Assert.NotNull(mount.ResolveCardArtPath(90000101));
            Assert.NotNull(mount.ResolveFieldArtPath(90000101));
            Assert.EndsWith("cover.jpg", mount.Skin.CardBackPath, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("cover2.jpg", mount.Skin.OpponentCardBackPath, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("bg.jpg", mount.Skin.MatTexturePath, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("field-transparent2.png", mount.Skin.FieldOverlayPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, mount.Audio.SfxCount);
            Assert.Equal(2, mount.Audio.BgmCount);
            Assert.Equal(1, mount.SinglePuzzleCount);
            Assert.Equal(1, mount.PackDeckCount);
            Assert.NotNull(mount.StringsConfPath);

            // bot.conf 中文名应正确映射到 WindBot 卡组选项
            Assert.Contains(mount.BotDecks, d => d.DisplayName.Contains("苍穹巨龙") && d.WindBotExecutorHint == "BlueEyes");
            Assert.Contains(mount.PlayerDecks, d => d.DisplayName.Contains("MyStarter"));
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }

    [Fact]
    public void ExternalDataMount_YgoMobileAndroidLayout_LoadsScriptsZipPicsZipConfAndWindbot()
    {
        string tempRoot = CreateTempDir("ygomobile_android");
        try
        {
            // 模拟 Android /storage/emulated/0/YGOMobile 目录结构（100% 原创卡号段 90000201+）
            File.WriteAllBytes(Path.Combine(tempRoot, "cards.cdb"), [0x53, 0x51, 0x4C, 0x69, 0x74, 0x65]);
            File.WriteAllText(Path.Combine(tempRoot, "pack.db.sql"), "-- empty");

            Directory.CreateDirectory(Path.Combine(tempRoot, "conf"));
            File.WriteAllText(Path.Combine(tempRoot, "conf", "lflist.conf"), "#2026.01\n");
            File.WriteAllText(Path.Combine(tempRoot, "conf", "strings.conf"), "!setname 0x999 星光\n");

            // YGOMobile: pics.zip 在根目录 + scripts/scripts.zip 在复数 scripts/ 子目录
            using (ZipArchive picsZip = ZipFile.Open(Path.Combine(tempRoot, "pics.zip"), ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = picsZip.CreateEntry("pics/90000201.jpg");
                using Stream s = e.Open();
                s.Write([0xFF, 0xD8, 0xFF, 0xE0]);
            }

            Directory.CreateDirectory(Path.Combine(tempRoot, "scripts"));
            using (ZipArchive scZip = ZipFile.Open(Path.Combine(tempRoot, "scripts", "scripts.zip"), ZipArchiveMode.Create))
            {
                ZipArchiveEntry e = scZip.CreateEntry("script/c90000201.lua");
                using var sw = new StreamWriter(e.Open());
                sw.Write("-- original script");
            }

            Directory.CreateDirectory(Path.Combine(tempRoot, "deck"));
            File.WriteAllText(Path.Combine(tempRoot, "deck", "PhoneDeck.ydk"), "#main\n90000201\n#extra\n!side\n");
            Directory.CreateDirectory(Path.Combine(tempRoot, "windbot", "decks"));
            File.WriteAllText(Path.Combine(tempRoot, "windbot", "decks", "AI_Starlight.ydk"), "#main\n90000201\n#extra\n!side\n");
            Directory.CreateDirectory(Path.Combine(tempRoot, "textures"));
            File.WriteAllBytes(Path.Combine(tempRoot, "textures", "cover.jpg"), [0xFF, 0xD8, 0xFF]);

            Assert.True(ExternalDataMount.HasReadablePayload(tempRoot));
            Assert.Equal(Path.GetFullPath(tempRoot), ExternalDataMount.NormalizeSelectedRoot(Path.Combine(tempRoot, "scripts")));
            Assert.Equal(Path.GetFullPath(tempRoot), ExternalDataMount.NormalizeSelectedRoot(Path.Combine(tempRoot, "conf")));

            using var mount = new ExternalDataMount(explicitRoot: tempRoot, allowAutoDetect: false);
            Assert.True(mount.HasExternalData);
            Assert.Equal("YGOMobile", mount.DetectedClientKind);
            Assert.Single(mount.DatabasePaths);
            Assert.Contains(mount.ScriptArchives, p => p.EndsWith("scripts.zip", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(1, mount.ArchiveArtEntryCount);
            Assert.NotNull(mount.ResolveCardArtPath(90000201));
            Assert.NotEmpty(mount.BanlistPaths);
            Assert.NotNull(mount.StringsConfPath);
            Assert.Contains(mount.PlayerDecks, d => d.DisplayName.Contains("PhoneDeck"));
            Assert.Contains(mount.BotDecks, d => d.WindBotExecutorHint == "Starlight");
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }

    [Fact]
    public void ExternalDataMount_AndroidContentUriAndPermissionEmptyDir_AreHandledSafely()
    {
        Assert.Equal(
            "/storage/emulated/0/YGOMobile",
            ExternalDataMount.TryConvertAndroidContentUriToPath(
                "content://com.android.externalstorage.documents/tree/primary%3AYGOMobile"));
        Assert.Equal(
            "/storage/emulated/0/YGOMobile",
            ExternalDataMount.TryConvertAndroidContentUriToPath(
                "content://com.android.externalstorage.documents/tree/primary%3AYGOMobile/document/primary%3AYGOMobile"));
        Assert.Equal(
            "/storage/1A2B-3C4D/YGOMobile",
            ExternalDataMount.TryConvertAndroidContentUriToPath(
                "content://com.android.externalstorage.documents/tree/1A2B-3C4D%3AYGOMobile"));

        // 模拟 Android 11+ 未授予 MANAGE_EXTERNAL_STORAGE 时仅可见空子目录、或仅 pics/ 中有媒体图片但 cards.cdb 不可读的假阳性场景
        string emptyPermDir = CreateTempDir("android_no_perm");
        try
        {
            Directory.CreateDirectory(Path.Combine(emptyPermDir, "pics"));
            Directory.CreateDirectory(Path.Combine(emptyPermDir, "scripts"));
            Directory.CreateDirectory(Path.Combine(emptyPermDir, "conf"));
            Assert.False(ExternalDataMount.HasReadablePayload(emptyPermDir));

            // Android Scoped Storage 下 pics/ 内单个媒体图片可见，但无 cards.cdb / pics.zip / scripts 可读时，严格模式必须返回 false
            File.WriteAllBytes(Path.Combine(emptyPermDir, "pics", "90000301.jpg"), [0xFF, 0xD8, 0xFF]);
            Assert.False(ExternalDataMount.HasReadablePayload(emptyPermDir, requireNonMediaPayload: true));

            // 一旦真正拥有可读的 cards.cdb，严格模式立即返回 true
            File.WriteAllBytes(Path.Combine(emptyPermDir, "cards.cdb"), [0x53, 0x51, 0x4C, 0x69, 0x74, 0x65]);
            Assert.True(ExternalDataMount.HasReadablePayload(emptyPermDir, requireNonMediaPayload: true));
        }
        finally
        {
            TryDeleteDir(emptyPermDir);
        }
    }

    [Fact]
    public async Task DuelBackendService_CorruptExternalCardsCdb_FallsBackGracefullyWithoutCrashing()
    {
        string tempRoot = CreateTempDir("corrupt_cdb");
        try
        {
            // 写入损坏的 cards.cdb，验证构造函数绝不抛未捕获异常阻塞游戏启动，且仍能正常以内置卡包开局
            File.WriteAllBytes(Path.Combine(tempRoot, "cards.cdb"), Encoding.ASCII.GetBytes("NOT_A_VALID_SQLITE_DB"));
            await using var svc = new DuelBackendService(explicitExternalRoot: tempRoot, allowAutoDetectExternal: false);

            Assert.False(string.IsNullOrWhiteSpace(svc.ExternalLoadWarning));
            Assert.True(svc.NamedCards.GetAllCards().Count > 0);
            Assert.True(svc.GetCatalogSnapshot().TryGetValue("external_load_warning", out object? warnObj));
            Assert.False(string.IsNullOrWhiteSpace(warnObj?.ToString()));

            await svc.StartDuelAsync(new StartDuelRequest(EnableInteractiveVn: false));
            await svc.StopDuelAsync();
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }

    [Fact]
    public async Task DuelBackendService_DisposedConcurrentlyDuringStartDuel_DoesNotDeadlockOrThrow()
    {
        var svc = new DuelBackendService(explicitExternalRoot: null, allowAutoDetectExternal: false);
        Task startTask = Task.Run(() => svc.StartDuelAsync(new StartDuelRequest(EnableInteractiveVn: false)));
        await Task.Delay(35);

        // 模拟 Android 热切换外部卡库时并发销毁旧服务，必须在极短时间内干净退出且无死锁/ObjectDisposedException
        Task disposeTask = svc.DisposeAsync().AsTask();
        await Task.WhenAll(startTask, disposeTask).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void LauncherUserSettings_UiTheme_DefaultsAndPersistsRoundTrip()
    {
        string tempRoot = CreateTempDir("ui_theme_settings");
        try
        {
            var fresh = LauncherUserSettings.Load(tempRoot);
            Assert.Equal("cyber_lime", fresh.UiTheme);

            fresh.UiTheme = "ivory_daylight";
            fresh.Save(tempRoot);

            var reloaded = LauncherUserSettings.Load(tempRoot);
            Assert.Equal("ivory_daylight", reloaded.UiTheme);
        }
        finally
        {
            TryDeleteDir(tempRoot);
        }
    }
}
