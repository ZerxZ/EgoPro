# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Users

- **核心玩家（PC 桌面端与 Android 移动端）**：喜爱集换式卡牌决斗（OCG 规则）与 Era 文本冒险 / Visual Novel（Galgame）叙事体验的玩家；PC 端以 Windows 为主，同时需要兼容 macOS 与 Linux；移动端面向 Android 触屏与多分辨率设备。
- **外置剧本与 Mod 创作者**：使用独立 `EraScript`（`.ers` / `.erc` / `.erk`）编写自定义卡包、开放世界地图节点、指令按钮、叙事司书与口上剧场脚本，并通过热重载即时验证的内容作者。

## Product Purpose

EgoPro 是一个将 **eraOCG2 文本冒险 / VN 互动剧场** 与 **YGOPro 规则决斗** 融合在一起的中立启动器、通用规则模拟器与绿色打包外壳。它让玩家在同一应用内无缝切换三种探索交互形态（`剧场` / `书卷` / `经典`）、体验原生 EraScript 驱动的视觉小说剧情、经营卡店与构筑卡组，并进行 1v1 / 2v2 决斗；同时让创作者无需修改引擎源码即可外置扩展全部游戏内容。

## Positioning

- **真正的前后端解耦 + 自研纯 C# 零第三方依赖栈**：后端纯 C# 14 / .NET 10（单向复用 `EraScript` 零内置库沙箱与 `YGOProSharp` 决斗核心），UI 基于自研零 GC `EgoGui` + Godot 4.7.2，VN/Galgame 对话与选项引擎 100% 由原生 EraScript 协程驱动，无第三方对话插件依赖。
- **中立启动器 + BYOD（Bring Your Own Data）合规架构**：本体零内置任何第三方版权卡库、卡图或剧情资产；所有外置剧本、数据、多语种语言包、资源包与 Mod 均遵循 5 目录外置规范并支持热重载。

## Operating Context

- 桌面端（Windows / macOS / Linux）以鼠标 + 键盘快捷键为主（如 1~9、方向键、Enter/Space、Shift/Ctrl 组合动作与 Ctrl 快进），移动端（Android）以单指/双手触屏点击与滑动为主。
- 核心使用闭环：主大厅（选卡组 / 读取多页存档 / 进入世界）→ 开放世界探索（在 `剧场` / `书卷` / `经典` 三种模式间一键无损切换）→ 原生 EraScript `.erk` 互动剧场（ADV / NVL / 历史回顾）→ 卡组构筑 / 卡店经营 / 迷宫高塔 / 3D 或 2D 决斗场。

## Capabilities and Constraints

- **严格架构边界**：GDScript 前端只做表现与输入采集；Godot C# 桥接层只做轻量事件队列转发；纯 C# 后端与 `EgoGui.Widgets` 零 `Godot.*` 依赖并可独立 `dotnet test`。
- **版权与非商业红线**：仅供学习与免费游玩，严禁包含任何科乐美或第三方受版权保护素材；本体原创占位统一使用星辉城原创卡号段 `90000001+`。
- **玩家身份与四性别铁律**：玩家身份永远为独立玩家档案（默认名 `"玩家"`），绝不绑定或写死为任何固定 NPC；全系统严格仅支持四种性别（`male`、`female`、`futanari`、`genderless`），且所有怪兽卡片默认无性别（仅允许外置脚本显式覆写）。
- **已确认但未固定的工作流项**：展示页/落地页的 `buildPath`（`comp-first` vs `code-first`）用户暂未最终锁定，保持未写入默认以允许按会话自由切换。

## Brand Commitments

- **产品名称**：EgoPro（内置原创演示世界观：星辉城 / Starlight City）。
- **核心界面术语**：三大探索模式固定命名为 `剧场`、`书卷`、`经典`；支持简体中文为主及外置多语种（中/英/日）本地化包热加载。

## Evidence on Hand

- Godot 4.7.2 + C# .NET 10 完整可运行工程（`EgoPro.csproj`、`project.godot`、`frontend/`、`bridge/`、`backend/`、`egogui/`）。
- 原生 EraScript 外置内容管线与示例剧本：`scripts/world_story.ers`、`scripts/kojo/starlight_vn_theater.erk`、`scripts/kojo/starlight_world.erk`、`data/actions/commands.erc`、`data/storytellers/storytellers.erc`、`data/world/open_world.erc`、`data/characters/cast.erc`。
- 自动化测试套件：`EgoGui.Core.Tests`（43 项）与 `EgoPro.Backend.Tests`（103 项），以及 Godot 4.7.2 真机分辨率截图验证流程。
- 缺失项（未来工作严禁捏造）：不包含任何第三方官方卡库、官方卡图或外部玩家证言/评分数据。

## Product Principles

1. **模式纯净与信息分层**：VN 剧场聚焦立绘、对话与分支选择，探索模式聚焦空间感知与快捷行动，不把两类高密度控件混堆在同一视觉焦区。
2. **跨端可点可读**：桌面鼠标键盘与 Android 触屏共享清晰的大尺寸命中热区、高对比度文字与无遮挡排版，不依赖单分辨率硬编码。
3. **内容外置与创作者友好**：按钮、司书、地图、角色、多语种文案与 VN 剧本全部优先由外置 EraScript 驱动并支持热重载。
4. **合规中立与身份尊重**：坚守零第三方版权资产与 BYOD 挂载边界，始终尊重玩家独立身份与四性别规则体系。

## Accessibility & Inclusion

- 遵循 PC 与移动触屏清晰可读字号、高对比度文本与清晰视觉层次，避免仅靠颜色传达锁定/不可用状态（同步配合图标与文字原因说明）。
- 兼容 Windows / macOS / Linux 多桌面系统及 Android 安全区与多纵横比屏幕，并支持安心模式（`SafeStreamMode`）与低特效模式（`LowEffectsMode`）。
