# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Users

- **核心玩家（PC 桌面端与 Android 移动端）**：喜爱集换式卡牌决斗（OCG 规则）与 Era 文本冒险 / Visual Novel（Galgame）叙事体验的玩家；PC 端以 Windows 为主，同时需要兼容 macOS 与 Linux；移动端面向 Android 触屏与多分辨率设备。
- **外置剧本与 Mod 创作者**：使用独立 `EraScript`（`.ers` / `.erc` / `.erk`）编写自定义卡包、开放世界地图节点、指令按钮、叙事司书与口上剧场脚本，并通过热重载即时验证的内容作者。

## Product Purpose

EgoPro 将文本冒险、卡店与公寓经营、卡组构筑和 1v1 / 2v2 决斗连接到同一份玩家档案。创作者在外部项目中编写配置、对话和玩法规则，按稳定 ID 提供翻译和 Mod 覆盖。

## Positioning

- **分层**　Godot 4.7.2 的 GDScript 和现有 EgoGui 宿主负责表现，纯 C# 14 / .NET 10 后端负责逻辑与持久化。剧场使用 EraScript 原生运行时。
- **中立启动器 + BYOD（Bring Your Own Data）合规架构**：本体零内置任何第三方版权卡库、卡图或剧情资产；所有外置剧本、数据、多语种语言包、资源包与 Mod 均遵循 5 目录外置规范并支持热重载。

## Operating Context

- 桌面端（Windows / macOS / Linux）以鼠标 + 键盘快捷键为主（如 1~9、方向键、Enter/Space、Shift/Ctrl 组合动作与 Ctrl 快进），移动端（Android）以单指/双手触屏点击与滑动为主。
- 主要流程从大厅建档或读档进入多人立绘剧场，可通过探索打开人物与地图，进入互动分支、住家、卡店、卡组工坊及迷宫。决斗默认 3D，可选 2D。

## Capabilities and Constraints

- **严格架构边界**：GDScript 前端只做表现与输入采集；Godot C# 桥接层只做轻量事件队列转发；纯 C# 后端与 `EgoGui.Widgets` 零 `Godot.*` 依赖并可独立 `dotnet test`。
- **版权与非商业红线**：仅供学习与免费游玩，严禁包含任何科乐美或第三方受版权保护素材；本体原创占位统一使用星辉城原创卡号段 `90000001+`。
- **玩家身份与四性别铁律**：玩家身份永远为独立玩家档案（默认名 `"玩家"`），绝不绑定或写死为任何固定 NPC；全系统严格仅支持四种性别（`male`、`female`、`futanari`、`genderless`），且所有怪兽卡片默认无性别（仅允许外置脚本显式覆写）。

## Brand Commitments

- **产品名称**：EgoPro（内置原创演示世界观：星辉城 / Starlight City）。
- **探索入口**　同一剧场内切换多人和单人浏览，支持选择互动成员、翻阅历史、保存分支和加载存档。

## Evidence on Hand

- Godot 4.7.2 + C# .NET 10 完整可运行工程（`EgoPro.csproj`、`project.godot`、`frontend/`、`bridge/`、`backend/`、`egogui/`）。
- 原生 EraScript 外置内容管线与示例剧本：`scripts/world_story.ers`、`scripts/kojo/starlight_vn_theater.erk`、`scripts/kojo/starlight_world.erk`、`data/actions/commands/`、`data/storytellers/`、`data/world/maps/`、`data/characters/`。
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
