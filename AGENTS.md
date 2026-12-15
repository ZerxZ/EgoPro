# EgoPro 协作指南

先读[可运行入口](README.md)、[模块边界](docs/ARCHITECTURE.md)和[设计保留清单](docs/DESIGN_CONTINUITY.md)。按旧版可观察行为重写功能，先查最后的实际源码与测试，优先保留人物、玩法、界面分区、操作后果和反馈。规划与待验收项在[路线图](docs/ROADMAP.md)。[改造前工程与协作说明](legacy/egopro/AGENTS.md)供核对，勿修改归档或将其设为运行时依赖。

## 工程与工作方式

- 根解决方案为 [EgoPro.slnx](EgoPro.slnx)。游戏、独立对战、工作台分别在 `apps/game`、`apps/headless`、`apps/workbench`。开启 Godot 4.7.2 .NET 时选择 `apps/game/project.godot`。单一职责、可读性优先。按行为和依赖拆文件，避免大型回调集合和跨页共享可变状态。
- [egopro-dev](.agents/skills/egopro-dev/SKILL.md)适用于宿主和测试。[egopro-mod](.agents/skills/egopro-mod/SKILL.md)适用于新版住民包。[erascript](.agents/skills/erascript/SKILL.md)给出语言与宿主差异。修改搭档、双打或角色互动前核对[三作设计](legacy/egopro/docs/TAG_FORCE_DESIGN.md)。文档以简体中文为主，保留准确技术名词和稳定标识。
- 修改页面在 `apps/game/features/<领域>/<页面>/` 组合小型 GDScript 和 TSCN。镜头、渲染、动画、音频、焦点和输入归前端。只保存临时视图状态。可复用组件在 `modules/egogui/godot/`，禁止依赖页面。不要手改或提交 `apps/game/generated/`。
- C# 桥接在 `apps/game/bridge/`。节点遵循 `public partial class <Name> : Node`、PascalCase 生命周期和 Godot 信号约定。主线程传意图、发视图状态、消费隔离的后台队列。退出时取消后台任务和解除订阅。视图不得访问 SQLite、native、OCG 规则、存档或交易逻辑。
- 领域代码在 `modules/`，仅 .NET 10、C# 14、可空引用类型，不引用 Godot。大厅负责模式与偏好，故事负责流程，世界校验行动，档案模块负责原子写入。居民模拟独立。Arch 仅留在 [labs/arch](labs/arch/)，不得直接将实体句柄存档。
- 同级 EraScript、YGOProSharp 单向引用，不为 EgoPro 修改上游。OCG 只经 YGOProSharp 的契约、Core、Protocol、Server、WindBot、AgentBridge、EgoOcg 与各 NativeApi/Native 项目接入。禁止在客户端引用 Cli、Web、Persistence、Mcp 或直接调用 ocgapi.h。每场固定一个核心，按席位隔离私有信息。默认观战只读公开帧。仅显式开启的本地 AI 明牌房间可用 `WatchLocalAsync` 获取随帧冻结的手牌，禁止把手牌写入 `SpectatorFrame`、故障或战报。真人单打复验当前询问、回复票据、智能时点与按实例区分的发动记录。核对演出顺序时以公开连锁、场格和移动原因为准，不从前后卡数猜测破坏。按 `ChainId` 和 `Link` 跟踪同一环，只用当时公开的卡面。改动逐段演出时用 `-PlayDuel -Shots 25-step` 验证暂停、查卡、战报和单步推进不代答。多环另用 `-PlayDuel -Shots 25-chain` 核对处理环、受影响环和实际生效的结果。控制权转移用 `-PlayDuel -Shots 25-control` 复验换边、查卡与归还。录像回放另行验收。
- 素材合计只在当前会话和询问上预览，固定素材不随可选项重复提交。变更同调流程时用[星钢实机检查](docs/TESTING.md#操作与断言)复验撤回和落场。多效果连锁按环号和可核对的效果编号回看，区分发动无效和效果无效。
- [搭档双打](modules/duel/README.md#搭档双打)区分独立、共享、接管、智能保护。只向获准的玩家开放 A2 手牌。A1、A2 共用单调票据，退票只由原应答者重选。变更持牌席或手牌交互时用 `-PlayDuel -Shots 26-handoff,26-return` 核对 A1 → A2 → A1。修改卡片 Lua 时复核 `set_keeps_field(true)`、固定费用 `set_activation_lp_cost(...)` 或半数费用 `set_activation_lp_half(true)`，不能用翻译文本判断安全性。用 `-PlayDuel -Shots 26-cost,26-number,26-cost-low` 核对多轮换手、实际支付和独立选数。多张提议按候选序号和场格整体校验，查看场面、查卡和改选均不能暗中同意提议。
- 角色决斗口上见[决斗 ERK](modules/content/README.md)。按本人和事件取句，纯对白自然结束即有效。只按公开抽卡阶段和确认发动触发，双打识别真实持牌席，禁止用 WindBot 提交操作时的聊天替代确认事件。
- [自由构筑](modules/decks/README.md)按卡组隔离草稿，试战传只读快照，预组与故事配方各自独立。个人 YDK、收藏及搜索记录仅经档案模块写入隔离目录。外部禁限表仅按草稿选用，切表不得删卡。改动[本地卡库](modules/decks/README.md#本地卡库)时用 `-Rendered -Shots 01e-cdb` 检查只读加载、查卡、仅副卡含外部卡的拦截和撤销恢复。改动本地卡图队列后另用 `-Rendered -Shots 01e-cdb-art,01e-cdb-grid` 核对连续滚动、切换视图时的定位和缓存上限。改动来源入口或右栏组卡时加 `01e-cdb-sources,01e-cdb-order,01e-cdb-pool`。电脑端三个客户端目录独立，Android 仅列 YGOProMobile。来源排序和自定义目录经玩家确认后才能自动导入，真实卡库检查不留卡图。不得把外部卡或脚本装进原生房间。改动卡池复用时以 `-Rendered -Shots 01e-scale,01e-rules` 检查滚动、筛选和徽标。修改工坊到原生对局的流程时，用 `-Rendered -PlayDuel -WatchAi` 复验，覆盖保存、重载、换视角和观战遮蔽。
- 观战按大厅席位区分同名角色和重复卡组。用 Start 与 TagSwap 追踪持牌席，已归一的 LP、队伍和胜负只读一次。单独更新明牌手牌时不增加公开序号、不重播口上。分别验证房间应答、播放缓冲和取消。手动暂停只停播放，系统挂起才扣除对局监测用时。改动故障处理时用[断线演练](docs/TESTING.md#断线与再战)复核待答席、看牌弹窗与新局票据。自由构筑草稿按预组隔离，导入失败须保留原稿，不改写故事或内容包。
- 每次调整功能同时核对[保留清单](docs/DESIGN_CONTINUITY.md)，更新入口、已验行为和未完成部分。不得以原版测试代替新工程验证。不写旧档兼容层，不回退旧入口。

## 内容、身份与表现

- [星辉城](content/projects/starcity/)按 data、scripts、art 分开。每位角色、每副预组和每个场景各自一份源文件。静态数据与界面标签使用 ERC，可替换规则使用 ERS，台词使用 ERK，OCG 效果 Lua 独立装载。操作提示放在 `data/text/`，跨场景台词放在 `scripts/text/`，问候、题词和回信末句放在对应场景的 `@TEXT` 段。使用命名占位符和稳定 ID，禁止解析翻译文本执行动作。语言包约定见 [localization](content/localization/)。
- [住民扩展](content/mods/README.md)以 `mod.ers` 为入口。清单只读受支持的字面量，配置使用生成绑定，外部规则使用零内置库与 EraSandboxLimits，禁止 os、io、debug、package 和规避 ERA223 限制。新增声明时覆盖缺字段、冲突、坏路径、越界和刷新失败。不要假定旧版 Mod 接口已经迁入。
- 默认名「决斗者」。独立角色与 NPC、值班立绘、AI 席位分开，保留自定义姓名，浏览档案不改变当前角色。性别仅支持 male、female、futanari、genderless。怪兽默认为 genderless，只能按明确的卡片声明覆盖。默认开局保留涂山引导、龙宫为可选包，宿敌和故事初始分配独立。无内购，公共技能、D 轮、开店与季度 WC 不依赖学籍。
- 同一套原创浅蓝视觉，主色 #ADD8E6，深蓝标题、高对比正文、斜切装饰、重要反馈用黄色。全屏按 1600 × 900、canvas_items、expand 和安全区重排，验证竖屏和超宽。触摸横拖与点击分开，最上层弹窗独占输入，关闭恢复焦点。保留原生输入框与 IME，全局快捷键不可吞字。亮暗主题、手柄和 200% 字号的目标按[原设计约定](legacy/egopro/AGENTS.md)分别验收。
- 自有代码与说明采用 [AGPL-3.0-or-later](LICENSE)。核对[第三方条款](THIRD_PARTY_NOTICES.md)及 notices。只用项目已有授权或原创素材，示例卡号段从 90000001 起。外部卡库只读，不与存档混表。禁止把本机参考工程、无分发权的卡库、卡片脚本、图像、音频、立绘、商标、文本和个人进度打包。角色立绘沿用 NAI 5 优先。

## 验证

任何 C# 或项目引用变更从仓库根执行 `dotnet build EgoPro.slnx -m:1` 与 `dotnet test EgoPro.slnx --no-build -m:1`。执行 `python -X utf8 tools/check_structure.py`，修改内容后执行 `dotnet run --project apps/workbench`。界面与对战改动使用 [tools/verify.ps1](tools/verify.ps1) 的隔离流程，详见[测试指南](docs/TESTING.md)。手工调试设置独立的 EGOPRO_GAME_SLOTS，禁止读取用户存档。导出后检查 PCK、原生库及真实对局。修改文档、路径或引用后检查链接、脚本、技能与测试。
