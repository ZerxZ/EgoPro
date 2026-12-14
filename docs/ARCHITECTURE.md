# 工程目录与依赖方向

从仓库根打开 [EgoPro.slnx](../EgoPro.slnx)。Godot 只打开 [apps/game/project.godot](../apps/game/project.godot)。[旧工程](../legacy/egopro/)保留原有内部结构，供追溯与对照测试。

```text
EgoPro/
├── apps/
│   ├── game/           Godot 客户端，独立 res:// 根
│   │   ├── bootstrap/  入口场景、路由、页面生命周期
│   │   ├── bridge/     Godot C# 信号、视图快照、包内文件读取
│   │   ├── features/   lobby、profiles、story、world、decks、duel 场景
│   │   ├── checks/     可执行的游戏操作检查
│   │   └── generated/  构建时生成，禁止手改，不入库
│   ├── headless/       原生对局与 AI 回归入口
│   └── workbench/      创作者检阅与预览入口
├── modules/            领域代码与可复用组件
│   ├── contracts/      跨模块需要的记录、枚举、错误类型
│   ├── content/        EraScript 绑定、沙箱、剧情编译、校验
│   ├── cards/          卡片目录、卡号和构筑合法性
│   ├── decks/          初始牌组分配、试手
│   ├── duel/           卡库装配、房间、席位询问和公开观战
│   ├── lobby/          标题、值班成员、当前角色与自由模式切换
│   ├── profiles/       决斗者身份及档案存储
│   ├── economy/        DP 收支与余额约束
│   ├── world/          当前世界会话、操作校验和落盘顺序
│   ├── story/          序章编排、阅读进度及用户意图
│   ├── simulation/     独立的居民日历、占用、租约投影
│   ├── egogui/godot/   共享页面、控件外观、背景与开局框架
│   └── authoring/      作者工具使用的诊断、查询与资源检查
├── content/
│   ├── projects/starcity/
│   │   ├── data/       .erc 原始配置和带键文案
│   │   ├── scripts/    .ers 规则、scenes/*.erk 对话、cards/ 原生 Lua
│   │   └── art/        cards/ 卡图和 scenes/ 场景、立绘
│   ├── mods/           随附住民包与装载约定
│   └── localization/   规划中的语言包约定
├── labs/arch/          Arch ECS 与普通 C# 模拟对照
├── tests/              按功能拆分的 .NET 回归工程
├── tools/              边界检查、构建、隔离测试、导出验收
├── docs/               当前目录说明、路线图、验证方法
└── legacy/egopro/      旧源码和旧文档，不进入新解决方案
```

## 从需求定位代码

| 要改的行为 | 入口与领域 | 数据、资源或依赖 | 检查 |
|---|---|---|---|
| 启动、返回、输入 | [入口](../apps/game/bootstrap/) → [页面](../apps/game/features/) → [桥接](../apps/game/bridge/) | [EgoGui](../modules/egogui/) | [真实场景](../apps/game/checks/prologue.gd) |
| 换人、会话与当前档案 | [大厅](../apps/game/features/lobby/) → [模式和偏好](../modules/lobby/) | [住民包](../content/mods/) | [大厅测试](../tests/EgoPro.Journey.Tests/LobbyTests.cs) |
| 查档、建档和行动 | [世界](../modules/world/) → [身份与存储](../modules/profiles/)、[余额](../modules/economy/) | [活动](../content/projects/starcity/data/activities/) | [世界测试](../tests/EgoPro.World.Tests/) |
| 选牌、宿敌和回信 | [故事](../modules/story/) → [卡组](../modules/decks/)、[卡片](../modules/cards/) | [发牌规则](../content/projects/starcity/scripts/deal.ers)、[剧情](../content/projects/starcity/scripts/scenes/) | [流程测试](../tests/EgoPro.Journey.Tests/) |
| 新的声明和脚本指令 | [内容读取](../modules/content/) → [共享契约](../modules/contracts/) | [星辉城](../content/projects/starcity/) | [沙箱和配置测试](../tests/EgoPro.Content.Tests/) |
| 卡面与检视 | [预览快照](../apps/game/bridge/CardPreview.cs) → [EgoGui 卡面](../modules/egogui/godot/cards/) | [卡片声明](../content/projects/starcity/data/cards/)、[显示偏好](../modules/lobby/DisplayPreferences.cs)、[缩放纹理](../modules/egogui/godot/cards/card_texture.gd)、[字体](../apps/game/fonts/) | [排版和底印](CARD_FRAMES.md) |
| 真人单打 | [备战](../apps/game/features/duel/prep/) → [牌桌](../apps/game/features/duel/match/) → [席位队列](../apps/game/bridge/PlayerFeed.cs) | [真人席位](../modules/duel/Room/PlayerSeat.cs) | [单打测试](../tests/EgoPro.Duel.Tests/PlayerSeatTests.cs) |
| AI 单打、四席双打 | [游戏观战](../apps/game/features/duel/arena/) 或 [无头入口](../apps/headless/) → [决斗](../modules/duel/) | [牌组](../content/projects/starcity/data/decks/)、[Lua](../content/projects/starcity/scripts/cards/) | [决斗测试](../tests/EgoPro.Duel.Tests/) |
| 自由构筑 | [编辑页](../apps/game/features/decks/workshop/) → [大厅草稿](../modules/lobby/FreeDecks.cs) → [配方与撤销](../modules/decks/README.md) | [卡池](../modules/cards/CardBook.cs)、[卡种顺序](../modules/cards/CardCatalog.cs)、[文案](../content/projects/starcity/data/text/workshop.erc) | [草稿测试](../tests/EgoPro.Journey.Tests/DeckDraftTests.cs)、[触摸与返回](../apps/game/checks/workshop_check.gd) |
| 角色与剧情检阅 | [工作台](../apps/workbench/) → [作者服务](../modules/authoring/) | 复用游戏的内容读取与卡表 | [工作台测试](../tests/EgoPro.Workbench.Tests/) |
| 住户、班次和预约 | [日历](../modules/simulation/) | 只用稳定 ID，正式游戏尚未引用 | [Arch 对照](../labs/arch/) |

## 边界

1. 三个应用可以分开构建。领域模块不能反向引用应用或测试。只有游戏宿主依赖 Godot。共享 UI 的源码位于 `modules/egogui/godot`，不得引用具体页面。页面之间通过 [路由](../apps/game/bootstrap/routes.gd) 切换。
2. 例如点击卡店代班时，页面发送活动 ID 和界面版本。故事流程负责打开对白，世界模块在完成后写入档案。活动的 DP 来自配置。取消、重复点击和旧页面迟到的命令不能越过这条路径。
3. [资源构建](../apps/game/Resources.targets)将共享脚本、星辉城和白名单 Mod 的脚本与美术复制到 `res://generated/`。当前游戏包内可运行大厅、序章和原生对战。无头入口直接读卡片、牌组与 Lua，工作台直接读项目源文件。三者不共享存档或运行状态。
4. 同级 EraScript 和 YGOProSharp 保持独立。前者只由卡片与内容模块直接引用，后者只由决斗模块引用。Arch 仅进实验工程。变更引用同时维护 [边界检查](../tools/check_structure.py) 和 [根解决方案](../EgoPro.slnx)。
5. 新系统在[路线图](ROADMAP.md)先注明所有者、输入、产出和验收场景，有首个可运行行为时再建项目。旧代码分行为迁入，禁止通过链接旧源码、搜索旧存档或回退旧入口来通过验收。

## 自由构筑与个人配方

[大厅卡组库](../modules/lobby/FreeDecks.cs)按预组或本地 ID 管理编辑器。页面与草稿各有版本号。每次编辑先校验快照，再提交历史。[文件存储](../modules/profiles/Storage/RecipeFiles.cs)在档案根的 `decks/` 下写入 YDK 和检索偏好。覆盖时先检查读取时的文件内容，冲突时保留磁盘和内存两份。热载前检查全部未保存草稿。

大厅、试手、备战与观战只接收有效自由牌组。工坊直接开局时 [FrontDesk](../modules/lobby/FrontDesk.cs) 另建试战快照，离开备战后释放，保留原稿和大厅选择。故事开局仍走剧情三选一。

## 对局状态的归属

[阵容](../modules/lobby/ArenaRoster.cs)固定大厅席序及显示身份。房间只接收各席的卡组 ID，两个席位使用同一配方也各自建立连接。[轮换](../modules/duel/Protocol/TurnOrder.cs)根据核心事件跟踪行动者。[房间进度](../modules/duel/Protocol/RoomProgress.cs)只发布等待席位和耗时等元数据，行动者和应答者可以不同。

[播放缓冲](../apps/game/bridge/ArenaPlayback.cs)按局隔离公开帧。暂停只停止消费，后台继续推进，正常终场排在最后一帧之后。故障立即保留最后的公开盘面，跳过积压，返回大厅先切断读取再异步取消。真人询问继续走独立的 [PlayerFeed](../apps/game/bridge/PlayerFeed.cs)。

两种模式共用[场区与命中测试](../apps/game/features/duel/match/field.gd)、阶段和图片卡套。斜视与俯视都采用 2D 投影。观战页只连接公开卡片的检视，局内回复仍由真人页提交。真人询问不把原始提示透传给前端。
