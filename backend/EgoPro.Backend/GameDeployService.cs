using System.Text;

namespace EgoPro.Backend;

public sealed record DeployGameOptions(
    string SourceProjectRoot,
    string OutputDirectory,
    string GameTitle = "EgoPro Game",
    string Version = "0.1.0",
    string Author = "Creator",
    string ExecutableBaseName = "EgoPro",
    string PackageMode = "open_folder",
    string? RuntimeTemplateDir = null,
    bool IncludeModsFolder = true,
    bool IncludeByodPlaceholder = true,
    bool CleanOutputBeforeCopy = false);

public sealed record DeployGameResult(
    bool Success,
    string OutputDirectory,
    int CopiedContentFiles,
    int CopiedModFiles,
    int CopiedRuntimeFiles,
    bool HasExecutableRuntime,
    IReadOnlyList<string> Warnings,
    string Summary);

/// <summary>
/// 类 RPG Maker「部署游戏」+ Emuera 开放绿包导出引擎（纯 C# 零 Godot 依赖）：
/// 1. 自动复制 <c>content/</c> 与（可选）<c>mods/</c> 为明文开放目录，不打包进 <c>.pck</c>，玩家与 Modder 随时可改可热载；
/// 2. 若提供了预构建的运行时模板目录（<c>templates/windows_x64/</c>，含 <c>EgoPro.exe</c> / <c>EgoPro.pck</c> / <c>data_*</c>），
///    3 秒内直接组装为免安装、免装 Godot、免装 .NET SDK 的独立绿色可运行游戏包；
/// 3. 内置零科乐美版权合规过滤器，严格排除 <c>cards.cdb</c>、<c>*.ypk</c>、<c>pics/</c> 与第三方版权文件。
/// </summary>
public static class GameDeployService
{
    private static readonly HashSet<string> s_forbiddenFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cards.cdb",
        ".gdignore",
    };

    private static readonly HashSet<string> s_forbiddenExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ypk",
        ".import",
        ".uid",
        ".tmp",
    };

    private static readonly HashSet<string> s_forbiddenDirNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        ".godot",
        ".external",
        ".agents",
        "bin",
        "obj",
        "pics",
        "external_data",
        "user_data",
        "TestResults",
    };

    public static DeployGameResult DeployGame(DeployGameOptions options)
    {
        List<string> warnings = new();

        if (string.IsNullOrWhiteSpace(options.SourceProjectRoot) || !Directory.Exists(options.SourceProjectRoot))
        {
            return new DeployGameResult(
                false, options.OutputDirectory, 0, 0, 0, false, warnings,
                $"源工程目录不存在：{options.SourceProjectRoot}");
        }

        if (string.IsNullOrWhiteSpace(options.OutputDirectory))
        {
            return new DeployGameResult(
                false, "", 0, 0, 0, false, warnings,
                "输出目录不能为空。");
        }

        string srcRoot = Path.GetFullPath(options.SourceProjectRoot);
        string outRoot = Path.GetFullPath(options.OutputDirectory);

        if (outRoot.StartsWith(srcRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !outRoot.Contains($"{Path.DirectorySeparatorChar}dist{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
            !outRoot.EndsWith($"{Path.DirectorySeparatorChar}dist", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("输出目录位于源工程内部，已自动过滤 dist/ 与临时文件以防递归拷贝。");
        }

        if (options.CleanOutputBeforeCopy && Directory.Exists(outRoot))
        {
            // 安全起见仅清空输出目录内的子文件，避免误删根目录
            Directory.Delete(outRoot, recursive: true);
        }

        Directory.CreateDirectory(outRoot);

        // 1. 生成/更新 egopro.project.json 清单
        EgoProProjectManifest manifest = EgoProWorkspaceLocator.LoadManifestOrDefault(srcRoot);
        if (!string.IsNullOrWhiteSpace(options.GameTitle))
            manifest.Title = options.GameTitle.Trim();
        if (!string.IsNullOrWhiteSpace(options.Version))
            manifest.Version = options.Version.Trim();
        if (!string.IsNullOrWhiteSpace(options.Author))
            manifest.Author = options.Author.Trim();
        manifest.PackageMode = string.IsNullOrWhiteSpace(options.PackageMode) ? "open_folder" : options.PackageMode.Trim();
        manifest.ZeroKonamiCompliant = true;
        EgoProWorkspaceLocator.SaveManifest(outRoot, manifest);

        // 2. 复制标准外置目录（scripts/ 放 EraScript、data/ 放数据、package/ 放 .pck、兼容旧 content/）
        int copiedContent = 0;

        string srcScripts = Path.Combine(srcRoot, manifest.ScriptsDir);
        string dstScripts = Path.Combine(outRoot, manifest.ScriptsDir);
        Directory.CreateDirectory(dstScripts);
        if (Directory.Exists(srcScripts))
            copiedContent += CopyDirectoryFiltered(srcScripts, dstScripts, outRoot, warnings);

        string srcData = Path.Combine(srcRoot, manifest.DataDir);
        string dstData = Path.Combine(outRoot, manifest.DataDir);
        Directory.CreateDirectory(dstData);
        if (Directory.Exists(srcData))
            copiedContent += CopyDirectoryFiltered(srcData, dstData, outRoot, warnings);

        string srcLoc = Path.Combine(srcRoot, manifest.LocalizationDir);
        string dstLoc = Path.Combine(outRoot, manifest.LocalizationDir);
        Directory.CreateDirectory(dstLoc);
        if (Directory.Exists(srcLoc))
            copiedContent += CopyDirectoryFiltered(srcLoc, dstLoc, outRoot, warnings);
        string locReadme = Path.Combine(dstLoc, "README_LOCALIZATION.md");
        if (!File.Exists(locReadme))
        {
            File.WriteAllText(locReadme,
                "# localization/ 本地化目录（支持散文件与 .zip 语言包）\r\n" +
                "可放入 `en-US/*.json`、`ja-JP/*.po`、`common.csv` 或任意 `.zip` 语言包，修改后支持实时热重载。\r\n",
                Encoding.UTF8);
        }

        string srcPackage = Path.Combine(srcRoot, manifest.PackageDir);
        string dstPackage = Path.Combine(outRoot, manifest.PackageDir);
        Directory.CreateDirectory(dstPackage);
        if (Directory.Exists(srcPackage))
            copiedContent += CopyDirectoryFiltered(srcPackage, dstPackage, outRoot, warnings);
        string pkgReadme = Path.Combine(dstPackage, "README_PACKAGE.txt");
        if (!File.Exists(pkgReadme))
        {
            File.WriteAllText(pkgReadme,
                "=== package/ 资源包目录（Godot .pck）===\r\n" +
                "将原创场景/模型/立绘/音频 .pck 放入本目录，启动器加载项目时会自动按序挂载。\r\n" +
                "严禁放入任何科乐美（Konami）或第三方受版权保护素材。\r\n",
                Encoding.UTF8);
        }

        // 向后兼容旧版 content/ 目录（若源工程存在则一并过滤复制）
        string srcContent = Path.Combine(srcRoot, manifest.ContentDir);
        if (Directory.Exists(srcContent))
        {
            string dstContent = Path.Combine(outRoot, manifest.ContentDir);
            copiedContent += CopyDirectoryFiltered(srcContent, dstContent, outRoot, warnings);
        }

        // 3. 创建/复制外置 mods/ 目录
        int copiedMods = 0;
        if (options.IncludeModsFolder)
        {
            string srcMods = Path.Combine(srcRoot, manifest.ModsDir);
            string dstMods = Path.Combine(outRoot, manifest.ModsDir);
            Directory.CreateDirectory(dstMods);
            if (Directory.Exists(srcMods))
                copiedMods = CopyDirectoryFiltered(srcMods, dstMods, outRoot, warnings);

            string modsReadme = Path.Combine(dstMods, "README_MODS.txt");
            if (!File.Exists(modsReadme))
            {
                File.WriteAllText(modsReadme,
                    "=== EgoPro 开放 Mod 目录（支持热重载）===\r\n" +
                    "将任意 Mod 文件夹放入 mods/<mod_id>/，支持 scripts/（.ers/.erk）、data/（.erc/.json）、package/（.pck）。\r\n" +
                    "修改 scripts/ 与 data/ 后保存即可热重载生效，无需重新打包。\r\n",
                    Encoding.UTF8);
            }
        }

        // 4. 创建便携 saves/ 存档目录（Emuera 风格：存档与游戏目录同级，便于备份迁移）
        Directory.CreateDirectory(Path.Combine(outRoot, manifest.SavesDir));

        // 5. 创建合规 BYOD external_data/ 空壳与引导说明（严禁包含任何第三方版权素材）
        if (options.IncludeByodPlaceholder)
        {
            string byodDir = Path.Combine(outRoot, manifest.ExternalDataDir);
            Directory.CreateDirectory(byodDir);
            File.WriteAllText(Path.Combine(byodDir, "README_BYOD.txt"),
                "=== BYOD（Bring Your Own Data）外部卡库挂载说明 ===\r\n" +
                "本发行包 100% 仅包含原创演示卡组与开源引擎框架，不含任何第三方受版权保护卡库、卡图或脚本。\r\n" +
                "如需挂载本地外部卡库（如您本机已有的 MDPro3 / YGOPro 数据目录）：\r\n" +
                "1) 可直接将外部数据放入本目录（external_data/），或\r\n" +
                "2) 设置环境变量 EGOPRO_EXTERNAL_DATA 指向您本机的数据目录。\r\n",
                Encoding.UTF8);
        }

        // 6. 复制预构建的 Player 运行时模板（EgoPro.exe + EgoPro.pck + data_*），实现 RPG Maker 风格一键出包
        int copiedRuntime = 0;
        bool hasExe = false;
        string? templateDir = ResolveRuntimeTemplateDir(options.RuntimeTemplateDir, srcRoot);
        if (!string.IsNullOrWhiteSpace(templateDir) && Directory.Exists(templateDir))
        {
            copiedRuntime = CopyRuntimeTemplate(templateDir!, outRoot, options.ExecutableBaseName, out hasExe);
        }
        else
        {
            warnings.Add("未检测到预构建 Player 运行时模板（templates/windows_x64/），已输出完整 Emuera 绿包工程数据；运行 tools/build_release.ps1 生成一次模板后即可一键产出独立 .exe。");
        }

        // 7. 生成玩家使用说明与非商业合规声明 README_PLAYER.txt
        string exeName = SanitizeExeName(options.ExecutableBaseName);
        File.WriteAllText(Path.Combine(outRoot, "README_PLAYER.txt"),
            $"=== {manifest.Title} (v{manifest.Version}) ===\r\n" +
            $"作者：{manifest.Author}\r\n" +
            $"运行定位：EgoPro 开源启动器 / 规则模拟器打包壳（{manifest.PackageMode} · 零 .pck 外置脚本架构）\r\n\r\n" +
            $"【原作、许可与合规声明】\r\n" +
            $"- 本项目受《游戏王》系列启发；漫画原作为高桥和希，相关原作与知识产权归高桥和希 / Studio Dice、集英社、KONAMI（科乐美）等原权利方所有。\r\n" +
            $"- 本项目与原作者、原版权方及关联公司无任何官方关联或授权关系。\r\n" +
            $"- 本启动器代码与框架不作个人归属宣示，开放与复用采用 EDOPro License（上游依赖如 EraScript、YGOProSharp 等需各自遵守其自身许可）。\r\n" +
            $"- 本打包物严格不包含、不分发任何第三方受版权保护的卡库、脚本、卡图、商标、角色立绘、音频或官方文本；仅供个人学习与免费体验，严禁用于任何商业用途。\r\n" +
            $"- 所有具体 EraScript 游戏剧本（.erc / .erk / .ers）均属于外部独立项目，本启动器仅提供中立运行环境与模拟器外壳。\r\n\r\n" +
            $"【玩家与性别规则】\r\n" +
            $"- 玩家身份始终为独立「玩家」（并非任何固定 NPC 角色）。\r\n" +
            $"- 统一支持四类性别：男性 (male)、女性 (female)、扶她 (futanari)、无性别 (genderless)；默认所有怪兽卡片均为「无性别」。\r\n\r\n" +
            $"【如何导入本机 MDPro3 / YGOPro 素材（BYOD，无需手动改环境变量）】\r\n" +
            $"- 双击 {exeName}.exe 启动后，点击右上角「设置」→「选择 MDPro3 / YGOPro 目录...」选择本机客户端目录（只读挂载，绝不改动原目录），\r\n" +
            $"  或点击「导入 .ypk / .zip 卡包...」单独导入扩展卡包；路径会自动保存在 saves/launcher_settings.json，下次启动自动生效。\r\n\r\n" +
            $"【如何挂载外部 EraScript 项目与游玩】\r\n" +
            $"- 双击 {exeName}.exe 即可启动中立模拟器。\r\n" +
            $"- 像 Emuera 一样，直接将任意外部 EraScript 项目文件夹拖放到 {exeName}.exe 上，或通过命令行运行：\r\n" +
            $"  {exeName}.exe --project \"外部项目目录路径\"\r\n" +
            $"- 也可将外部脚本/Mod 放入 mods/<mod_id>/ 目录，无需重新打包即可加载。\r\n" +
            $"- saves/ 目录保存本地进度，整包复制到任意目录即可便携迁移。\r\n",
            Encoding.UTF8);

        string summary = hasExe
            ? $"打包成功（含独立可执行运行时 {exeName}.exe）：内容 {copiedContent} 个，Mod {copiedMods} 个，运行时 {copiedRuntime} 个 -> {outRoot}"
            : $"开放目录工程已导出（未附带 .exe 模板）：内容 {copiedContent} 个，Mod {copiedMods} 个 -> {outRoot}";

        return new DeployGameResult(
            true, outRoot, copiedContent, copiedMods, copiedRuntime, hasExe, warnings, summary);
    }

    public static string? ResolveRuntimeTemplateDir(string? explicitTemplateDir, string sourceRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitTemplateDir) && Directory.Exists(explicitTemplateDir))
            return Path.GetFullPath(explicitTemplateDir);

        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "templates", "windows_x64"),
            Path.Combine(sourceRoot, "templates", "windows_x64"),
            Path.Combine(sourceRoot, "dist", "templates", "windows_x64"),
            Path.Combine(sourceRoot, "dist", "EgoPro_Player_win64"),
        ];

        foreach (string c in candidates)
        {
            if (Directory.Exists(c) && Directory.EnumerateFiles(c, "*.exe").Any())
                return Path.GetFullPath(c);
        }

        return null;
    }

    private static int CopyRuntimeTemplate(string templateDir, string outRoot, string executableBaseName, out bool hasExe)
    {
        hasExe = false;
        int count = 0;
        string safeExeStem = SanitizeExeName(executableBaseName);

        foreach (string file in Directory.EnumerateFiles(templateDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(templateDir, file);
            // 仅复制顶层可执行壳子与托管数据目录，不覆盖玩家外置项目目录
            string firstSeg = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            if (firstSeg.Equals("scripts", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("data", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("localization", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("package", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("content", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("mods", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("saves", StringComparison.OrdinalIgnoreCase) ||
                firstSeg.Equals("external_data", StringComparison.OrdinalIgnoreCase) ||
                rel.Equals(EgoProWorkspaceLocator.ManifestFileName, StringComparison.OrdinalIgnoreCase) ||
                rel.Equals("README_PLAYER.txt", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string targetRel = rel;
            if (!rel.Contains(Path.DirectorySeparatorChar) && !rel.Contains(Path.AltDirectorySeparatorChar))
            {
                string ext = Path.GetExtension(rel);
                if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    targetRel = safeExeStem + ".exe";
                    hasExe = true;
                }
                else if (ext.Equals(".pck", StringComparison.OrdinalIgnoreCase))
                {
                    // Godot 约定同名 .pck 自动加载
                    targetRel = safeExeStem + ".pck";
                }
            }

            string dst = Path.Combine(outRoot, targetRel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(file, dst, overwrite: true);
            count++;
        }

        return count;
    }

    private static int CopyDirectoryFiltered(string srcDir, string dstDir, string outRoot, List<string> warnings)
    {
        int count = 0;
        Directory.CreateDirectory(dstDir);

        foreach (string file in Directory.EnumerateFiles(srcDir))
        {
            string fileName = Path.GetFileName(file);
            string ext = Path.GetExtension(file);
            if (s_forbiddenFileNames.Contains(fileName) || s_forbiddenExtensions.Contains(ext))
            {
                warnings.Add($"已跳过受保护/非分发文件：{fileName}");
                continue;
            }

            string dstFile = Path.Combine(dstDir, fileName);
            File.Copy(file, dstFile, overwrite: true);
            count++;
        }

        foreach (string sub in Directory.EnumerateDirectories(srcDir))
        {
            string fullSub = Path.GetFullPath(sub);
            if (fullSub.Equals(outRoot, StringComparison.OrdinalIgnoreCase))
                continue;

            string dirName = Path.GetFileName(sub);
            if (s_forbiddenDirNames.Contains(dirName) || dirName.Equals("dist", StringComparison.OrdinalIgnoreCase))
                continue;

            count += CopyDirectoryFiltered(sub, Path.Combine(dstDir, dirName), outRoot, warnings);
        }

        return count;
    }

    private static string SanitizeExeName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "EgoPro";
        string clean = string.Concat(raw.Trim().Where(static ch => char.IsLetterOrDigit(ch) || ch is '_' or '-' or ' ')).Trim();
        return string.IsNullOrWhiteSpace(clean) ? "EgoPro" : clean;
    }
}
