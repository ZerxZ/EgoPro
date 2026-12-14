namespace EgoPro.Backend;

public static partial class OpenSourceCreditsCatalog
{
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
            UpstreamUrl: "https://github.com/edo9300/edopro"),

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
}
