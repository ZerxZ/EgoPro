namespace EgoPro.Backend;

/// <summary>
/// EgoPro 开源软件许可证、参考与致敬项目名录及特别致谢词真源目录（纯 C# 无头模型，零 Godot 耦合）。
/// </summary>
public static class OpenSourceCreditsCatalog
{
    public sealed record GratitudeParagraph(
        string Badge,
        string Heading,
        string Body);

    public sealed record GratitudeBanner(
        string Title,
        string Subtitle,
        IReadOnlyList<GratitudeParagraph> Paragraphs,
        string ComplianceTitle,
        string ComplianceBody);

    public sealed record CategoryFilter(
        string Key,
        string Label);

    public sealed record ReferenceProjectEntry(
        string Id,
        string GroupKey,
        string GroupLabel,
        string Name,
        string AuthorsOrCommunity,
        string RoleTag,
        string TributeAndInspiration,
        string UpstreamUrl);

    public sealed record OpenSourceLicenseEntry(
        string Id,
        string CategoryKey,
        string CategoryLabel,
        string Name,
        string VersionOrScope,
        string CopyrightHolder,
        string SpdxIdentifier,
        string UpstreamUrl,
        string UsageInEgoPro,
        string FullLicenseText,
        bool IsBundledRuntime = true);

    public sealed record AboutAttributionItem(
        string Badge,
        string Heading,
        string Body);

    public sealed record AboutAttributionBanner(
        string Title,
        string Subtitle,
        string Summary,
        IReadOnlyList<AboutAttributionItem> Items,
        string PlainTextNotice);

    public static AboutAttributionBanner About { get; } = new(
        Title: "关于 EgoPro / EgoAlterSphere · 原作标注与许可声明",
        Subtitle: "纯 2D 视图规则模拟器 · 外部 EraScript 项目启动器 · EDOPro License",
        Summary:
            "EgoPro（世界观代号 EgoAlterSphere / 自我异界箱庭）基于 Godot 4.7.2 (.NET) + 2D/EgoGui 视图 + 纯 C# 14 / .NET 10 后端构建，" +
            "定位为中立规则模拟器、外部 EraScript（.ers / .erc / .erk）项目启动器与开放绿包打包外壳。",
        Items:
        [
            new(
                Badge: "原作归属",
                Heading: "《游戏王》系列灵感来源与原作权利归属",
                Body:
                    "本项目的卡牌决斗规则与玩法体验受《游戏王》系列启发。漫画原作为高桥和希，" +
                    "相关原作、商标与知识产权归高桥和希 / Studio Dice、集英社、KONAMI（科乐美）等原权利方所有。"),
            new(
                Badge: "非官方声明",
                Heading: "无官方关联与授权",
                Body:
                    "本项目为独立学习与技术研究工程，与原作者、原版权方及关联公司无任何官方关联、背书或授权关系。"),
            new(
                Badge: "开放许可",
                Heading: "EDOPro License（不作个人排他归属宣示）",
                Body:
                    "本项目不作个人排他性归属宣示；代码与框架的开放与复用采用 EDOPro License。" +
                    "上游依赖仓库与第三方组件（如 EraScript [MIT]、YGOProSharp [AGPL-3.0-or-later]、Godot Engine [MIT] 等）各自遵循其自身许可协议。"),
            new(
                Badge: "素材与非商用",
                Heading: "零第三方版权素材 · 仅供学习与免费体验",
                Body:
                    "本仓库及任何打包发行物不包含、不分发任何第三方受版权保护的卡图、音频、立绘或官方文本，" +
                    "外部数据均由用户通过 BYOD 只读目录或独立外置项目自行挂载；仅供个人学习与免费体验，严禁用于任何商业用途。"),
        ],
        PlainTextNotice:
            "EgoPro / EgoAlterSphere — 关于、原作标注与许可声明\n" +
            "------------------------------------------------------------\n" +
            "1. 原作归属：本项目灵感源自《游戏王》系列，漫画原作为高桥和希，相关原作与知识产权归高桥和希 / Studio Dice、集英社、KONAMI（科乐美）等原权利方所有。\n" +
            "2. 非官方声明：本项目与原作者、原版权方及关联公司无任何官方关联或授权关系。\n" +
            "3. 开放许可：本项目不作个人排他归属宣示，代码与框架的开放与复用采用 EDOPro License；上游依赖（EraScript、YGOProSharp 等）分别遵守各自开源许可。\n" +
            "4. 合规底线：本仓库及打包发行物不包含、不分发任何第三方受版权保护的卡图、音频、立绘或官方文本；仅供个人学习与免费体验，严禁用于任何商业用途。");

    public static GratitudeBanner Gratitude { get; } = new(
        Title: "关于 EgoPro / EgoAlterSphere · 版权、许可与致谢",
        Subtitle: "原作致敬 · EDOPro License 开放复用 · 向跨越十余年的开源社区贡献者致敬",
        Paragraphs:
        [
            new(
                Badge: "01 · 规则与底层引擎",
                Heading: "感谢规则内核、渲染引擎与编译器守护者",
                Body: "从 C++/Lua 决斗状态机对上万种连锁时点与伤判边角判例的逐条打磨，到 Godot 4 跨平台渲染管线、.NET 运行时与 Roslyn 编译器的持续演进——无数开源维护者在漫长的岁月里默默修补缺陷、沉淀标准，才让精准、自由的数字卡牌规则模拟成为现实。"),
            new(
                Badge: "02 · 客户端、AI 与工具链",
                Heading: "感谢历代客户端、AI 决策器与移动端拓荒者",
                Body: "感谢历代开源决斗客户端在牌桌交互、卡片状态流转与区域检视上的持续探索；感谢 WindBot 社区志愿者编写的大量离线 AI 决策器，以及移动端与 DIY 工具链维护者建立的便携目录与扩展包标准，让决斗者在桌面与移动设备皆可流畅推演构筑。"),
            new(
                Badge: "03 · 互动叙事与多语种社区",
                Heading: "感谢 Era 模拟先驱、剧本口上作者与开源译者",
                Body: "感谢文字养成引擎先驱与 eraOCG2 等社区创作者们天马行空的想象力——是你们证明了硬核卡牌博弈与高自由度角色羁绊、日常模拟及实时口上演出能够碰撞出独一无二的火花；也感谢本地化工具链与译者群体让多语种无损协作成为可能。"),
        ],
        ComplianceTitle: "原作归属、EDOPro License 与非商用合规声明",
        ComplianceBody:
            "本项目灵感源自《游戏王》系列（漫画原作：高桥和希；原权利方：高桥和希 / Studio Dice、集英社、KONAMI 等），与原作者、原版权方及关联公司无任何官方关联或授权关系。" +
            "本项目不作个人归属宣示，代码与框架的开放与复用采用 EDOPro License（上游依赖如 EraScript、YGOProSharp 等各自遵循其自身许可）。" +
            "本仓库与发行包绝不内置或分发任何第三方受版权保护的卡图、音频、立绘或官方文本，外部数据均由用户通过 BYOD 只读目录或独立外置项目自行挂载；仅供个人学习与免费体验，严禁用于任何商业用途。");

    public static IReadOnlyList<CategoryFilter> ReferenceGroups { get; } =
    [
        new("all", "全部致敬项目"),
        new("ocg", "OCG 规则与客户端生态"),
        new("era", "Era 叙事与本地化先驱"),
        new("ux", "卡牌交互与 UI 架构灵感"),
    ];

    public static IReadOnlyList<CategoryFilter> LicenseCategories { get; } =
    [
        new("all", "全部许可证"),
        new("engine", "引擎、物理与插件"),
        new("core", "同源核心引擎栈"),
        new("vm", "规则内核、AI 与虚拟机"),
        new("dotnet", ".NET、数据与工具链"),
    ];

    public static IReadOnlyList<ReferenceProjectEntry> ReferenceProjects { get; } =
    [
        // --- OCG 规则与客户端生态 ---
        new(
            Id: "ref_ygopro",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "YGOPro & ygopro-core",
            AuthorsOrCommunity: "Fluorohydride 及历代开源规则贡献者",
            RoleTag: "规则内核与协议奠基",
            TributeAndInspiration:
                "奠定了开源自动判例结算状态机、Lua 卡片效果 API、只读 .cdb 卡库结构、.ydk 卡组格式及 CTOS/STOC 双端通信协议基石。十余年来社区贡献者对海量复杂判例的持续维护，是整个开源决斗生态的根基。",
            UpstreamUrl: "https://github.com/Fluorohydride/ygopro"),

        new(
            Id: "ref_mdpro3",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "MDPro3",
            AuthorsOrCommunity: "sherry_chaos / Cesium 及 MDPro3 开发与美术适配社区",
            RoleTag: "3D 决斗演出与交互范式参考",
            TributeAndInspiration:
                "在全 3D 决斗盘空间布局、王牌召唤特写镜头、侧翼阶段硬币、右侧滑出墓地/除外检视抽屉、3D 卡盒视觉组织及 WindBot 现代适配上的杰出工程实践，深刻启发了 EgoPro 的演出与 HUD 设计。",
            UpstreamUrl: "https://code.moenext.com/sherry_chaos/MDPro3"),

        new(
            Id: "ref_ygopro2_unity",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "YGOPro2 / YGOProUnity_V2 / YGOPro3",
            AuthorsOrCommunity: "各世代 3D 决斗客户端开发者与特效贡献者",
            RoleTag: "卡流飞行轨迹与实操手感参考",
            TributeAndInspiration:
                "在 3D 抛物线抽卡与送墓飞行时序、单候选智能自动确认、场地格子高亮落位交互以及网络消息实用化（Practicalize）解包流程上提供了宝贵的架构经验。",
            UpstreamUrl: "https://github.com/Unicorn369/YGOPro2"),

        new(
            Id: "ref_edopro",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "EDOPro (Project Ignis)",
            AuthorsOrCommunity: "edo9300、Larry126 及 Project Ignis 团队",
            RoleTag: "现代脚本规范与协议演进参考",
            TributeAndInspiration:
                "在现代 GetID() 卡片脚本编写约定、纵列与连接箭头拓扑计算、多语种卡库分离以及自描述 TLV 状态查询协议设计上树立了严谨清晰的现代工程标杆。",
            UpstreamUrl: "https://github.com/ProjectIgnis/EDOPro"),

        new(
            Id: "ref_windbot_ygosharp",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "WindBot & ygosharp",
            AuthorsOrCommunity: "IceYGO 及全体 AI Executor 卡组贡献者",
            RoleTag: "C# 对局服务与离线 AI 先驱",
            TributeAndInspiration:
                "开创了 C# 托管决斗房间服务架构与模块化 AI 出牌决策框架。众多社区开发者无私贡献的卡组决策逻辑，让单人展开陪练、AI 观战与 2v2 Tag Force 搭档协战成为可能。",
            UpstreamUrl: "https://github.com/IceYGO/windbot"),

        new(
            Id: "ref_ygomobile_koishipro",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "YGOMobile & KoishiPro",
            AuthorsOrCommunity: "YGOMobile 维护团队与 KoishiPro 社区开发者",
            RoleTag: "BYOD 目录结构与扩展包生态参考",
            TributeAndInspiration:
                "在移动端轻量目录组织、pics.zip 压缩图包按需流式读取、bot.conf 配置与 .ypk 扩展包规范上的长期耕耘，使 EgoPro 能够实现零内置版权资产的跨平台 BYOD 无缝兼容。",
            UpstreamUrl: "https://github.com/fallenstardust/YGOMobile-cn-ko-en"),

        new(
            Id: "ref_diy_toolchain",
            GroupKey: "ocg",
            GroupLabel: "OCG 规则与客户端生态",
            Name: "DataEditorY / DataEditorX & YGODIY 生态",
            AuthorsOrCommunity: "卡片数据编辑器作者群与广大原创 DIY 创作者",
            RoleTag: "原创卡包与脚本工具链致敬",
            TributeAndInspiration:
                "感谢历代卡库脚本编辑工具作者与 DIY 原创设计者们对自定义规则脚本、扩展卡包打包标准与本地测试工作流的持续开拓。",
            UpstreamUrl: "https://github.com/247321453/DataEditorX"),

        // --- Era 叙事与本地化先驱 ---
        new(
            Id: "ref_emuera",
            GroupKey: "era",
            GroupLabel: "Era 叙事与本地化先驱",
            Name: "Emuera & gEmuera",
            AuthorsOrCommunity: "MinorShift、Emuera 原作者群及 gEmuera 跨平台维护者",
            RoleTag: "文字数值养成引擎先驱",
            TributeAndInspiration:
                "开创了以细腻角色属性演化、高密度条件口上分支与回合制日常经营为核心的文字模拟传统，直接启发了静态类型现代脚本语言 EraScript 与安全沙箱运行时的设计。",
            UpstreamUrl: "https://evilmask.gitlab.io/emuera.em.doc/"),

        new(
            Id: "ref_eraocg2",
            GroupKey: "era",
            GroupLabel: "Era 叙事与本地化先驱",
            Name: "eraOCG2 社区开发者与口上作者群",
            AuthorsOrCommunity: "eraOCG2 历代脚本维护者、口上创作者与汉化志愿者",
            RoleTag: "卡牌对局 × 角色羁绊融合灵感",
            TributeAndInspiration:
                "将策略卡牌对局与立体角色日常生活、好感羁绊演化及决斗中实时互动口上结合的绝妙创意，是 EgoPro「Era × OCG 双核联动桥」最核心的灵感来源。谨向每一位用热爱打磨剧本与文本的社区创作者致以崇高敬意。",
            UpstreamUrl: "https://paratranz.cn"),

        new(
            Id: "ref_paratranz_gettext",
            GroupKey: "era",
            GroupLabel: "Era 叙事与本地化先驱",
            Name: "ParaTranz & GNU Gettext 本地化标准",
            AuthorsOrCommunity: "ParaTranz 协作平台团队与开源翻译社区",
            RoleTag: "多语种热重载本地化管线参考",
            TributeAndInspiration:
                "开放透明的 ParaTranz JSON、GNU Gettext (.po) 与 CSV/TSV 双语词条格式，使外部 EraScript 项目与模组能够轻松组织多语种翻译并在游戏内一键热切换。",
            UpstreamUrl: "https://paratranz.cn"),

        new(
            Id: "ref_naninovel",
            GroupKey: "era",
            GroupLabel: "Era 叙事与本地化先驱",
            Name: "Naninovel (架构设计理念参考)",
            AuthorsOrCommunity: "Elringus (Artyom Sovetnikov)",
            RoleTag: "三态存档分层持久化灵感",
            TributeAndInspiration:
                "启发了 EgoPro 后端将持久化状态清晰解耦为 Settings（全局偏好）、Global（跨周目图鉴与成就）与 Game（单周目世界快照）的三态独立存档架构。",
            UpstreamUrl: "https://naninovel.com"),

        new(
            Id: "ref_godot_dialogue_manager",
            GroupKey: "era",
            GroupLabel: "Era 叙事与本地化先驱",
            Name: "Godot Dialogue Manager (对话表现与空间气泡设计参考)",
            AuthorsOrCommunity: "Nathan Hoad 及 Dialogue Manager 开源贡献者 (MIT)",
            RoleTag: "打字机停顿、空间气泡与调试视图灵感",
            TributeAndInspiration:
                "在标点微停顿打字机、过场防闪烁隐藏冷却、并发台词合唱、2D/3D 世界锚点气泡与近距交互提示上的精巧设计，已吸收融合进纯 C# EgoGui 对话组件层并由原生 EraScript (.erk/.ers) 驱动。",
            UpstreamUrl: "https://github.com/nathanhoad/godot_dialogue_manager"),

        // --- 卡牌交互与 UI 架构灵感 ---
        new(
            Id: "ref_sts2",
            GroupKey: "ux",
            GroupLabel: "卡牌交互与 UI 架构灵感",
            Name: "Slay the Spire 2 (交互与镜头架构参考)",
            AuthorsOrCommunity: "Mega Crit",
            RoleTag: "Godot 4 + C# 手牌弧线与拖拽反馈参考",
            TributeAndInspiration:
                "在 Godot 4 与 C# 技术栈上展现出的丝滑扇形手牌排布数学曲线、悬停抽离放大、贝塞尔曲线指向瞄准与镜头微震节奏，为 EgoPro 的手牌交互与战斗反馈提供了优秀范本。",
            UpstreamUrl: "https://www.megacrit.com"),

        new(
            Id: "ref_ui_inspirations",
            GroupKey: "ux",
            GroupLabel: "卡牌交互与 UI 架构灵感",
            Name: "Dear ImGui / PanGui / Yoga Flexbox / React / UXML",
            AuthorsOrCommunity: "Omar Cornut、Meta Yoga 团队及现代声明式 UI 先驱",
            RoleTag: "自研 EgoGui 引擎混合架构灵感",
            TributeAndInspiration:
                "融合即时模式零冗余状态树（Dear ImGui / PanGui）、单遍线性弹性盒与网格排布（Yoga Flexbox）、函数式可组合部件（React）及声明式标记分离思想，孕育出纯 C# 零 GC 的 EgoGui 界面引擎。",
            UpstreamUrl: "https://github.com/ocornut/imgui"),
    ];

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
            UsageInEgoPro: "跨平台 Forward+ 2D 视图与渲染宿主、场景树调度、音频混音、输入采集与桌面/移动端导出管线。",
            FullLicenseText: BuildMitLicense(
                "Copyright (c) 2014-present Godot Engine contributors (see AUTHORS.md).\n" +
                "Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur.")),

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
            FullLicenseText: BuildMitLicense("Copyright (c) 2022 Marcus Skov")),

        new(
            Id: "lic_lucide",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Lucide Icons (SVG 矢量图标集)",
            VersionOrScope: "assets/icons/lucide/*.svg (66 枚离线矢量图标)",
            CopyrightHolder: "Copyright (c) Lucide Contributors (ISC); portions from Feather by Cole Bemis (MIT)",
            SpdxIdentifier: "ISC",
            UpstreamUrl: "https://lucide.dev / https://github.com/lucide-icons/lucide",
            UsageInEgoPro: "替代全界面散乱的 Unicode/Emoji 符号，统一渲染导航返回/关闭、决斗 HUD 圆钮、攻防星级盾牌、设置与角色编辑器矢量 SVG 图标。",
            FullLicenseText: BuildLucideIscNotice()),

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
        // =====================================================================
        new(
            Id: "lic_egopro",
            CategoryKey: "core",
            CategoryLabel: "同源核心引擎栈",
            Name: "EgoPro / EgoAlterSphere（启动器与规则模拟器框架）",
            VersionOrScope: "v0.9.0 (EgoPro / EgoPro.Backend / EgoPro.GodotBridge)",
            CopyrightHolder: "不作个人排他归属宣示 · 代码与框架遵循 EDOPro License 开放与复用",
            SpdxIdentifier: "EDOPro License",
            UpstreamUrl: "https://github.com/ZerxZ/EgoPro",
            UsageInEgoPro: "纯 2D 视图规则模拟器、外部 EraScript（.ers/.erc/.erk）项目启动器、自由改图网格引擎与开放绿包打包外壳。",
            FullLicenseText:
                "EgoPro / EgoAlterSphere — Licensing & Original Work Notice\n" +
                "------------------------------------------------------------\n" +
                "License: EDOPro License\n" +
                "This project makes no personal proprietary ownership claim over its code, world-building\n" +
                "framework, tooling, or original placeholder assets. Code and framework reuse is governed\n" +
                "by the EDOPro License.\n\n" +
                "License Text File Note:\n" +
                "The repository root does not fabricate or paraphrase an external license text. Please refer\n" +
                "to the official EDOPro License file placed at the repository root (LICENSE) or published by\n" +
                "the upstream EDOPro repository (https://github.com/ProjectIgnis/EDOPro).\n\n" +
                "Original Work Attribution:\n" +
                "Inspired by the Yu-Gi-Oh! series (original manga by Kazuki Takahashi; original rights held\n" +
                "by Kazuki Takahashi / Studio Dice, Shueisha, KONAMI, and their respective rights holders).\n" +
                "No official affiliation, endorsement, or authorization exists.\n\n" +
                "Upstream Dependencies & Non-Commercial Asset Neutrality:\n" +
                "Upstream dependencies such as EraScript (MIT) and YGOProSharp (AGPL-3.0-or-later) remain\n" +
                "subject to their respective licenses. No third-party copyrighted card artwork, audio,\n" +
                "portraits, or official text are included or distributed. Provided strictly for personal\n" +
                "learning and free non-commercial use."),

        new(
            Id: "lic_egogui",
            CategoryKey: "core",
            CategoryLabel: "同源核心引擎栈",
            Name: "EgoGui",
            VersionOrScope: "EgoGui.Core / Markup / Widgets / Generator",
            CopyrightHolder: "EgoGui Contributors",
            SpdxIdentifier: "EDOPro License / MIT",
            UpstreamUrl: "https://github.com/ZerxZ/EgoGui",
            UsageInEgoPro: "纯 C# 零 GC 竞技场内存分配即时模式 UI 引擎、Flexbox/Grid 布局求解器与硬件渐变图元渲染器。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2026 EgoGui Contributors")),

        new(
            Id: "lic_ygoprosharp",
            CategoryKey: "core",
            CategoryLabel: "同源核心引擎栈",
            Name: "YGOProSharp",
            VersionOrScope: "Abstractions / Core / Protocol / NativeApi / Server / WindBot / AgentBridge / EgoOcg",
            CopyrightHolder: "Copyright (C) 2026 ZerxZ (详见上游 YGOProSharp/LICENSE)",
            SpdxIdentifier: "AGPL-3.0-or-later",
            UpstreamUrl: "https://github.com/ZerxZ/YGOProSharp",
            UsageInEgoPro: "现代化 .NET 10 决斗服务端、内存网络传输、战争迷雾客户端会话（1v1 / Match Bo3 / 2v2 Tag Force）、.ypk 审计加载与纯 C# EgoOcg 引擎；请遵守上游 YGOProSharp 许可证条款。",
            FullLicenseText:
                "YGOProSharp — Upstream License Notice\n" +
                "-------------------------------------\n" +
                "Copyright (C) 2026 ZerxZ\n" +
                "SPDX-License-Identifier: AGPL-3.0-or-later\n\n" +
                "YGOProSharp is licensed under the GNU Affero General Public License v3.0 or later\n" +
                "(AGPL-3.0-or-later). Please refer to the LICENSE file in the upstream YGOProSharp\n" +
                "repository (https://github.com/ZerxZ/YGOProSharp) and <https://www.gnu.org/licenses/>."),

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
            FullLicenseText: BuildMitLicense("Copyright (c) 2026 EraScript Contributors")),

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
            UsageInEgoPro: "默认推荐的原生 C++ OCG 规则结算核心（ocgcore），完整支持传统 Lua 卡片脚本、连锁时点与复杂特召规则。",
            FullLicenseText: BuildMitLicense("Copyright (c) 2015 Fluorohydride")),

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

        new(
            Id: "lic_edopro_core_notice",
            CategoryKey: "vm",
            CategoryLabel: "规则内核、AI 与虚拟机",
            Name: "edo9300/ygopro-core (上游可选目标透明说明)",
            VersionOrScope: "未内置 / 未链接 (Non-Vendored Disclosure)",
            CopyrightHolder: "Copyright (c) 2019-2026 Edoardo Lolletti (edo9300) and contributors",
            SpdxIdentifier: "AGPL-3.0-or-later (未随包分发)",
            UpstreamUrl: "https://github.com/edo9300/ygopro-core",
            UsageInEgoPro: "仅作为上游 YGOProSharp 仓库文档记载的可选外部构建目标说明；EgoPro 未内置、未编译亦未链接 ocgcore_edo 源码或二进制。",
            FullLicenseText: OptionalEdoCoreDisclosureText,
            IsBundledRuntime: false),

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

    public static OpenSourceLicenseEntry? FindLicenseById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        for (int i = 0; i < Licenses.Count; i++)
        {
            if (string.Equals(Licenses[i].Id, id, StringComparison.Ordinal))
                return Licenses[i];
        }
        return null;
    }

    private static string BuildLucideIscNotice() =>
        """
        Lucide Icons — ISC License Compliance Notice
        --------------------------------------------
        Upstream Project: https://lucide.dev / https://github.com/lucide-icons/lucide
        Bundled License File: res://assets/icons/lucide/LICENSE.txt
        Copyright: Lucide Contributors (ISC License); derived portions from Feather Icons by Cole Bemis (MIT License).

        License Summary (SPDX: ISC):
        Lucide vector icons are permissively licensed under the ISC License, allowing free use,
        copying, modification, and redistribution in both personal and commercial software
        provided the copyright notice and permission terms are retained alongside distributed
        source or asset packages. Icons are provided "as is" without warranty of any kind.
        See res://assets/icons/lucide/LICENSE.txt or https://lucide.dev/license for the complete wording.
        """;

    private static string BuildMitLicense(string copyrightLine) =>
        $"""
        MIT License

        {copyrightLine}

        Permission is hereby granted, free of charge, to any person obtaining a copy
        of this software and associated documentation files (the "Software"), to deal
        in the Software without restriction, including without limitation the rights
        to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
        copies of the Software, and to permit persons to whom the Software is
        furnished to do so, subject to the following conditions:

        The above copyright notice and this permission notice shall be included in all
        copies or substantial portions of the Software.

        THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
        IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
        FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
        AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
        LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
        OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
        SOFTWARE.
        """;

    private static string Apache2StandardNotice(string copyrightLine) =>
        $"""
        Apache License
        Version 2.0, January 2004
        http://www.apache.org/licenses/

        {copyrightLine}

        Licensed under the Apache License, Version 2.0 (the "License");
        you may not use this file except in compliance with the License.
        You may obtain a copy of the License at

            http://www.apache.org/licenses/LICENSE-2.0

        Unless required by applicable law or agreed to in writing, software
        distributed under the License is distributed on an "AS IS" BASIS,
        WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
        See the License for the specific language governing permissions and
        limitations under the License.
        """;

    private const string FreeTypeAndHarfBuzzNotice =
        """
        1. The FreeType Project License (FTL)
        -------------------------------------
        Portions of this software are copyright (c) 1996-2025 The FreeType Project
        (www.freetype.org). All rights reserved.

        Redistribution and use in source and binary forms, with or without
        modification, are permitted under the terms of The FreeType Project License
        provided that redistributions of source code retain this notice, redistributions
        in binary form acknowledge the work of the FreeType Team in documentation, and
        names of FreeType authors are not used to endorse or promote products without
        prior written permission.

        THE FREETYPE PROJECT IS PROVIDED "AS IS" WITHOUT WARRANTY OF ANY KIND, EITHER
        EXPRESSED OR IMPLIED, INCLUDING, BUT NOT LIMITED TO, WARRANTIES OF
        MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE.

        2. HarfBuzz Shaping Engine (Old MIT License)
        --------------------------------------------
        Copyright (c) 2010-2025 Behdad Esfahbod and HarfBuzz contributors.

        Permission is hereby granted, without written agreement and without license or
        royalty fees, to use, copy, modify, and distribute this software and its
        documentation for any purpose, provided that the above copyright notice and
        the following two paragraphs appear in all copies of this software.

        IN NO EVENT SHALL THE COPYRIGHT HOLDER BE LIABLE TO ANY PARTY FOR DIRECT,
        INDIRECT, SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES ARISING OUT OF THE USE
        OF THIS SOFTWARE AND ITS DOCUMENTATION.
        """;

    private static string BuildSqliteAndPclRawLicenseText() =>
        """
        1. SQLite Core Engine — Public Domain Dedication
        ------------------------------------------------
        The author or authors of SQLite dedicate any and all copyright interest in
        this software to the public domain. Anyone is free to copy, modify, publish,
        use, compile, sell, or distribute the original SQLite code, either in source
        code form or as a compiled binary, for any purpose, commercial or
        non-commercial, and by any means.

        May you do good and not evil.
        May you find forgiveness for yourself and forgive others.
        May you share freely, never taking more than you give.

        ------------------------------------------------------------------------
        2. SQLitePCLRaw (.NET Bindings) — Apache License 2.0
        ----------------------------------------------------
        """ + "\n" + Apache2StandardNotice("Copyright (c) Eric Sink and contributors");

    private const string LzmaPublicDomainText =
        """
        LZMA SDK License (Public Domain)
        --------------------------------
        LZMA SDK is written and placed in the public domain by Igor Pavlov.

        Some code in LZMA SDK is based on public domain code from other developers:
          1) PPMd var.H (2001): Dmitry Shkarin
          2) SHA-256: Wei Dai (Crypto++ library)

        Anyone is free to copy, modify, publish, use, compile, sell, or distribute the
        original LZMA SDK code, either in source code form or as a compiled binary, for
        any purpose, commercial or non-commercial, and by any means.
        """;

    private const string OptionalEdoCoreDisclosureText =
        """
        Non-Vendored Optional Target Disclosure (edo9300/ygopro-core)
        -------------------------------------------------------------
        Upstream Source: https://github.com/edo9300/ygopro-core
        Copyright (c) 2019-2026 Edoardo Lolletti (edo9300) and contributors
        Upstream License: GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later)

        Disclosure:
        EgoPro ships and links ONLY against the MIT-licensed Fluorohydride/ygopro-core
        (ocgcore) and the MIT-licensed pure-C# YGOProSharp.EgoOcg engine.
        Upstream source code and compiled binaries of edo9300/ygopro-core (ocgcore_edo)
        are NOT included, linked, or distributed in EgoPro. Users or developers who
        independently build, link, or distribute ocgcore_edo artifacts are subject to
        the terms of the GNU Affero General Public License v3.0 or later.
        """;
}
