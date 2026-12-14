# EgoPro 协作指南

先读[可运行入口](README.md)、[模块边界](docs/ARCHITECTURE.md)和[设计保留清单](docs/DESIGN_CONTINUITY.md)。按旧版可观察行为重写功能，先查最后的实际源码与测试，优先保留人物、玩法、界面分区、操作后果和反馈。规划与待验收项在[路线图](docs/ROADMAP.md)。[改造前工程与协作说明](legacy/egopro/AGENTS.md)供核对，勿修改归档或将其设为运行时依赖。

## 工程与工作方式

- 根解决方案为 [EgoPro.slnx](EgoPro.slnx)。游戏、独立对战、工作台分别在 `apps/game`、`apps/headless`、`apps/workbench`。开启 Godot 4.7.2 .NET 时选择 `apps/game/project.godot`。单一职责、可读性优先。按行为和依赖拆文件，避免大型回调集合和跨页共享可变状态。
- [egopro-dev](.agents/skills/egopro-dev/SKILL.md)适用于宿主和测试。[egopro-mod](.agents/skills/egopro-mod/SKILL.md)适用于新版住民包。[erascript](.agents/skills/erascript/SKILL.md)给出语言与宿主差异。修改搭档、双打或角色互动前核对[三作设计](legacy/egopro/docs/TAG_FORCE_DESIGN.md)。文档以简体中文为主，保留准确技术名词和稳定标识。
- 修改页面在 `apps/game/features/<领域>/<页面>/` 组合小型 GDScript 和 TSCN。镜头、渲染、动画、音频、焦点和输入归前端。只保存临时视图状态。可复用组件在 `modules/egogui/godot/`，禁止依赖页面。不要手改或提交 `apps/game/generated/`。
- C# 桥接在 `apps/game/bridge/`。节点遵循 `public partial class <Name> : Node`、PascalCase 生命周期和 Godot 信号约定。主线程传意图、发视图状态、消费隔离的后台队列。退出时取消后台任务和解除订阅。视图不得访问 SQLite、native、OCG 规则、存档或交易逻辑。
- 领域代码在 `modules/`，仅 .NET 10、C# 14、可空引用类型，不引用 Godot。大厅负责模式与偏好，故事负责流程，世界校验行动，档案模块负责原子写入。居民模拟独立。Arch 仅留在 [labs/arch](labs/arch/)，不得直接将实体句柄存档。
- 同级 EraScript、YGOProSharp 单向引用，不为 EgoPro 修改上游。OCG 只经 YGOProSharp 的契约、Core、Protocol、Server、WindBot、AgentBridge、EgoOcg 与各 NativeApi/Native 项目接入。禁止在客户端引用 Cli、Web、Persistence、Mcp 或直接调用 ocgapi.h。每场固定一个核心，按席位隔离私有信息。观众只读公开帧。真人单打复验当前询问、回复票据与按回合区分的发动记录。动画确认与回放另行验收。
- [自由构筑](modules/decks/README.md)按卡组隔离草稿，试战传只读快照，预组与故事配方各自独立。个人 YDK、收藏及搜索记录仅经档案模块写入隔离目录。修改工坊到原生对局的流程时，用 `-Rendered -PlayDuel -WatchAi` 复验，覆盖保存、重载、换视角和观战遮蔽。
- 观战按大厅席位区分同名角色和重复卡组。用 Start 与 TagSwap 追踪持牌席，已归一的 LP、队伍和胜负只读一次。分别验证房间应答、播放缓冲和取消。自由构筑草稿按预组隔离，导入失败须保留原稿，不改写故事或内容包。
- 每次调整功能同时核对[保留清单](docs/DESIGN_CONTINUITY.md)，更新入口、已验行为和未完成部分。不得以原版测试代替新工程验证。不写旧档兼容层，不回退旧入口。

## 内容、身份与表现

- [星辉城](content/projects/starcity/)按 data、scripts、art 分开。每位角色、每副预组和每个场景各自一份源文件。静态数据与带键文案使用 ERC，可替换规则使用 ERS，对话使用 ERK，OCG 效果 Lua 独立装载。原文集中在 `data/text/`，使用命名占位符和稳定 ID，禁止解析翻译文本执行动作。语言包约定见 [localization](content/localization/)。
- [住民扩展](content/mods/README.md)以 `mod.ers` 为入口。清单只读受支持的字面量，配置使用生成绑定，外部规则使用零内置库与 EraSandboxLimits，禁止 os、io、debug、package 和规避 ERA223 限制。新增声明时覆盖缺字段、冲突、坏路径、越界和刷新失败。不要假定旧版 Mod 接口已经迁入。
- 默认名「决斗者」。独立角色与 NPC、值班立绘、AI 席位分开，保留自定义姓名，浏览档案不改变当前角色。性别仅支持 male、female、futanari、genderless。怪兽默认为 genderless，只能按明确的卡片声明覆盖。默认开局保留涂山引导、龙宫为可选包，宿敌和故事初始分配独立。无内购，公共技能、D 轮、开店与季度 WC 不依赖学籍。
- 同一套原创浅蓝视觉，主色 #ADD8E6，深蓝标题、高对比正文、斜切装饰、重要反馈用黄色。全屏按 1600 × 900、canvas_items、expand 和安全区重排，验证竖屏和超宽。触摸横拖与点击分开，最上层弹窗独占输入，关闭恢复焦点。保留原生输入框与 IME，全局快捷键不可吞字。亮暗主题、手柄和 200% 字号的目标按[原设计约定](legacy/egopro/AGENTS.md)分别验收。
- 自有代码与说明采用 [AGPL-3.0-or-later](LICENSE)。核对[第三方条款](THIRD_PARTY_NOTICES.md)及 notices。只用项目已有授权或原创素材，示例卡号段从 90000001 起。外部卡库只读，不与存档混表。禁止把本机参考工程、无分发权的卡库、卡片脚本、图像、音频、立绘、商标、文本和个人进度打包。角色立绘沿用 NAI 5 优先。

## 验证

任何 C# 或项目引用变更从仓库根执行 `dotnet build EgoPro.slnx -m:1` 与 `dotnet test EgoPro.slnx --no-build -m:1`。执行 `python -X utf8 tools/check_structure.py`，修改内容后执行 `dotnet run --project apps/workbench`。界面与对战改动使用 [tools/verify.ps1](tools/verify.ps1) 的隔离流程，详见[测试指南](docs/TESTING.md)。手工调试设置独立的 EGOPRO_GAME_SLOTS，禁止读取用户存档。导出后检查 PCK、原生库及真实对局。修改文档、路径或引用后检查链接、脚本、技能与测试。
