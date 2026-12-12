namespace EgoPro.Backend;

public static partial class OpenSourceCreditsCatalog
{
    public static IReadOnlyList<OpenSourceLicenseEntry> Licenses { get; } =
    [
        // =====================================================================
        // 1. 引擎、物理与插件 (Engine, Rendering, Physics & Godot Addons)
        // =====================================================================
        new(
            Id: "lic_godot",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Godot Engine (.NET Edition)",
            VersionOrScope: "v4.7.2-stable",
            CopyrightHolder: "Copyright (c) 2014-present Godot Engine contributors; Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/godotengine/godot",
            UsageInEgoPro: "跨平台 2D 和 3D 视图与渲染宿主、场景树调度、音频混音、输入采集与桌面/移动端导出管线。",
            FullLicenseText: DistributionNotices.Read("notices/Godot.txt")),

        ..FontAndSkinNotices(),

        new(
            Id: "lic_jolt",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Jolt Physics (via Godot 4.7 3D)",
            VersionOrScope: "Godot 4.7 Built-in 3D Physics",
            CopyrightHolder: "Copyright (c) 2021 Jorrit Rouwe",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/jrouwe/JoltPhysics",
            UsageInEgoPro: "3D 决斗盘区域碰撞体检测、鼠标射线拾取与箱庭空间物理查询后端。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2021 Jorrit Rouwe")),

        new(
            Id: "lic_freetype_harfbuzz",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "FreeType & HarfBuzz (via Godot TextServer)",
            VersionOrScope: "Godot 4.7 TextServerAdvanced",
            CopyrightHolder: "Copyright (c) 1996-2025 David Turner, Robert Wilhelm, Werner Lemberg; Copyright (c) 2010-2025 Behdad Esfahbod & HarfBuzz contributors",
            SpdxIdentifier: "FTL AND MIT",
            UpstreamUrl: "https://freetype.org / https://harfbuzz.github.io",
            UsageInEgoPro: "中日英韩多语种高DPI矢量字体光栅化、字距微调与复杂文本塑形渲染。",
            FullLicenseText: FreeTypeAndHarfBuzzNotice),

        new(
            Id: "lic_phantom_camera",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Phantom Camera (Godot Addon)",
            VersionOrScope: "addons/phantom_camera",
            CopyrightHolder: "Copyright (c) 2022 Marcus Skov",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/ramokz/phantom-camera",
            UsageInEgoPro: "3D 决斗场俯视机位、召唤特写推镜与阻尼平滑过渡运镜插件。",
            FullLicenseText: DistributionNotices.Read("notices/PhantomCamera.txt")),

        new(
            Id: "lic_lucide",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Lucide Icons (SVG 矢量图标集)",
            VersionOrScope: "assets/icons/lucide/*.svg",
            CopyrightHolder: "Copyright (c) Lucide Contributors (ISC); portions from Feather by Cole Bemis (MIT)",
            SpdxIdentifier: "ISC",
            UpstreamUrl: "https://github.com/lucide-icons/lucide",
            UsageInEgoPro: "替代全界面散乱的 Unicode/Emoji 符号，统一渲染导航返回/关闭、决斗 HUD 圆钮、攻防星级盾牌、设置与角色编辑器矢量 SVG 图标。",
            FullLicenseText: DistributionNotices.Read("notices/Lucide.txt")),

        new(
            Id: "lic_iconify",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Iconify (开源图标聚合与 SVG 工具链)",
            VersionOrScope: "https://iconify.design/ (SVG 素材来源与统一格式规范)",
            CopyrightHolder: "Copyright (c) 2020-present Vjacheslav Trushkin and Iconify Contributors",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://iconify.design / https://github.com/iconify/iconify",
            UsageInEgoPro: "提供统一的 24×24 开源矢量图标检索与标准 SVG 导出格式；EgoPro 仅离线收录宽松协议（ISC）的 Lucide 图标集并随包保留原始协议文件。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2020-present Vjacheslav Trushkin and Iconify Contributors")),

        // =====================================================================
        // 2. 同源核心引擎栈 (Core Sibling & Upstream Engines)
        new("lic_egopro", "core", "核心组件", "EgoPro / EgoAlterSphere", "启动器与规则模拟器",
            "EgoPro contributors", ProjectLicense.Id, ProjectLicense.Source, ProjectLicense.Terms,
            DistributionNotices.Read("LICENSE") + "\n" + DistributionNotices.Read("COPYING")),
        new("lic_egogui", "core", "核心组件", "EgoGui", "Core / Markup / Widgets / Generator",
            "EgoGui contributors", ProjectLicense.Id, ProjectLicense.Source + "/tree/main/egogui",
            "本仓库的界面库。Spine Runtimes 另有授权条款。", DistributionNotices.Read("LICENSE")),
        new("lic_spine", "engine", "引擎、物理与插件", "Spine Runtimes", "4.2 / 4.3",
            "Esoteric Software LLC", "LicenseRef-Spine-Runtimes", "https://esotericsoftware.com/spine-editor-license",
            "Spine 适配器使用的运行时，分发前需单独核对条款。", DistributionNotices.Read("notices/Spine-Runtimes.txt")),
        new("lic_ygoprosharp", "core", "核心组件", "YGOProSharp", "决斗服务器与规则接口",
            "ZerxZ and contributors", ProjectLicense.Id, "https://github.com/ZerxZ/YGOProSharp",
            "对局、协议、WindBot、EgoOCG 及原生核心适配。", DistributionNotices.Read("notices/YGOProSharp.txt")),
        new(
            Id: "lic_erascript",
            CategoryKey: "core",
            CategoryLabel: "同源核心引擎栈",
            Name: "EraScript",
            VersionOrScope: "v1.0.0 (EraScript / EraScript.Runtime / EraScript.Generators)",
            CopyrightHolder: "Copyright (c) 2026 EraScript Contributors",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/ZerxZ/EraScript",
            UsageInEgoPro: "静态类型剧本与配置语言（.ers/.erc/.erk）编译器、零反射 Roslyn 宿主源生成器、虚拟文件系统、热重载与多语种本地化引擎。",
            FullLicenseText: DistributionNotices.Read("notices/EraScript.txt")),

        // =====================================================================
        // 3. 规则内核、AI 与脚本虚拟机 (OCG Core, AI & Script VMs)
        // =====================================================================
        new(
            Id: "lic_ygopro_core",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "ygopro-core (ocgcore)",
            VersionOrScope: "Native C++ OCG Rule Engine",
            CopyrightHolder: "Copyright (c) 2015 Fluorohydride",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/Fluorohydride/ygopro-core",
            UsageInEgoPro: "默认使用的传统原生决斗核心。",
            FullLicenseText: DistributionNotices.Read("notices/OCG-Classic.txt")),

        new(
            Id: "lic_lua",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "Lua Programming Language",
            VersionOrScope: "v5.4.8 (Embedded in ocgcore)",
            CopyrightHolder: "Copyright (c) 1994-2025 Lua.org, PUC-Rio",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://www.lua.org/license.html",
            UsageInEgoPro: "嵌入原生 ocgcore 动态库中的标准 Lua 5.4 脚本解释器，负责执行卡片效果脚本。",
            FullLicenseText: BuildMitLicense("Copyright (c) 1994-2025 Lua.org, PUC-Rio")),

        new(
            Id: "lic_luacsharp",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "Lua-CSharp (LuaCSharp)",
            VersionOrScope: "v0.5.8",
            CopyrightHolder: "Copyright (c) 2024 nuskey8",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/nuskey8/Lua-CSharp",
            UsageInEgoPro: "纯 C# 托管 Lua 虚拟机，驱动 EraScript 零内置库安全沙箱与指令配额（EraSandboxLimits）执行。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2024 nuskey8")),

        new(
            Id: "lic_windbot",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "WindBot",
            VersionOrScope: "YGOProSharp.WindBot Adaptation",
            CopyrightHolder: "Copyright (c) 2015-2017 IceYGO and WindBot contributors",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/IceYGO/windbot",
            UsageInEgoPro: "离线单人 AI 对手与 2v2 Tag Force 友方 AI 搭档出牌评估与连锁响应引擎。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2015-2017 IceYGO")),

        new(
            Id: "lic_pidgin",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "Pidgin Parser Combinators",
            VersionOrScope: "v3.5.1",
            CopyrightHolder: "Copyright (c) 2017 Benjamin Hodgson",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/benjamin-hodgson/Pidgin",
            UsageInEgoPro: "EraScript 编译器词法与语法前端使用的高性能 C# 解析器组合子库。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2017 Benjamin Hodgson")),

        new("lic_edopro_core_notice", "vm", "规则内核、AI 与虚拟机", "EDO OCG", "ocgcore_edo",
            "Edoardo Lolletti and contributors", ProjectLicense.Id, "https://github.com/edo9300/ygopro-core",
            "通过 YGOProSharp.NativeApi.Edo 创建独立原生会话。", DistributionNotices.Read("notices/OCG-EDO-KCG.txt")),
        new("lic_kcg_core", "vm", "规则内核、AI 与虚拟机", "KCG OCG", "ocgcore_kcg",
            "Edoardo Lolletti, knight00 and contributors", ProjectLicense.Id, "https://github.com/knight00/ocgcore-KCG",
            "通过 YGOProSharp.NativeApi.Kcg 创建独立原生会话。", DistributionNotices.Read("notices/OCG-EDO-KCG.txt")),
        // =====================================================================
        // 4. .NET 运行时、数据与工具链 (.NET Runtime, SQLite, Compression & Tests)
        // =====================================================================
        new(
            Id: "lic_dotnet_runtime",
            CategoryKey: "dotnet",
            CategoryLabel: ".NET、数据与工具链",
            Name: ".NET 10 Runtime, BCL & Microsoft.Data.Sqlite / Extensions",
            VersionOrScope: ".NET 10.0 / Microsoft.Data.Sqlite / Microsoft.Extensions.Logging.Abstractions",
            CopyrightHolder: "Copyright (c) .NET Foundation and Contributors",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/dotnet/runtime",
            UsageInEgoPro: "C# 14 核心基础类库、异步并发调度、跨平台 P/Invoke 封送与只读 .cdb 卡片数据库 ADO.NET 提供程序。",
            FullLicenseText: BuildMitLicense("Copyright (c) .NET Foundation and Contributors")),

        new(
            Id: "lic_roslyn",
            CategoryKey: "dotnet",
            CategoryLabel: ".NET、数据与工具链",
            Name: "Microsoft.CodeAnalysis (Roslyn)",
            VersionOrScope: "v4.12.0 (Compile-Time Source Generators)",
            CopyrightHolder: "Copyright (c) .NET Foundation and Contributors",
            SpdxIdentifier: "MIT",
            UpstreamUrl: "https://github.com/dotnet/roslyn",
            UsageInEgoPro: "编译期增量源生成器基础设施，驱动 Godot.NET.Sdk、EraScript.Generators、YGOProSharp.Generators 与 EgoGui.Generator。",
            FullLicenseText: BuildMitLicense("Copyright (c) .NET Foundation and Contributors")),

        new(
            Id: "lic_sqlite_pcl",
            CategoryKey: "dotnet",
            CategoryLabel: ".NET、数据与工具链",
            Name: "SQLite & SQLitePCLRaw (e_sqlite3)",
            VersionOrScope: "SQLite 3 / SQLitePCLRaw v3.0.5",
            CopyrightHolder: "D. Richard Hipp & SQLite authors (Public Domain); Copyright (c) Eric Sink and contributors",
            SpdxIdentifier: "blessing AND Apache-2.0",
            UpstreamUrl: "https://www.sqlite.org / https://github.com/ericsink/SQLitePCL.raw",
            UsageInEgoPro: "底层原生嵌入式 SQLite 数据库引擎及其跨平台 .NET 原生绑定层，支持高速只读检索卡片属性与文本。",
            FullLicenseText: BuildSqliteAndPclRawLicenseText()),

        new(
            Id: "lic_lzma_sdk",
            CategoryKey: "dotnet",
            CategoryLabel: ".NET、数据与工具链",
            Name: "LZMA SDK (SevenZip)",
            VersionOrScope: "v19.0.0",
            CopyrightHolder: "Igor Pavlov (Public Domain)",
            SpdxIdentifier: "LZMA-SDK-9.22 (Public Domain)",
            UpstreamUrl: "https://www.7-zip.org/sdk.html",
            UsageInEgoPro: "YGOProSharp.Server 对局回放录像（.yrp）二进制流的 LZMA 压缩与解压支持。",
            FullLicenseText: LzmaPublicDomainText),

        new(
            Id: "lic_xunit_gdunit4",
            CategoryKey: "dotnet",
            CategoryLabel: ".NET、数据与工具链",
            Name: "xUnit.net & gdUnit4 (开发期自动化测试框架)",
            VersionOrScope: "xUnit 2.9.3 / gdUnit4 (addons/gdUnit4)",
            CopyrightHolder: "Copyright (c) .NET Foundation and Contributors (xUnit); Copyright (c) 2023 Mike Schulze (gdUnit4)",
            SpdxIdentifier: "Apache-2.0 AND MIT",
            UpstreamUrl: "https://github.com/xunit/xunit / https://github.com/MikeSchulze/gdUnit4",
            UsageInEgoPro: "仅用于开发与持续验证阶段的纯 C# 后端无头单元测试（xUnit）及 Godot 场景测试（gdUnit4）。",
            FullLicenseText:
                Apache2StandardNotice("Copyright (c) .NET Foundation and Contributors (xUnit.net)") +
                "\n\n------------------------------------------------------------------------\n" +
                "gdUnit4 License:\n\n" +
                BuildMitLicense("Copyright (c) 2023 Mike Schulze"),
            IsBundledRuntime: false),
    ];
}
