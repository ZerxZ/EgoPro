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

            var mount = new ExternalDataMount(explicitRoot: mockRoot, locale: "zh-CN", allowAutoDetect: false);
            Assert.True(mount.HasExternalData);
            Assert.Equal(Path.GetFullPath(Path.Combine(mockRoot, "textures", "cover.png")), mount.CardBackPath);
            Assert.Single(mount.SoundDirectories);
            Assert.True(mount.ArchiveArtEntryCount >= 1);

            // 懒解压验证 .ypk 内嵌 pics/90000999.png 可按卡号直接解析为可用本地路径
            string? resolvedArt = mount.ResolveCardArtPath(90000999);
            Assert.False(string.IsNullOrWhiteSpace(resolvedArt));
            Assert.True(File.Exists(resolvedArt));

            // 恢复内置原创模式（allowAutoDetect: false + explicitRoot: null）不回退探测本机默认目录
            var builtinOnly = new ExternalDataMount(explicitRoot: null, locale: "zh-CN", allowAutoDetect: false);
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
}
