---
name: egopro-dev
description: 维护新版 EgoPro 的 Godot 客户端、EgoGui、纯 C# 领域、EraScript 宿主、独立 OCG 对局和工作台。用于功能开发、跨层迁移、调试、构建和回归。只写住民扩展时用 egopro-mod。
---

# EgoPro 项目开发

从包含 [EgoPro.slnx](../../../EgoPro.slnx) 的仓库根执行命令。先读 [AGENTS.md](../../../AGENTS.md)、[目录与依赖方向](../../../docs/ARCHITECTURE.md) 和目标模块测试。Godot 项目位于 [apps/game](../../../apps/game/project.godot)。[路线图](../../../docs/ROADMAP.md) 记录目标，已实现能力以代码、契约和测试为准。

## 先确定改动归属

| 目标 | 从哪里追踪 |
|---|---|
| 大厅选人、问候、初遇 | [大厅](../../../modules/lobby/) → [视图映射](../../../apps/game/bridge/LobbyPresenter.cs) → [页面](../../../apps/game/features/lobby/)。只增住民和对白用 [egopro-mod](../egopro-mod/SKILL.md) |
| 界面、动画、焦点、中文输入 | [入口及路由](../../../apps/game/bootstrap/) → [功能场景](../../../apps/game/features/) → [共用组件](../../../modules/egogui/godot/)。遵循[界面约定](references/ui.md) |
| 建档、选牌、行动、回信 | [故事流程](../../../modules/story/) → [世界](../../../modules/world/) → [档案](../../../modules/profiles/)、[卡组](../../../modules/decks/)、[收支](../../../modules/economy/)。[模拟](../../../modules/simulation/)和 [Arch 实验](../../../labs/arch/)独立 |
| 新的声明或公式 | [内容读取](../../../modules/content/README.md) → [跨模块契约](../../../modules/contracts/) → 使用方和[作者工具](../../../modules/authoring/)。查 [EraScript](../erascript/SKILL.md) 的工程约定 |
| 原创卡、AI 单打与双打、观战停顿 | [卡表](../../../modules/cards/) → [原生对局](../../../modules/duel/README.md) → [无头入口](../../../apps/headless/)及[对局定位](references/duels.md) |
| 组卡、封面、试手与实战 | [构筑规则](../../../modules/decks/README.md) → [独立草稿](../../../modules/lobby/FreeDecks.cs) → [工坊操作](../../../apps/game/checks/workshop_check.gd)和[试战验证](../../../apps/game/checks/player_check.gd)。核对预组默认排序与个人排法、分区、YDK／YDKE、保存冲突、热载保护和工坊返回。变更[外部表](../../../modules/decks/README.md#外部禁限表)或虚拟卡池时，复验切表、跨区配额、错表回滚、缺卡查号和长列表回收。[本地卡库](../../../modules/decks/README.md#本地卡库)用 `-Rendered -Shots 01e-cdb` 复查浏览、导出、禁限和试战隔离，改动卡图时加 `01e-cdb-art,01e-cdb-grid` 核对独立纹理、滚至末卡、视图切换定位与选中项。改动客户端目录识别或右栏组卡时加 `01e-cdb-sources,01e-cdb-order,01e-cdb-pool`，确认桌面三项独立改目录与复位、来源排序、自动导入和补图。Android 仅用 YGOProMobile 与获授权的附加来源，设备权限另验。另按[验证指南](../../../docs/TESTING.md)单独测试已安装客户端 |
| 资源和导出 | [源内容](../../../content/projects/starcity/)、[随包扩展](../../../content/mods/) → [构建白名单](../../../apps/game/Resources.targets) → [导出预设](../../../apps/game/export_presets.cfg)。先核对[随包限制](../egopro-mod/references/loading.md) |

## 实现与边界

1. 写清初始状态、操作、预期反馈和会破坏预期的反例。按 ID 找到真正提交状态的模块，避免从翻译文本猜操作。每个文件围绕单一职责，先考虑可读性。
2. `modules/` 的 C# 保持纯 .NET 10。业务逻辑、可见性检查、存档提交放到相应模块。Godot 信号、文件读取与参数转换留在 [bridge](../../../apps/game/bridge/)。页面只管理表现与输入。主线程消费后台消息，离场解除订阅并取消本局。
3. 配置和界面标签用 `.erc`，发牌规则用 `.ers`，所有台词用 `.erk`。跨场景台词写在 `scripts/text/`，问候、题词和回信末句用对应场景的 `@TEXT greeting`、`@TEXT inscription`、`@TEXT reply`，演出写在 `@KOJO`。卡片效果走独立 OCG Lua。加载脚本沿用现有沙箱、严格文件分离和生成绑定。禁止为内容脚本开放系统库、文件或网络。
4. 保留同级 `../EraScript` 与 `../YGOProSharp` 单向引用。修改引用时检查[结构约束](../../../tools/check_structure.py)和[第三方说明](../../../THIRD_PARTY_NOTICES.md)。不改上游。外部卡库仅供工坊在用户选定后只读访问，不把外部卡库、插画和脚本加入发行物。禁止手改或提交 `apps/game/generated/`。
5. [旧工程](../../../legacy/egopro/)及[旧开发说明](../../../legacy/egopro/.agents/skills/egopro-dev/SKILL.md)仅供历史对照。禁止把归档工程、工具、脚本或输出接到新版构建、验证与资源路径。迁移时重新建立本层契约和测试。

## 验证

使用 .NET 10、Python 3 和 Godot 4.7.2 .NET。先跑 [tests](../../../tests/) 对应领域测试，提交前按范围复核。以下命令从仓库根运行，`godot` 换成本机 .NET 编辑器可执行文件。

```powershell
python -X utf8 tools/check_structure.py
dotnet build EgoPro.slnx -m:1
dotnet test EgoPro.slnx --no-build -m:1
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
./tools/verify.ps1 -Godot godot -Rendered
```

[verify.ps1](../../../tools/verify.ps1) 已包含结构检查、构建、测试与隔离流程。不加 `-Rendered` 跑无头流程，需要 Windows 发行验证时加 `-ExportWindows`。成功后清理临时档案、副本与日志。只在需要截图时加 `-Shots` 和具体页面名，避免重复写入全流程图片或录像。手工排查设置独立 `EGOPRO_GAME_SLOTS`，不要使用用户档案。交付说明实际执行的命令、结果、失败用例、截图目录和未验证平台。
