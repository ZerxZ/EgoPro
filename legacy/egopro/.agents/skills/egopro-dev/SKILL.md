---
name: egopro-dev
description: 维护 EgoPro / 自我异界箱庭的 Godot 场景、EgoGui 界面和动效、C# 后端、EraScript 宿主、决斗与项目级测试。适用于实现跨层功能、接入新内容类型或排查游戏回归。只在现有接口内创作独立 Mod 时使用 egopro-mod。
---

# EgoPro 项目开发

从包含 `project.godot` 和 `EgoPro.csproj` 的目录工作。先读 [AGENTS.md](../../../AGENTS.md) 和当前功能对应的测试。许多功能由代码和内容共同决定，界面上的固定文字经常只是翻译结果。先按稳定 ID 找原文、触发方和最终状态所有者。

## 选择改动位置

| 需求 | 最短追踪路径 |
|---|---|
| 只改一个剧情包、角色、卡组或配色 | 参照 [egopro-mod](../egopro-mod/SKILL.md)，优先把成果限定在单一 Mod 内 |
| 让作者能声明一种新配置 | [注册表](../../../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs) → 配置类型及快照 → 使用规则的服务 → 覆盖、缺值和重载测试。检查 `CreateContentCatalog` 及相邻类型的注册方式 |
| 大厅、剧场、卡组、地图或输入 | 从 [主场景](../../../frontend/main/main.gd) 或 [剧场](../../../frontend/rpg/era_rpg_stage.gd) 找显示入口。已用 EgoGui 的页面跟到 `bridge/ui/` 中的宿主和具体视图。改布局、生图、文字或动画时读[界面制作](references/ui.md) |
| 双打、AI 观战、协议、询问或卡住 | 按[对局定位](references/duels.md)从模式和席位确定最后成功的步骤，再写复现用例 |
| 设计伙伴玩法、地图和双打交互 | 读[三作设计参考](../../../docs/TAG_FORCE_DESIGN.md)，把借鉴点写成原创的输入、反馈和退出路径，以代码核实可用能力 |
| 打包与依赖 | 按[发布指南](../../../docs/CI_AND_RELEASE_GUIDE.md)核对实际平台、三核文件、随附许可及启用的项目 Mod |

[星讯](../../../docs/CITY_LINK.md)由小场景组合，规则在 `scripts/circuit/*.activity.ers`，进度在 `World/Circuit/`。先验证预览无副作用，再检查返回、过期确认和结算。改动[居民日程](../../../docs/NPC_SCHEDULES.md)时同步检查[独立 Arch 对照](../../../docs/WORLD_LAB.md)。排查观战停顿参考[决斗诊断](../../../docs/DUEL_DIAGNOSTICS.md)。

## 让一次修改可验证

1. 用一句话描述初始状态、操作和可观察结果。先找同类实现，例如从 `rg -n 'duel_session_created' backend bridge frontend tools` 可以同时看到发布者、接收者和测试。不要仅凭规划文档创建接口。
2. 把可本地化内容、静态配置和可替换规则分别放入相邻 `.erk`、`.erc`、`.ers` 文件。UI 原文用 `data/text/<模块>/` 下的 `ui_text` 与命名占位。保持 ID 和旧存档迁移路径。使用同一份配置生成预览和执行输入，避免两处默认值。
3. 后端在纯 C# 中校验并提交状态。独立操作分到独立文件。桥接只做参数和事件适配，后台线程经主线程队列通知界面。GDScript 负责输入与表现。预览、返回和切主题不能触发第二次业务提交。新绑定先看同领域 `BackendBridge.*.cs`。外部仓库只读，遵守[内容边界](../../../docs/ERASCRIPT_ARCHITECTURE.md)。
4. 选一个成功路径和一个会改变结论的反例。例如预览后返回不会扣费、关掉 Mod 后回到原定义、过期的询问不能再提交。多人同台、已选互动对象、同行队伍和双打席位是不同集合。
5. 报告改动入口、实际运行的用例和未覆盖的平台。交付涉及脚本作者的功能时，同时更新可复用的声明样例和指南。

## 本地验证

使用 .NET 10 和 Godot 4.7.2 .NET。首次检出先检查[同级依赖](../../../README.md#第一次运行)。在 PowerShell 中将 `godot` 替换成当前机器 Godot .NET 的命令或完整路径。

```powershell
# 仅构建和快速重现备战、试手、整局
dotnet build EgoPro.csproj
./tools/test_ui.ps1 -Godot godot -Rendered -DuelCore edo -Cases ui_smoke,duel_live_smoke,duel_match_smoke

# 提交前按变更范围执行总回归，包含文案、后端、EgoGui、无头和图形检查
./tools/test_all.ps1 -Godot godot -Rendered
```

使用[隔离测试入口](../../../docs/TESTING.md)。手工重现需另建临时工作区，复制清单、`data/`、`scripts/`、`localization/` 及目标测试 Mod，确认实际 `game_root` 指向该目录。不要复制个人存档。工程定位测试需要清空 `EGOPRO_PROJECT_DIR`，总入口会自动分开运行。文案模板导出指定新的临时文件名，重复使用已有文件会中止。
