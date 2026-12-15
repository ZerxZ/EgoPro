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
│   ├── duel/           卡库装配、房间、席位询问、观战与搭档保护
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
│   │   ├── data/       .erc 原始配置、界面标签与操作说明
│   │   ├── scripts/    .ers 规则、text/*.erk 界面台词、scenes/*.erk 剧情与角色台词、duel/*.erk 口上、cards/ 原生 Lua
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
| 真人单打与本地搭档双打 | [备战](../apps/game/features/duel/prep/) → [牌桌](../apps/game/features/duel/match/) → [席位队列](../apps/game/bridge/PlayerFeed.cs) | [真人席位](../modules/duel/Room/PlayerSeat.cs) | [真人席位测试](../tests/EgoPro.Duel.Tests/PlayerSeatTests.cs) |
| 决斗口上 | [沙箱编译](../modules/content/Dialogue/DuelDialogueCompiler.cs) → [台词轮换与特写](../apps/game/features/duel/speech/) | [角色 ERK](../content/projects/starcity/scripts/duel/)和[观战发言席位](../modules/duel/Protocol/SpectatorTrace.cs) | [内容约定](../modules/content/README.md) |
| 剧情与大厅对白 | [编译片段](../modules/content/Dialogue/StoryPresentation.cs) → [替换称呼与保护活动结算](../modules/story/Reading.cs) → [按句播放](../apps/game/features/story/dialogue/playback.gd)与[已读台词](../apps/game/features/story/dialogue/history.gd) | [开局剧本](../content/projects/starcity/scripts/scenes/intro.erk)每行占一个剧情序号，句内停顿不翻页 | [内容约定](../modules/content/README.md) |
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

[本次会话的卡表](../modules/lobby/WorkshopTables.cs)从档案模块的只读文件和玩家主动粘贴的文本建立。草稿选表只更新版本和[禁限校验](../modules/decks/DraftLimits.cs)，不改动原稿和撤销栈。外部规则不写入内容包或档案。[禁限窗口](../apps/game/features/decks/workshop/limit_list.gd)独立筛选、分页和检视，按卡号保留未知项。

[本地卡库](../modules/decks/README.md#本地卡库)与原生房间的卡片目录分开。[桥接](../apps/game/bridge/LocalCardMount.cs)首次进入工坊读取[本机偏好](../modules/profiles/Storage/LocalSourcePreferences.cs)，首次配置须由玩家确认。桌面三个客户端各自可覆盖根目录，Android 仅列 YGOProMobile。两端分文件保存来源标识、顺序、开关与路径或授权 URI。自定义来源与预置项统一排序。

[只读合并](../modules/duel/Cards/LocalCardCollection.cs)按来源顺序保留首份卡文，按卡号记录可补图的来源。[桌面解析](../modules/duel/Cards/LocalCardSource.cs)逐段复验本机路径。[安卓桥接](../apps/game/bridge/AndroidCardStorage.cs)通过 Godot SAF 访问授权目录或单个文档，不把 URI 转成本机路径。SQLite 从内存只读加载，图库按需从散图或[可定位 ZIP](../modules/duel/Cards/LocalCardArchive.cs)读取。校验页面与草稿版本后才接收结果，离页取消未完成的任务。切换前校验各份草稿、原始快照与历史，无法安全切换时将生效时间延后至下次启动。右栏和独立浏览器各自保留筛选条件，通过[查询窗口](../apps/game/features/decks/workshop/local_results.gd)按可见行取数。宿主每批返回至多 12 张，滚动时释放越界批次。两处按编号共用[卡图队列](../apps/game/bridge/WorkshopArtQueue.cs)。不挂外部 Lua。路径仅存本机来源偏好，卡文仅在内存中使用。角色档案、战报和发布资源不包含这些数据。

[本地卡图队列](../apps/game/bridge/WorkshopArtQueue.cs)按页面版本校验，只接受当前库中的卡号。两个后台任务独立读盘、解码和缩图，主线程每帧最多上传两张纹理。[工坊](../apps/game/features/decks/workshop/local_art_stream.gd)只对存活的卡位保留待取图请求，按最近使用顺序缓存至多 36 张缩图，牌盘正在使用的纹理独立持有。原图只随详情保留。离页发出取消，销毁宿主前收回剩余任务。

[关联索引](../modules/cards/CardCatalog.cs)按加载的声明建立，工坊只查询当前选卡的关联编号。[虚拟卡池](../apps/game/features/decks/workshop/virtual_card_grid.gd)按可见行和上下缓冲行复用卡位，搜索和排序在数据上执行。手势按下时记录卡号、位置与卡位绑定版本。纵滑后释放卡位引用，点击与拖动遇到换牌则取消。

## 对局状态的归属

[素材预览](../apps/game/bridge/BackendBridge.Duel.cs)按页面版本、局号和询问票据读取当前真人席的不可变询问。只在载入、选取和撤回时计算[可达合计与下一张候选](../modules/duel/Protocol/MaterialSums.cs)。客户端用结果同步卡窗和牌桌的高亮，不保存协议包。预览不消耗票据，实际应答再经 [PlayerConnection](../modules/duel/Protocol/PlayerConnection.cs) 复核。观众没有此入口。

[阵容](../modules/lobby/ArenaRoster.cs)固定大厅席序及显示身份。房间只接收各席的卡组 ID，两个席位使用同一配方也各自建立连接。[轮换](../modules/duel/Protocol/TurnOrder.cs)根据核心事件跟踪行动者。[房间进度](../modules/duel/Protocol/RoomProgress.cs)只发布等待席位和耗时等元数据，行动者和应答者可以不同。

[播放缓冲](../apps/game/bridge/ArenaPlayback.cs)按局隔离公开帧。仅开启本地明牌时，授权连接才采集[独立手牌快照](../modules/duel/Protocol/LocalHands.cs)，与对应播放事件一起出队。[观战投影](../modules/duel/Protocol/WatchProjection.cs)独立比较公开序号与不可变手牌快照。单独的洗手刷新不发送公开帧，不重复触发口上。[看牌映射](../apps/game/bridge/ScoutPresenter.cs)按已播放的席位读取，开局配方在打开窗口时单独提供。公开帧、故障和结果均不携带手牌。手动暂停只停止消费，后台继续推进，正常终场排在最后一帧之后。系统挂起与恢复通知由桥接节点传给[对局时钟](../apps/game/bridge/MatchClock.cs)。原生房间和观战超时检查共用扣除挂起时长的单调时间，恢复时保留此前已经等待的时长。故障立即保留最后的公开盘面，跳过积压，返回大厅先切断读取再异步取消。真人询问继续走独立的 [PlayerFeed](../apps/game/bridge/PlayerFeed.cs)。

本地双打在[房间](../modules/duel/Room/SpectatorRoom.cs)开局时为 A2 选择连接。接管模式使用独立真人席。智能保护由 [PartnerGuard](../modules/duel/Protocol/PartnerGuard.cs) 在客户端发出操作和核心收到回复之间分流，同一题只允许一个提交者。A2 的后续操作跟随实际改选，A1 提供唯一的一份共享演出。观察者、对手和牌堆顺序均不进入搭档查牌接口。

[场格跟踪](../modules/duel/Protocol/PartnerField.cs)只记录己方的占用位。手动审批通过 `PlayerFrame.Proposal` 传递有序候选索引，不能截取其中一项自动授权。[搭档确认窗](../apps/game/features/duel/match/partner_review.tscn)仅保留浏览进度，切换场面和查卡不会提交动作。[保护判断](../modules/duel/Protocol/PartnerPolicy.cs)对当前单一发动提议按同一快照的共享 LP 和 ERC 声明计算 `PlayerFrame.SharedCost`。固定和半数费用都只预估，扣费以 Lua 和核心消息为准。`SelectOption` 与 `AnnounceNumber` 直接交回玩家，答复仍传候选索引。只有确认且正在处理的环能为询问提供 `ResolvingEffect`，不得从卡文、上一张卡或未确认的费用推断来源。

真人局开始后，[收包适配](../modules/duel/Protocol/PlayerConnection.cs)由房间循环在关键协议消息处分段，避免一次上游更新跨过召唤和连锁。[席位](../modules/duel/Room/PlayerSeat.cs)在每段末尾投影一次，终场取走剩余事件。[过程记录](../modules/duel/Protocol/ResolutionTrace.cs)仅输出本席可见的动作、场格和数值，按帧取走一次。局内用 `ChainId` 和 `Link` 区分不同连锁的同一序号。只在确认发动后登记来源，费用可以先于确认到达。多环事件的 `Link` 表示展示对象，`ResolvingLink` 表示正在处理的环。两者不同时，[连锁演出](../apps/game/features/duel/match/chain_stage.gd)同时标出来源和被无效的环。`FinishedLinks` 仅保留当时已收到 `ChainSolved` 的正常环。`OpenChainId` 在整批播放完成后用于回收旧链。[公开场格](../modules/duel/Protocol/PublicFieldFaces.cs)按收包顺序冻结对象和攻击双方的明牌，未知时保留位置。同区域场卡跨队时由 Move 或 Swap 生成 `control`。`Side` 和 `Slot` 记录原格，`DestinationSide` 和 `TargetSlot` 记录落格。交换包的两个朝向对应两张原卡，先遮蔽里侧卡号，再在交给 AgentBridge 的数据中校正目的位置朝向。离场读取 Move 的原因与目的方，静态场面与累计发动历史都不用于推测破坏原因。真人界面在[演出](../apps/game/features/duel/match/resolution.gd)完成后展示新快照并开放下一张票据。逐步模式只控制本地演出，查看战报不提前展示本批后续事件。真人和观战在实际消费 `NewTurn` 后等同一回合的 `NewPhase` 再显示阶段，详见[阶段跟踪](../modules/duel/Protocol/TurnPhase.cs)。阶段未明时保留必要询问和终场，阶段名留空。搭档换手时按本地持牌席切换手牌，清除上一席的输入与查卡状态。真人席在 Start 后将断开通知和数据按序入队，先交付已收到的伤害和终场。观战没有该私有队列。[观战连接](../modules/duel/Protocol/ObserverTransport.cs)将断开通知排在先前收到的口上、胜负与终场消息之后，提前断线仍按故障处理。[真人输入](../modules/duel/Room/PlayerInput.cs)监听本局连接，关闭时唤醒正在等票据的 A1 或 A2，返回房间循环核对终场。不能替真人选项，也不能给真人思考时间设限。

提前断开由 `DuelDisconnectedException` 标识。[真人故障投影](../apps/game/bridge/PlayerFault.cs)只取最后已发布帧的公开场格、张数和席位，抹去己方里侧卡身份、数值与口上。首回合前没有可展示的场面。`ReadSeatFault` 独立于演出队列，撤销询问、搭档查看权限与积压帧。[中断页](../apps/game/features/duel/match/seat_failure.gd)替换操作页。观战暂停或看牌期间同样检查故障，关闭大图并收回明牌。再战创建新会话，旧票据失效。

两种模式共用[场区与命中测试](../apps/game/features/duel/match/field.gd)、[生命值栏](../apps/game/features/duel/match/life_plate.gd)、阶段和图片卡套。真人页按当前询问的席位、区域和位置显示[操作高亮](../apps/game/features/duel/match/action_light.gd)，提交时清除高亮与已选顺序。[真人投影](../apps/game/bridge/PlayerPresenter.cs)单独传递表示形式标识，卡面朝向不依赖翻译文案。[开局手势](../modules/duel/Protocol/PlayerBoard.cs)只从房间双方亮拳结果生成一次。[选牌目的](../modules/duel/Protocol/PromptLocations.cs)按白名单投影为文案键，重试保留，下一询问不继承。中央询问与横向选卡窗复用会话、票据和候选编号。客户端先交回复，再播放选择反馈。明牌入场、手牌移动和回合交接只暂停前端读帧，同帧的后续询问保留到演出结束。[真人演出时钟](../apps/game/features/duel/match/duel_tempo.gd)只缩放本局补间和显示等待，协议轮询和观战播放均独立。局内切速只写显示偏好，不重新建桌。效果段落的勾选只读取对局确认记录。斜视与俯视都采用 2D 投影。观战页没有回复入口，局内回复只由真人页提交。真人询问不把原始提示透传给前端。
