# EgoPro 协作指南

先读[可运行入口](README.md)、[模块边界](docs/ARCHITECTURE.md)和[设计保留清单](docs/DESIGN_CONTINUITY.md)。按旧版可观察行为重写功能，先查最后的实际源码与测试，优先保留人物、玩法、界面分区、操作后果和反馈。规划与待验收项在[路线图](docs/ROADMAP.md)。[改造前工程与协作说明](legacy/egopro/AGENTS.md)供核对，勿修改归档或将其设为运行时依赖。

## 工程与工作方式

- 根解决方案为 [EgoPro.slnx](EgoPro.slnx)。游戏、独立对战、工作台分别在 `apps/game`、`apps/headless`、`apps/workbench`。开启 Godot 4.7.2 .NET 时选择 `apps/game/project.godot`。单一职责、可读性优先。按行为和依赖拆文件，避免大型回调集合和跨页共享可变状态。
- [egopro-dev](.agents/skills/egopro-dev/SKILL.md)适用于宿主和测试。[egopro-mod](.agents/skills/egopro-mod/SKILL.md)适用于新版住民包。[erascript](.agents/skills/erascript/SKILL.md)给出语言与宿主差异。修改搭档、双打或角色互动前核对[三作设计](legacy/egopro/docs/TAG_FORCE_DESIGN.md)。文档以简体中文为主，保留准确技术名词和稳定标识。
- 修改页面在 `apps/game/features/<领域>/<页面>/` 组合小型 GDScript 和 TSCN。镜头、渲染、动画、音频、焦点和输入归前端。只保存临时视图状态。可复用组件在 `modules/egogui/godot/`，禁止依赖页面。不要手改或提交 `apps/game/generated/`。
- C# 桥接在 `apps/game/bridge/`。节点遵循 `public partial class <Name> : Node`、PascalCase 生命周期和 Godot 信号约定。主线程传意图、发视图状态、消费隔离的后台队列。退出时取消后台任务和解除订阅。视图不得访问 SQLite、native、OCG 规则、存档或交易逻辑。
- 领域代码在 `modules/`，仅 .NET 10、C# 14、可空引用类型，不引用 Godot。大厅负责模式与偏好，故事负责流程，世界校验行动，档案模块负责原子写入。居民模拟独立。Arch 仅留在 [labs/arch](labs/arch/)，不得直接将实体句柄存档。
- 同级 EraScript、YGOProSharp 单向引用，不为 EgoPro 修改上游。OCG 只经 YGOProSharp 的契约、Core、Protocol、Server、WindBot、AgentBridge、EgoOcg 与各 NativeApi/Native 项目接入。禁止在客户端引用 Cli、Web、Persistence、Mcp 或直接调用 ocgapi.h。每场固定一个核心，按席位隔离私有信息。默认观战只读公开帧。仅显式开启的本地 AI 明牌房间可用 `WatchLocalAsync` 获取随帧冻结的手牌，禁止把手牌写入 `SpectatorFrame`、故障或战报。真人单打复验当前询问、回复票据、智能时点与按实例区分的发动记录。核对演出顺序时以公开连锁、场格和移动原因为准，不从前后卡数猜测破坏。按 `ChainId` 和 `Link` 跟踪同一环，只用当时公开的卡面。普通攻击以宣言、交锋、伤害和实际移动分别驱动。改动攻击时用 `-PlayDuel -Shots 37-aim,37-strike,37-direct` 复验取消、同名场选、镜头与攻守双方归位和直攻。需要核对音画时用 `37-motion`，LP 归零演出只读 `DuelCue.Depleted`，不能据此提前宣布胜负。改动逐段演出时用 `-PlayDuel -Shots 25-step` 验证暂停、查卡、战报和单步推进不代答。多环另用 `-PlayDuel -Shots 25-chain` 核对处理环、受影响环和实际生效的结果。控制权转移用 `-PlayDuel -Shots 25-control` 复验换边、查卡与归还。录像回放另行验收。
- 素材合计只在当前会话和询问上预览，固定素材不随可选项重复提交。变更同调流程时用[星钢实机检查](docs/TESTING.md#操作与断言)复验撤回和落场。多效果连锁按环号和可核对的效果编号回看，区分发动无效和效果无效。
- [搭档双打](modules/duel/README.md#搭档双打)区分独立、共享、接管、智能保护。只向获准的玩家开放 A2 手牌。A1、A2 共用单调票据，退票只由原应答者重选。变更持牌席或手牌交互时用 `-PlayDuel -Shots 26-handoff,26-return` 核对 A1 → A2 → A1。修改卡片 Lua 时复核 `set_keeps_field(true)`、固定费用 `set_activation_lp_cost(...)` 或半数费用 `set_activation_lp_half(true)`，不能用翻译文本判断安全性。用 `-PlayDuel -Shots 26-cost,26-number,26-cost-low` 核对多轮换手、实际支付和独立选数。多张提议按候选序号和场格整体校验，查看场面、查卡和改选均不能暗中同意提议。
- [街区练习桌](modules/story/StreetTable.cs)从故事档取得宿敌牌组。只接受当前真人席的完整终场，借组不写入个人牌组。借组与自组首胜分开，只有借组随首胜赠包。修改借组或结算时用 `-PlayDuel -Shots 27-challenge,27-result,27-return` 验证试抽、离场、重新开局和读档，另核对[首胜和重试](tests/EgoPro.Journey.Tests/BorrowedMatchTests.cs)。
- [故事构筑](modules/decks/README.md#故事构筑)只认角色初始牌和拆封所得，三区合并计数。从卡店返回保留草稿。用 `-PlayDuel -Shots 29-personal,29-return,29-replay` 验证缺卡拦截、补卡、保存、自组实战和读档。[最近一场回放](modules/duel/README.md#练习桌公开回放)只记观察者盘面，战果保存后写入，读取失败不能重发奖励。
- [卡店](modules/story/BoosterCounter.cs)区分购买存放、购买即拆与库存拆封。库存、余额和最近一包收据同次提交，揭示与重播只读。修改报价、抽取或收据时用 `-Rendered -Shots 28-shop,28-open,28-all` 检查取消、拆封、翻页与回看，另核对[重复卡与写入失败](tests/EgoPro.Journey.Tests/PackInventoryTests.cs)。
- 角色决斗口上见[决斗 ERK](modules/content/README.md)。按本人和事件取句，纯对白自然结束即有效。只按公开抽卡阶段和确认发动触发，双打识别真实持牌席，禁止用 WindBot 提交操作时的聊天替代确认事件。
- [自由构筑](modules/decks/README.md)按卡组隔离草稿，试战传只读快照，预组与故事配方各自独立。个人 YDK、收藏及搜索记录仅经档案模块写入隔离目录。外部禁限表仅按草稿选用，切表不得删卡。修改牌盒或配方浏览时用 `-Rendered -Shots 01e-library,01e-recipes,01e-clients` 单独核对新建、来源筛选、Mod 清单名称、同名牌组、编辑返回和客户端封面。大厅按每个文件列出已确认客户端的普通 YDK 和 WindBot 预组，独立草稿不覆盖新建槽，不按构筑跨来源去重。真实目录检查用 `EGOPRO_CDB_SAMPLE=all` 配合 `-Rendered -Shots 01e-library-live`，只记汇总。改动[本地卡库](modules/decks/README.md#本地卡库)时用 `-Rendered -Shots 01e-cdb` 检查只读加载、查卡、仅副卡含外部卡时的确认和撤销恢复。改动本地卡图队列后另用 `-Rendered -Shots 01e-cdb-art,01e-cdb-grid` 核对连续滚动、切换视图时的定位和缓存上限。改动来源入口或右栏组卡时加 `01e-cdb-sources,01e-cdb-order,01e-cdb-pool,01e-clients`。电脑端三个客户端目录独立，Android 仅列 YGOProMobile。来源排序和自定义目录经玩家确认后才能自动导入，真实卡库检查不留卡图。默认卡池合并内置、Mod 和确认后的本机卡库，用 `01e-merged` 核对。外部效果仅允许在玩家逐局确认可信桌面客户端后，用于自由决斗真人单打和双打、工坊真人单打、街区练习桌自组挑战、混编 AI 观战或 YGOPro2 专属 AI 观战。按同一客户端校验数据并冻结脚本，禁止从配方取脚本路径。「自组 → 编辑卡组」可把本体卡和本地卡混编存入角色档。只保存分区、封面编号与必要的构筑规则，不复制卡文、卡图、路径或脚本，不增加开包库存。缺库保留原位，恢复时复验。自由决斗按有序席位绑定单局授权，允许跨来源选组，双方主卡与额外所需的外部卡必须由一个可信安装提供。用 `-Rendered -Shots 01e-library,01e-clients,35-select,35-lineup` 复验卡库管理、选组和取消，真实开局用 `35-free`。改动混编观战与自由决斗共用的选组目录时，按[混编观战](docs/TESTING.md#混编观战)检查 `36-picker,36-watch` 和单独的 `36-mixed`。手动取景用 `01e-cdb-art,01e-cdb-window`，离场演出用 `25-step,25-route`。其他房间不加载外部脚本。实机验证见[本地试战](docs/TESTING.md#本地试战)。改动工坊手柄或卡池复用时以 `-Rendered -Shots 01e-pad,01e-scale,01e-rules` 检查滚动、筛选和徽标。改动工坊到对局的流程时，先用 `-PlayDuel` 复验对应入口。仅影响界面布局或观战时再分别选用 `-Rendered` 或 `-WatchAi`。
- [YGOPro2 观战](docs/TESTING.md#ygopro2-观战)只从同一安装选取全部席位。换源和离场清理目录及图像队列，再战需重新确认，禁止混用包内卡、其他安装或个人混编配方。
- [3D 牌桌](apps/game/features/duel/spatial/)使用 Phantom Camera 运行时。渲染、命中和演出落点以实际 Camera3D 投影为准，三个视角共用询问和选中状态。改动镜头或侧栏用 `-PlayDuel -Shots 33-3d,25-flat` 检查场格与票据，另用 `-WatchAi -Shots 32-watch,32-enter,33-watch` 核对已播放战报与暂停中的登场。
- 观战按大厅席位区分同名角色和重复卡组。用 Start 与 TagSwap 追踪持牌席，已归一的 LP、队伍和胜负只读一次。单独更新明牌手牌时不增加公开序号、不重播口上或演出。改动观战逐段播放时用 `-WatchAi -Shots 32-watch` 核对查卡、单步停留和终场 LP。分别验证房间应答、播放缓冲和取消。手动暂停只停播放，系统挂起才扣除对局监测用时。改动故障处理时用[断线演练](docs/TESTING.md#断线与再战)复核待答席、看牌弹窗与新局票据。自由构筑草稿按预组隔离，导入失败须保留原稿，不改写故事或内容包。
- 每次调整功能同时核对[保留清单](docs/DESIGN_CONTINUITY.md)，更新入口、已验行为和未完成部分。不得以原版测试代替新工程验证。不写旧档兼容层，不回退旧入口。

## 内容、身份与表现

- [星辉城](content/projects/starcity/)按 data、scripts、art 分开。每位角色、每副预组和每个场景各自一份源文件。静态数据与界面标签使用 ERC，可替换规则使用 ERS，台词使用 ERK，OCG 效果 Lua 独立装载。操作提示放在 `data/text/`，跨场景台词放在 `scripts/text/`，问候、题词和回信末句放在对应场景的 `@TEXT` 段。使用命名占位符和稳定 ID，禁止解析翻译文本执行动作。语言包约定见 [localization](content/localization/)。
- [住民扩展](content/mods/README.md)以 `mod.ers` 为入口。清单只读受支持的字面量，配置使用生成绑定，外部规则使用零内置库与 EraSandboxLimits，禁止 os、io、debug、package 和规避 ERA223 限制。新增声明时覆盖缺字段、冲突、坏路径、越界和刷新失败。不要假定旧版 Mod 接口已经迁入。
- 默认名「决斗者」。独立角色与 NPC、值班立绘、AI 席位分开，保留自定义姓名，浏览档案不改变当前角色。性别仅支持 male、female、futanari、genderless。怪兽默认为 genderless，只能按明确的卡片声明覆盖。默认开局保留涂山引导、龙宫为可选包，宿敌和故事初始分配独立。无内购，公共技能、D 轮、开店与季度 WC 不依赖学籍。
- [EgoGUI 主题](modules/egogui/godot/palette.gd)由 [ERC](modules/content/README.md#界面主题) 提供三色。新页面按表面选字色，保留卡种、队伍和警告含义。备战主按钮在普通、聚焦及悬停态共用按底色选取的前景色，随 `35-lineup` 追加 `35-start,35-hover` 检查。修改配色或偏好时用 `-Rendered -Shots 34-theme` 检查预览、取消、重载与恢复默认。默认原创浅蓝视觉，主色 #ADD8E6，深蓝标题、高对比正文、斜切装饰、重要反馈用黄色。全屏按 1600 × 900、canvas_items、expand 和安全区重排，验证竖屏和超宽。触摸横拖与点击分开，最上层弹窗独占输入，关闭恢复焦点。保留原生输入框与 IME，全局快捷键不可吞字。亮暗主题、手柄和 200% 字号的目标按[原设计约定](legacy/egopro/AGENTS.md)分别验收。
- 自有代码与说明采用 [AGPL-3.0-or-later](LICENSE)。核对[第三方条款](THIRD_PARTY_NOTICES.md)及 notices。只用项目已有授权或原创素材，示例卡号段从 90000001 起。外部卡库只读，不与存档混表。禁止把本机参考工程、无分发权的卡库、卡片脚本、图像、音频、立绘、商标、文本和个人进度打包。角色立绘沿用 NAI 5 优先。

## 验证

- 先验证本次新增或修复的行为，优先指定用例或最短实机路径。再按直接影响补测，失败时先复跑失败项。上文各项检查按改动选用，避免重复构建、重复运行通过的检查或按清单逐项全跑。
- C# 用 `dotnet test <测试项目> -m:1 --filter "FullyQualifiedName~<类名或方法名>"`，只改客户端可单独构建游戏项目。仅在发布验收、广泛影响多个模块且难以定界、定向排查无法定位的跨模块故障或用户明确要求时全测。全测前说明原因。
- 界面和对战按[测试指南](docs/TESTING.md)选用 [tools/verify.ps1](tools/verify.ps1) 的隔离流程。手工调试设置独立的 EGOPRO_GAME_SLOTS，禁止读取用户存档。结构或引用变更运行 `python -X utf8 tools/check_structure.py`，内容改动选工作台对应检查，文档和工具改动只核对相关链接、语法和行为。[发布预览版](docs/TESTING.md#发布预览版)用 `-ExportWindows -WatchAi -ExportAndroid`，复验 PCK、原生库及真实对局。Android 只发布签名和对齐通过的 APK。
