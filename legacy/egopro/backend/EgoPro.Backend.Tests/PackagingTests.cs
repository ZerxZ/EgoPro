using EgoPro.Backend;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class PackagingTests
{
    [Fact]
    public void WorkspaceLocator_SupportsEmueraDragDropAndExeSiblingFolder()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "EgoPro", "ws-locator-" + Guid.NewGuid().ToString("N"));
        string droppedProject = Path.Combine(tempRoot, "DroppedGame");
        string exeSibling = Path.Combine(tempRoot, "ExeSibling");
        try
        {
            Directory.CreateDirectory(Path.Combine(droppedProject, "content", "kojo", "aria"));
            File.WriteAllText(Path.Combine(droppedProject, "content", "kojo", "aria", "duel_cutin.erk"), "@EVENT duel_start {}");
            EgoProWorkspaceLocator.SaveManifest(droppedProject, new EgoProProjectManifest
            {
                Title = "Dragged Era Game",
                Version = "1.2.3",
                Author = "Tester",
            });

            Directory.CreateDirectory(Path.Combine(exeSibling, "content"));
            EgoProWorkspaceLocator.SaveManifest(exeSibling, new EgoProProjectManifest { Title = "Sibling Game" });

            // 1. 模拟 Emuera：把项目目录拖到 EgoPro.exe 上（args[1] 为目录路径）
            EgoProWorkspaceLocator dropped = EgoProWorkspaceLocator.Resolve(
                executableDir: exeSibling,
                commandLineArgs: ["EgoPro.exe", droppedProject]);
            Assert.Equal(Path.GetFullPath(droppedProject), dropped.GameRoot);
            Assert.Equal("cli_arg", dropped.ResolutionSource);
            Assert.Equal("Dragged Era Game", dropped.Manifest.Title);
            Assert.True(File.Exists(dropped.ResolveEntryKojoPath()));

            // 2. 模拟 Emuera 绿包直跑：双击 exe 读取同级目录
            EgoProWorkspaceLocator sibling = EgoProWorkspaceLocator.Resolve(
                executableDir: exeSibling,
                commandLineArgs: ["EgoPro.exe"]);
            Assert.Equal(Path.GetFullPath(exeSibling), sibling.GameRoot);
            Assert.Equal("exe_sibling", sibling.ResolutionSource);
            Assert.Equal("Sibling Game", sibling.Manifest.Title);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void GameDeployService_ProducesOpenFolderEmueraPackageAndFiltersCopyrightFiles()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "EgoPro", "deploy-test-" + Guid.NewGuid().ToString("N"));
        string srcProj = Path.Combine(tempRoot, "SourceProj");
        string fakeTpl = Path.Combine(tempRoot, "TemplateWin64");
        string outDir = Path.Combine(tempRoot, "OutRelease");

        try
        {
            // 构造源工程：含合法原创脚本 + 故意混入受版权保护/非法分发文件
            Directory.CreateDirectory(Path.Combine(srcProj, "content", "kojo", "aria"));
            Directory.CreateDirectory(Path.Combine(srcProj, "content", "pics"));
            File.WriteAllText(Path.Combine(srcProj, "content", "kojo", "aria", "duel_cutin.erk"), "@EVENT test {}");
            File.WriteAllText(Path.Combine(srcProj, "content", "cards.cdb"), "forbidden");
            File.WriteAllText(Path.Combine(srcProj, "content", "illegal.ypk"), "forbidden");
            File.WriteAllText(Path.Combine(srcProj, "content", "pics", "12345.jpg"), "forbidden");

            // 构造模拟预编译运行时模板（EgoPro.exe + EgoPro.pck + data_EgoPro/）
            Directory.CreateDirectory(Path.Combine(fakeTpl, "data_EgoPro_windows_x86_64"));
            File.WriteAllText(Path.Combine(fakeTpl, "EgoPro.exe"), "FAKE_EXE");
            File.WriteAllText(Path.Combine(fakeTpl, "EgoPro.pck"), "FAKE_PCK");
            File.WriteAllText(Path.Combine(fakeTpl, "data_EgoPro_windows_x86_64", "EgoPro.dll"), "FAKE_DLL");

            DeployGameResult res = GameDeployService.DeployGame(new DeployGameOptions(
                SourceProjectRoot: srcProj,
                OutputDirectory: outDir,
                GameTitle: "Starlight Chronicles",
                Version: "0.9.0",
                Author: "AriaDev",
                ExecutableBaseName: "StarlightGame",
                RuntimeTemplateDir: fakeTpl,
                IncludeModsFolder: true,
                IncludeByodPlaceholder: true));

            Assert.True(res.Success, res.Summary);
            Assert.True(res.HasExecutableRuntime);
            Assert.Equal(1, res.CopiedContentFiles);
            Assert.True(File.Exists(Path.Combine(outDir, "StarlightGame.exe")));
            Assert.True(File.Exists(Path.Combine(outDir, "StarlightGame.pck")));
            Assert.True(File.Exists(Path.Combine(outDir, "egopro.project.json")));
            Assert.True(File.Exists(Path.Combine(outDir, "content", "kojo", "aria", "duel_cutin.erk")));
            Assert.True(Directory.Exists(Path.Combine(outDir, "mods")));
            Assert.True(Directory.Exists(Path.Combine(outDir, "saves")));
            Assert.True(File.Exists(Path.Combine(outDir, "external_data", "README_BYOD.txt")));
            string notices = Path.Combine(outDir, "licenses", "EgoPro");
            Assert.Contains("AGPL-3.0-or-later", File.ReadAllText(Path.Combine(notices, "LICENSE")));
            Assert.Contains("END OF TERMS AND CONDITIONS", File.ReadAllText(Path.Combine(notices, "COPYING")));
            Assert.True(File.Exists(Path.Combine(notices, "THIRD_PARTY_NOTICES.md")));
            Assert.True(File.Exists(Path.Combine(notices, "notices", "OCG-EDO-KCG.txt")));
            Assert.Contains("Godot Engine contributors", File.ReadAllText(Path.Combine(notices, "notices", "Godot.txt")));
            Assert.Contains("License: Expat", File.ReadAllText(Path.Combine(notices, "notices", "Godot-Third-Party.txt")));
            Assert.True(File.Exists(Path.Combine(outDir, "README_PLAYER.txt")));

            // 版权与编辑器缓存文件必须被彻底拦截
            Assert.False(File.Exists(Path.Combine(outDir, "content", "cards.cdb")));
            Assert.False(File.Exists(Path.Combine(outDir, "content", "illegal.ypk")));
            Assert.False(Directory.Exists(Path.Combine(outDir, "content", "pics")));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
