using System.Text;

namespace EgoPro.Backend;

/// <summary>
/// 首次/启动期开放目录与中文使用文档初始化报告。
/// </summary>
public sealed record WorkspaceBootstrapReport(
    string GameRoot,
    int CreatedDirectoriesCount,
    int CreatedGuidesCount,
    IReadOnlyList<string> CreatedDirectories,
    IReadOnlyList<string> CreatedGuides);

/// <summary>
/// 游戏初次启动开放目录与使用文档自动初始化服务（纯 C# 零 Godot 依赖、幂等、绝不覆盖用户已编辑文件、零科乐美版权素材）：
/// 在玩家第一次打开 EgoPro 时自动建好 <c>external_data/</c>（含 <c>expansions/</c>、<c>pics/</c>、<c>script/</c>、<c>deck/</c>、<c>skins/</c>、<c>sound/</c>、<c>spine/</c>）、
/// <c>decks/</c>、<c>avatars/</c>、<c>scripts/</c>、<c>data/voxels/</c>、<c>localization/</c>、<c>package/</c>、<c>mods/</c>、<c>saves/</c>，
/// 并生成清晰易懂的中文目录与 BYOD 多来源外挂使用指南。
/// </summary>
public static class WorkspaceBootstrapService
{
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static WorkspaceBootstrapReport EnsureInitialLayoutAndGuides(EgoProWorkspaceLocator workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        var createdDirs = new List<string>();
        var createdGuides = new List<string>();

        void EnsureDir(string dirPath)
        {
            if (string.IsNullOrWhiteSpace(dirPath))
                return;
            try
            {
                if (!Directory.Exists(dirPath))
                {
                    Directory.CreateDirectory(dirPath);
                    createdDirs.Add(Path.GetFullPath(dirPath));
                }
            }
            catch
            {
                // 只读根目录静默跳过（Fail-Soft，绝不阻断启动）
            }
        }

        void EnsureGuide(string filePath, string content)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;
            try
            {
                string? parent = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                {
                    Directory.CreateDirectory(parent);
                    createdDirs.Add(Path.GetFullPath(parent));
                }
                if (!File.Exists(filePath))
                {
                    File.WriteAllText(filePath, content, s_utf8NoBom);
                    createdGuides.Add(Path.GetFullPath(filePath));
                }
            }
            catch
            {
            }
        }

        string root = workspace.GameRoot;
        string extRoot = workspace.ExternalDataRoot;
        string avatarsRoot = Path.Combine(root, "avatars");
        string voxelsRoot = Path.Combine(workspace.DataRoot, "voxels");
        string blueprintsRoot = Path.Combine(voxelsRoot, "blueprints");

        // 1. 创建核心开放目录骨架（BYOD 外部素材 + 存档 + 本地卡组 + 头像 + 剧本/数据/体素蓝图/本地化/资源包/模组）
        string[] directories =
        [
            root,
            extRoot,
            Path.Combine(extRoot, "expansions"),
            Path.Combine(extRoot, "pics"),
            Path.Combine(extRoot, "pics", "field"),
            Path.Combine(extRoot, "script"),
            Path.Combine(extRoot, "deck"),
            Path.Combine(extRoot, "skins"),
            Path.Combine(extRoot, "sound"),
            Path.Combine(extRoot, "spine"),
            workspace.DecksRoot,
            avatarsRoot,
            workspace.SavesRoot,
            workspace.ScriptsRoot,
            workspace.DataRoot,
            voxelsRoot,
            blueprintsRoot,
            workspace.LocalizationRoot,
            workspace.PackageRoot,
            workspace.ModsRoot,
        ];

        foreach (string dir in directories)
            EnsureDir(dir);

        // 2. 在各目录幂等写入中文使用文档（不覆盖用户已有文件；且不向 expansions/script/pics 内写文档以免干扰扫描）
        EnsureGuide(
            Path.Combine(extRoot, "README_BYOD外挂使用指南.md"),
            BuildByodGuideMarkdown());

        foreach (var (directory, file) in WorkspaceTemplates.Guides(workspace, avatarsRoot))
            EnsureGuide(Path.Combine(directory, file), WorkspaceTemplates.Read(file));

        bool isSourceCodeRepoRoot = workspace.ResolutionSource is "godot_project" &&
                                    File.Exists(Path.Combine(root, "EgoPro.csproj"));
        if (!isSourceCodeRepoRoot)
        {
            EnsureGuide(
                Path.Combine(root, "README_使用说明.md"),
                BuildRootQuickStartMarkdown());
        }

        return new WorkspaceBootstrapReport(
            GameRoot: root,
            CreatedDirectoriesCount: createdDirs.Count,
            CreatedGuidesCount: createdGuides.Count,
            CreatedDirectories: createdDirs,
            CreatedGuides: createdGuides);
    }

    private static string BuildByodGuideMarkdown() =>
        "# EgoPro BYOD 外部卡牌素材外挂使用指南（支持多来源叠加）\r\n\r\n" +
        "> EgoPro 源码遵循 AGPL-3.0-or-later。请使用有权加载的外部数据，分发前单独核对授权。\r\n\r\n" +
        "## 一、推荐方式：在游戏内添加多个外挂来源（无需拷贝大文件）\r\n\r\n" +
        "打开游戏 → 进入 **「设置 → 素材与系统」** → **「BYOD 多来源外部素材」**：\r\n\r\n" +
        "1. **添加多个来源文件夹（`+ 添加来源文件夹...`）**：\r\n" +
        "   - 可同时挂载多个本机客户端或素材目录，例如：\r\n" +
        "     - 来源 1：`C:\\Game\\MDPro3`（主卡库 + 高清卡图 + 音效 + 皮肤）\r\n" +
        "     - 来源 2：`D:\\MyDiyCards`（个人 DIY 卡包 / 额外卡图 / 自制卡组）\r\n" +
        "     - 来源 3：`D:\\ExtraVoiceAndSkins`（自定义卡背 / 桌布 / Spine 立绘）\r\n" +
        "   - 所有文件夹均**只读挂载，绝不修改你的原目录**。\r\n" +
        "2. **添加独立扩展包 / 卡库文件（`+ 添加 .ypk/.zip/.cdb...`）**：\r\n" +
        "   - 可直接外链任意位置的新卡补丁 `.ypk`、卡图包 `pics.zip`、脚本包 `script.zip` 或独立 `.cdb` 数据库，无需手动解压。\r\n" +
        "3. **优先级与启停控制**：\r\n" +
        "   - 列表支持随时 **启用/停用**、**上移 ↑ / 下移 ↓** 调整叠加优先级、或 **移除** 单个来源。\r\n" +
        "   - 排在列表**越靠前**的来源，在同名卡图、卡背、场地皮肤、音效冲突时**优先级越高**；各来源的 `.cdb` 卡库、Lua 脚本与 `.ydk` 卡组会自动融合。\r\n\r\n" +
        "## 二、便携方式：直接放入本 `external_data/` 目录\r\n\r\n" +
        "若希望把素材随游戏文件夹一起携带（绿包便携模式），可直接将文件放入已自动建好的子目录中：\r\n\r\n" +
        "| 子目录 / 文件 | 放置内容说明 |\r\n" +
        "| :--- | :--- |\r\n" +
        "| `external_data/cards.cdb` | 主卡片 SQLite 数据库（只读） |\r\n" +
        "| `external_data/expansions/` | 扩展 `.ypk` / `.zip` 卡包、DIY `.cdb`、新卡先行包 |\r\n" +
        "| `external_data/pics/` | 卡图文件（`<卡号>.jpg` / `.png` / `.webp`）或 `pics.zip` |\r\n" +
        "| `external_data/pics/field/` | 场地魔法专属 3D 棋盘背景图（`<卡号>.jpg` / `.png`） |\r\n" +
        "| `external_data/script/` | 散装 Lua 卡片效果脚本（`c<卡号>.lua`） |\r\n" +
        "| `external_data/deck/` | 外挂 `.ydk` 卡组文件 |\r\n" +
        "| `external_data/skins/` | 自定义卡背 `cover.png`、桌布 `mat.png` 或 `duel_skin.json` |\r\n" +
        "| `external_data/sound/` | 决斗音效（`.wav` / `.ogg`）与 `BGM/` 背景音乐 |\r\n" +
        "| `external_data/spine/` | 自定义 Spine 2D 召唤过场与立绘资源 |\r\n\r\n" +
        "放置完成后，在游戏「设置 → 素材与系统」点击 **「重新扫描」** 即可即时生效。\r\n";

    private static string BuildRootQuickStartMarkdown() =>
        "# EgoPro 快速开始与开放目录总览\r\n\r\n" +
        "欢迎使用 **EgoPro**！首次启动已自动为你创建全部标准开放目录：\r\n\r\n" +
        "| 目录 | 用途 | 详细说明 |\r\n" +
        "| :--- | :--- | :--- |\r\n" +
        "| `external_data/` | BYOD 便携外部卡库 / 卡图 / 扩展包 / 皮肤 / 音效 / Spine | 见 `external_data/README_BYOD外挂使用指南.md` |\r\n" +
        "| `decks/` | 决斗者在卡组编辑器保存的本地 `.ydk` 卡组 | 见 `decks/README_卡组目录说明.txt` |\r\n" +
        "| `avatars/` | 自定义决斗者头像（`player.png` 等） | 见 `avatars/README_头像使用说明.txt` |\r\n" +
        "| `scripts/` | 外部 EraScript 剧情与口上脚本（`.ers` / `.erk`，支持热重载） | 见 `scripts/README_SCRIPTS.txt` |\r\n" +
        "| `data/` | 角色 `.erc`、怪兽四性别覆写 `monster_genders.json`、开放世界 `voxels/*.vox` | 见 `data/README_DATA.txt` |\r\n" +
        "| `localization/` | 多语种本地化散文件与 `.zip` 语言包 | 见 `localization/README_LOCALIZATION.md` |\r\n" +
        "| `package/` | 可选外部 Godot `.pck` 资源包 | 见 `package/README_PACKAGE.txt` |\r\n" +
        "| `mods/` | 开放模组文件夹（`mods/<mod_id>/`） | 见 `mods/README_MODS.txt` |\r\n" +
        "| `saves/` | 便携本地设置（`launcher_settings.json`）与存档 | 自动维护 |\r\n\r\n" +
        "## 常用技巧\r\n\r\n" +
        "- **多来源外挂**：在 **「设置 → 素材与系统」** 中可同时添加多个客户端/素材目录、`.ypk`/`.zip` 扩展包与 `.cdb` 卡库，并自由调整覆盖优先级。\r\n" +
        "- **实验性功能（开发者模式）**：纯 C# `EgoOCG` 规则核心目前属于实验性功能，默认隐藏；如需体验或开发测试，请在 **「设置 → 素材与系统」** 开启 **「开发者模式」** 后再在「决斗规则」中切换。\r\n" +
        "- **热重载**：修改外部 `scripts/`、`data/`、`localization/` 或 `mods/` 文件后按 **`F5`** 即可即时热载。\r\n";
}
