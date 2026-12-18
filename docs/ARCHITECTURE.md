# 工程目录与依赖方向

[导出预设](../apps/game/export_presets.cfg)区分 Windows x64、Android ARM64 和模拟器。[资源投影](../apps/game/Resources.targets)在发布时只保留目标平台的原生核心，剔除 WindBot 示例数据。决斗者牌组在内存传给 WindBot。真人和观战在交锋后检查紧邻的公开伤害，只向表现层提供 `FinalBlow` 标记。扣血和终局仍各用自己的协议消息。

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
│   │   └── art/        cards/ 卡图、scenes/ 场景与基础图、actors/ 造型与表情
│   ├── mods/           随附住民包与装载约定
│   └── localization/   各包语言资源与文本导出约定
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
| 街区借组、自组与结算 | [任务与借组](../modules/story/StreetTable.cs) → [真人席终场](../apps/game/bridge/BackendBridge.Duel.cs) → [世界结算](../modules/world/Progression/CampaignRules.cs) | [练习桌配置](../content/projects/starcity/data/challenges/sl_duel_1.erc) | [开局与重试](../tests/EgoPro.Journey.Tests/BorrowedMatchTests.cs)、[奖励与档案](../tests/EgoPro.Journey.Tests/ChallengeSettlementTests.cs) |
| 教学包与库存 | [报价](../modules/story/BoosterCounter.cs) → [抽取与库存](../modules/economy/BoosterShop.cs) → [同档提交](../modules/world/Campaign.cs) → [只读投影](../apps/game/bridge/BoosterPresenter.cs) | [卡包 ERC](../content/projects/starcity/data/boosters/starter_pack.erc) | [柜台](../tests/EgoPro.Journey.Tests/BoosterCounterTests.cs)、[库存与收据](../tests/EgoPro.Journey.Tests/PackInventoryTests.cs) |
| 选牌、宿敌和回信 | [故事](../modules/story/) → [卡组](../modules/decks/)、[卡片](../modules/cards/) | [发牌规则](../content/projects/starcity/scripts/deal.ers)、[剧情](../content/projects/starcity/scripts/scenes/) | [流程测试](../tests/EgoPro.Journey.Tests/) |
| 新的声明和脚本指令 | [内容读取](../modules/content/) → [共享契约](../modules/contracts/) | [星辉城](../content/projects/starcity/) | [沙箱和配置测试](../tests/EgoPro.Content.Tests/) |
| 卡面与检视 | [预览快照](../apps/game/bridge/CardPreview.cs) → [EgoGui 卡面](../modules/egogui/godot/cards/) | [卡片声明](../content/projects/starcity/data/cards/)、[显示偏好](../modules/lobby/DisplayPreferences.cs)、[缩放纹理](../modules/egogui/godot/cards/card_texture.gd)、[字体](../apps/game/fonts/) | [排版和底印](CARD_FRAMES.md) |
| 真人单打与本地搭档双打 | [备战](../apps/game/features/duel/prep/) → [牌桌](../apps/game/features/duel/match/) → [席位队列](../apps/game/bridge/PlayerFeed.cs) | [真人席位](../modules/duel/Room/PlayerSeat.cs) | [真人席位测试](../tests/EgoPro.Duel.Tests/PlayerSeatTests.cs) |
| 决斗口上 | [沙箱编译](../modules/content/Dialogue/DuelDialogueCompiler.cs) → [台词轮换与特写](../apps/game/features/duel/speech/) | [角色 ERK](../content/projects/starcity/scripts/duel/)和[观战发言席位](../modules/duel/Protocol/SpectatorTrace.cs) | [内容约定](../modules/content/README.md) |
| 剧情与大厅对白 | [编译片段](../modules/content/Dialogue/StoryPresentation.cs) → [替换称呼](../modules/story/Reading.cs)与[校验重读目标](../modules/story/Reading.History.cs) → [按句播放](../apps/game/features/story/dialogue/playback.gd)与[已读台词](../apps/game/features/story/dialogue/history.gd) | [开局剧本](../content/projects/starcity/scripts/scenes/intro.erk)每行占一个剧情序号，句内停顿不翻页 | [内容约定](../modules/content/README.md) |
| 剧情演出 | [预设与角色校验](../modules/content/Dialogue/StoryDirections.cs) → [视图数据](../apps/game/bridge/DialoguePresenter.cs) → [舞台](../apps/game/features/story/dialogue/stage.gd) | 同组动作并行，换拍终止旧轨。续读从场景和拍号重建背景、角色与镜头，已读仍按整句提交 | [开场演出](../modules/content/README.md) |
| 镜头与多人站位 | [资源检查](../modules/content/Dialogue/SceneResources.cs) → [续读构图](../modules/story/Reading.Stage.cs) → [视图映射](../apps/game/bridge/StagePresenter.cs) → [角色绘制](../apps/game/features/story/dialogue/stage_cast.gd) | 内容层按整组检查占位。空角色数组表示全员退场，省略表示沿用。客户端负责插值和窗口适配 | [双人片段](../content/projects/starcity/scripts/fragments/letter.erk) |
| 角色外观与转场 | [角色状态](../modules/content/Dialogue/StoryCast.cs) → [图片依赖](../modules/content/Dialogue/StoryArtwork.cs)与[表情回退](../modules/content/Dialogue/StoryPortraits.cs) → [绘制](../apps/game/features/story/dialogue/stage_cast.gd)与[背景转场](../apps/game/features/story/dialogue/stage_backdrop.gd) | 外观、表情、站位分别保留。立绘只从所属包选择。每个表情只传一张完整透明立绘的路径，同一语言目录优先选 WebP，兼容 PNG。[单人对白](../apps/game/features/story/dialogue/stage.gd)和[展柜顾客](../apps/game/features/world/booster/shop_window.gd)直接显示纹理，多人按站位分层。相邻同角色对白在原位叠化。换拍完成未结束的过渡 | [图片测试](../tests/EgoPro.Content.Tests/StoryAppearanceTests.cs) |
| 剧情配音 | [语言和键](../modules/content/Dialogue/StoryVoices.cs) → [剧本所属包](../apps/game/bridge/PackFiles.cs) → [对话页](../apps/game/features/story/dialogue/dialogue.gd) | 契约只保存剧本来源和逻辑键，句中语音跟随 StoryBeat，语言和音频对象属于客户端 | [配音回退与台词测试](../tests/EgoPro.Content.Tests/DialoguePacingTests.cs) |
| 剧情图片变体 | [同包语言查询](../modules/content/Dialogue/StoryLocalizedArt.cs) → [包内资源](../apps/game/bridge/PackFiles.cs) | 由基础图确定归属，剧情背景和立绘按语言选择。工作台验证包内变体 | [立绘与语言回退](../tests/EgoPro.Content.Tests/StoryAppearanceTests.cs) |
| 界面和台词译文 | [包归属](../modules/content/Localization/PackLanguages.cs) → [原文与译文校验](../modules/content/Localization/StoryLocalization.cs) → [剧情分段](../modules/content/Localization/SceneTexts.cs) | 工作台导出原文，游戏按语言读取同包译文。阅读版本以原计划为准 | [跨语言续读](../tests/EgoPro.Journey.Tests/ReadingLanguageTests.cs) |
| 配置译文 | [声明绑定](../modules/content/Localization/ConfigTexts.cs) → [角色和活动](../modules/content/PackCatalog.cs)、[卡片](../modules/cards/CardBook.cs) | 角色原名供脚本读取，家族用原分组，卡片按效果序号合成卡文 | [语言检阅](../tests/EgoPro.Workbench.Tests/LanguageReviewTests.cs) |
| 编辑器配置目录 | [内容注册表](../modules/content/Schema/PackSchema.cs)和[卡片](../modules/cards/CardData.cs) → [作者工作台](../apps/workbench/README.md#编辑器配置目录) | 编辑器读取随内容提供的 JSON。游戏继续使用 C# 生成绑定，无需读取编辑器配置 | [目录同步测试](../tests/EgoPro.Workbench.Tests/SchemaTests.cs) |
| 剧情续读 | [编译播放属性](../modules/content/Dialogue/StoryPresentation.cs) → [已读范围与位置](../modules/story/Reading.Progress.cs) → [独立书签存储](../modules/profiles/Storage/ReadingStore.cs) | 按内容包、档案和大厅或故事分开保存。恢复前校验场景版本、天数、回信分支和活动资格。活动结算仍由世界档案决定 | [续读回归](../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs) |
| AI 单打、四席双打 | [游戏观战](../apps/game/features/duel/arena/) 或 [无头入口](../apps/headless/) → [决斗](../modules/duel/) | [牌组](../content/projects/starcity/data/decks/)、[Lua](../content/projects/starcity/scripts/cards/) | [决斗测试](../tests/EgoPro.Duel.Tests/) |
| 自由构筑 | [编辑页](../apps/game/features/decks/workshop/) → [大厅草稿](../modules/lobby/FreeDecks.cs) → [配方与撤销](../modules/decks/README.md) | [卡池](../modules/cards/CardBook.cs)、[卡种顺序](../modules/cards/CardCatalog.cs)、[文案](../content/projects/starcity/data/text/workshop.erc) | [草稿测试](../tests/EgoPro.Journey.Tests/DeckDraftTests.cs)、[触摸与返回](../apps/game/checks/workshop_check.gd) |
| 角色与剧情检阅 | [工作台](../apps/workbench/) → [作者服务](../modules/authoring/) | 复用游戏的内容读取与卡表 | [工作台测试](../tests/EgoPro.Workbench.Tests/) |
| 街区在场、班次和预约 | [日历](../modules/simulation/) → [街区](../modules/world/Progression/DistrictVisits.cs) | 公开日程决定在场地点，空档按租约、排班和[约练](../modules/world/Progression/DistrictPractice.cs)重建。角色档保留今昨两天的见面记录，与战果分开。[公开活动](../modules/world/Progression/OutingCalendar.cs)按实际可用时段安排，预览只读。每场景保留最近一次回忆。[闲逛](../modules/world/Progression/DistrictLeisure.cs)只在时间推进时计算 | [Arch 对照](../labs/arch/) |

## 边界

1. 三个应用可以分开构建。领域模块不能反向引用应用或测试。只有游戏宿主依赖 Godot。共享 UI 的源码位于 `modules/egogui/godot`，不得引用具体页面。页面之间通过 [路由](../apps/game/bootstrap/routes.gd) 切换。
2. 例如点击卡店代班时，页面发送活动 ID 和界面版本。故事流程负责打开对白，世界模块在完成后写入档案。活动的 DP 来自配置。取消、重复点击和旧页面迟到的命令不能越过这条路径。
3. [资源构建](../apps/game/Resources.targets)将共享脚本、星辉城和白名单 Mod 的脚本、美术、文本译文与可选配音复制到 `res://generated/`。当前游戏包内可运行大厅、序章和原生对战。无头入口直接读卡片、牌组与 Lua，工作台直接读项目源文件。三者不共享存档或运行状态。
4. 同级 EraScript 和 YGOProSharp 保持独立。前者只由卡片与内容模块直接引用，后者只由决斗模块引用。Arch 仅进实验工程。变更引用同时维护 [边界检查](../tools/check_structure.py) 和 [根解决方案](../EgoPro.slnx)。
5. 新系统在[路线图](ROADMAP.md)先注明所有者、输入、产出和验收场景，有首个可运行行为时再建项目。旧代码分行为迁入，禁止通过链接旧源码、搜索旧存档或回退旧入口来通过验收。

## 界面主题

[内容编译](../modules/content/PackReader.cs)把主题目录和故事数据分别交给客户端。启动时 [BackendBridge](../apps/game/bridge/BackendBridge.cs) 将目录、当前 ID 和自选三色放进 display。[主题预览](../apps/game/features/lobby/home/theme_picker_preview.gd)与[正式控件](../modules/egogui/godot/palette.gd)共用配色计算，草稿仅存在于当前弹窗。应用时由 [DisplayPreferences](../modules/lobby/DisplayPreferences.cs) 校验并原子保存，成功后重建当前标题或大厅。偏好与角色进度独立，换主题不重启对局服务或重新载入内容包。

## 自由构筑与个人配方

[街区练习桌](../apps/game/features/world/challenge/)按本档宿敌分配和包内借组开局。试抽复用练习页，返回时清空试抽手牌。每次挑战独立持有一个回执，页面版本、角色和双方配方必须匹配。两条路线各记一次首胜，只有借组首胜赠包。桥接只消费当前 `PlayerFeed` 收到的原生 `DuelReport`，前端不能指定胜方或奖励。首胜标志、最近胜负、回合数、DP 与首胜赠包随同一份故事档案提交。保存失败可重试同一结果，离场即作废。自由单打、试战和观战不写入任务。

[故事草稿](../modules/lobby/FreeDecks.cs)按角色隔离。[持有量](../modules/decks/StoryStock.cs)从本档开局牌组和当前个人散卡计算，保存和读档由世界层按本体卡池复核。工坊进卡店时暂留草稿，返回后重新取持有量。挑战只取已保存配方，借组不入库。相关检查见[故事组卡](../tests/EgoPro.Journey.Tests/StoryDeckTests.cs)。

[实时观战](../modules/duel/Protocol/ObserverTransport.cs)在房间公开消息处切分阶段和事件。`SpectatorFrame.Cues` 仅携带当时可见的卡面、场格与结果。真人席和观众共用[事件投影](../apps/game/bridge/CuePresenter.cs)，各自提供读卡范围。观战的[播放时钟](../apps/game/features/duel/arena/watch_sequence.gd)在离场、伤害等演出结束后才提交下一张盘面，明牌也以屏幕上已提交的帧为准。暂停与查卡不阻塞房间进度和故障轮询。

[练习桌回放](../modules/duel/PublicRecording.cs)独立订阅观察者的公开帧。只有战果写入成功后才尝试另存最近一场，播放端只按页面版本读取帧。损坏、跨场次或超过上限的记录不开放回放，不影响存档、结算和下一局。详见[公开回放](../modules/duel/README.md#练习桌公开回放)。

[卡店](../apps/game/features/world/booster/)从街区、练习桌或故事工坊进入，返回原处。报价只存在于当次页面，从 1 至 10 包中按来源、余额与密封数量生成可用报价，确定数量后整单复核。购买存放只增密封库存，直接购买拆包或消耗库存拆包才取卡。收录和抽取共用[概率表](../modules/economy/BoosterOdds.cs)。单次原子写入同时提交余额、密封数量、分商品统计的卡号与稀有度和各款最近一笔拆封收据。[卡包目录](../modules/economy/BoosterCatalog.cs)将首胜赠包固定到主包，主题包按 ID 匹配。密封批次锁定规格，按历史规格和开包数核对累计散卡。收据保留包规格、本次支付额、结算后余额、每次抽取时的卡名和入库前张数。读档按倒序验证跨包重复卡计数，并核对每包末张保底。[揭示页](../apps/game/features/world/reveal/)只读已落盘的顺序，快进、合并展示和重播均无交易意图。

[购物车](../modules/story/ShoppingCart.cs)按当前故事角色会话保存，离开角色清除。类别和商品 ID 一起标识一行，购物车调整只刷新清单，付款才重新投影库存和余额。[混合订单](../modules/economy/Checkout.cs)只取勾选商品，逐项按在售价格和密封库存试算。确认期间锁住清单，世界会话复验报价和当前存档版本，整单一次落盘。单款最多 999 件，拆包仍是每次最多 10 包。测试赠款仅由调试宿主启用，需单独确认，不能穿插在报价中。

[店主货架](../apps/game/features/world/retail/)与个人卡池分开。[商品](../content/projects/starcity/data/retail/)引用开局或本体自由预组 ID，卡表沿用所属预组。[柜台](../modules/story/RetailCounter.cs)确认进货或出售前锁定本页商品和报价，撤销不写档。[零售规则](../modules/economy/DeckRetail.cs)按故事日期和货号决定预算，每款每天最多成交一盒。余额、在库盒数、当前标价、成交日、销量、实收和已售成本随角色一次提交，营业额不含代班和决斗奖励。库存保留首盒进货时的三档价格，售罄后下次进货才采用新价。停售不抹去旧账，恢复同款商品可继续卖余货。

[个人购买](../modules/economy/PersonalBoxes.cs)使用同一份商品的常规价，单独记录角色、配方、密封与已拆盒数。拆组不再扣款。[个人收藏](../modules/contracts/PersonalBox.cs)按卡号合并拆包、拆组与散卡交易净变化，扣除展柜和装盒自组占用或已售的副本，构筑时再加初始牌。货架和密封品均不计入构筑。[缺卡来源](../modules/story/CardSources.cs)按商品列出固定副本或随机卡池。工坊去卡店仅临时记录查询和卡位，回来时重新读取当前库存，不保留页面节点、卡图或旧版回调。

[店主货架](../modules/economy/ShopGoods.cs)按商品类型与稳定 ID 将手动及到店成交写入同一营业簿。[卡包](../modules/economy/PackRetail.cs)先从个人密封库存移到货架，保留当批规格。预组优先交付个人转售的盒装，按当批常规价估算毛利，撤架时仅将这部分未售余货退回个人。批发进货继续留在店内。[自组](../modules/economy/BuiltDeckRetail.cs)先保留已存自用牌，再按主卡、额外、副卡的闲置张数装盒，按分区和卡号计数识别同款。改封面或洗牌不刷新日限。含外部卡、缺报价或编辑尚未保存时不允许装盒。改组后旧货仍用封存配方出售。

[散卡店](../modules/story/SingleCounter.cs)保护已存构筑和进店草稿，供应商交易与展柜收款共用一个确认入口。[个人账](../modules/economy/SingleLedger.cs)按卡号汇总，按原价部分回购后换发余量票据。[展柜](../modules/economy/CardShowcase.cs)按卡号冻结陈列参考价，按日和卡号确定预算与成交资格。确认时复核报价，销售额与销量随余额一起写档，原拆封记录不变。 批量上架按卡号和张数整单复核，依次填入空格，一次写档。前端按格号区分同名实物，只创建可见行及相邻行的卡面。

[询价](../modules/economy/ShopInquiries.cs)由世界传入剔除值班和赴约者的现场名单。每位顾客各保留一张未结便签，记录顾客 ID、卡号、日期和时段。换日从当日真实成交中剔除已交货需求。到货按可用副本、B1 和展柜实时投影，顾客离店时不允许交付。查看不写档，确认收款复核报价、在场者和实物格。营业簿用买家与卡号判断交货，具名手动成交扣除本人预算、更新收藏且不计店员业绩。

[试牌约定](../modules/world/Progression/DistrictPractice.cs)由世界按日期、排班和日程产生可选时段。前端提交宿敌 ID 和时段 ID，不能指定地点或结果。[按人分开的日历](../modules/contracts/PracticeCalendar.cs)保留昨天、今天及明天的约定，同一时段不能约两人。补约允许与当天缺席并存。换日时与昨日记录一起更新。顾客下次公开到店和租客预计回家都避开已约时段。

[街区营业](P3.md)按当前在场名单和角色档计算。营业簿预览仅试算，时间推进才由世界重新调用[顾客挑选](../modules/economy/ShopCustomers.cs)。手动与自动成交共用各自商品的库存与每日限额。库存、余额、居民收藏、流水及时间同次写档。营业簿保留今日和昨日的收款及未成交原因，长期仅汇总销量、营业额和每人的收藏数量。

[签约登记](../modules/story/Prologue.Estate.cs)在选组前保留临时选择。[产权规则](../modules/world/Progression/EstateRules.cs)校验名称和资金档，建档时同步设置钱包与营业簿。公寓和店铺显示名按角色投影，地点 ID 仍是 `apartment` 和 `shop`。欠费与其余本金分开存储，总额只求和。[还款](../modules/world/Campaign.Estate.cs)与现金、当日支出同时落盘。

[地下室](../modules/world/Campaign.Warehouse.cs)校验到场位置。[库存](../modules/contracts/WarehouseStock.cs)按品类与货号堆叠，寄存预组另记可取回数量。[仓储](../modules/economy/WarehouseService.cs)复验余量、预算、可用副本和草稿保护，整批提交。上架和撤回保留同一批次。自动补货先调仓，只有真实采购消耗预算。

[每日收支](../modules/economy/ShopStatement.cs)额外记录晨起余额、手动进货、个人购销净额和契约还款。柜台流水、实付工资和实收租金沿用原记录。换日结清营业和租金后，以次晨余额封存上一天的结余。其余收支由差额汇总，缺少晨起记录时不推算。

[经营设置](../modules/contracts/ShopJournal.cs)按角色档保存。出售模式和补货开关独立。[时段结算](../modules/world/Campaign.District.cs)先处理顾客，再交给[补货](../modules/economy/ShopSupplies.cs)按成交顺序分配剩余额度。流水保留成交前在售数量、价档和补货结果。当天已采购金额从流水汇总。手动撤柜取消该笔补货。大厅只传递本档是否有未保存的故事构筑，前端不分配库存。

[店员排班](../modules/economy/ShopRoster.cs)共用 `DistrictClock.Periods` 和居民 ERC 的空闲时段。聘用名单长期保存，今日排班冻结单班工资。时间推进时，[交班](../modules/economy/ShopShift.cs)按实际余额确认出勤，依次处理工资、到店顾客和一位街区顾客，再由世界执行补货。手动成交不计入店员业绩。交班、收支、库存和时间一起提交。昨日记录只读，「沿用昨日」只在页面填充草稿，提交时重新校验。

[自宅](../apps/game/features/world/city/residence.gd)保持第一人称场景。201 的 [HomeDay](../modules/contracts/HomeDay.cs) 区分六间卧室、四间公共房间与走廊的两个朝向。`home_room` 按相邻门校验，`home_walk` 在自宅内按目的地直接移动，`home_do` 在对应房间写入饮食、洗浴和主卧选择。空房看房与客人视图没有 201 的移动权限。电视和日记只读当前已知信息。

[同住安排](../modules/world/Progression/Household.cs)用人物 ID 关联 201 卧室。室友不能兼任租户，已分配卧室禁止走入、布置和改为主卧。室内位置从空闲时段与公共房间配置推算，聊天只保留累计次数和最后一次时地。室友离开后记忆仍保留。

[周约练](../modules/world/Progression/WeeklyTable.cs)从两人的公开行程、当日排班和玩家预约计算。时段结算保留最近一次实际发生的场景。读完末句才记旁听，直接休息也处理后续时段。场景不发战果。真实对局以记录中的宿敌 ID 还原对手、回放席位与战果便签。

[房间视图](../apps/game/features/world/city/room_view.gd)从三张 WebP 图集取画面和右侧缩图，交互区跟随画面坐标。收起侧栏后显示整幅，当前室内移动沿用该阅读状态，不写入角色档。[房间活动](../apps/game/features/world/city/room_activity.gd)在前台打开时暂停家具输入，关闭后还原焦点。屏幕预设由[显示设置](../apps/game/features/lobby/home/display_options.gd)处理，选定的预设和实际窗口大小分开处理，启动参数可覆盖本次窗口大小。

[房间编辑器](../apps/game/features/world/city/room_designer.tscn)维护隔离草稿，[摆件层](../apps/game/features/world/city/room_decor.gd)按整幅原画的相对坐标和图高复原位置及大小。保存时只传房间标识、名字、布景、采光和有序物件。宿主[投影卡画](../apps/game/bridge/RoomDesignPresenter.cs)时根据本档初始牌组取图，输入路径不进入领域。世界校验当前地点和房号、[布置数据](../modules/contracts/RoomDesign.cs)及卡号归属。每个角色的 `RoomDesigns` 与 `HomeDay` 分开，默认房间不占条目。

[公寓](../modules/world/Campaign.Housing.cs)只在现场受理当前版本的租约操作，按人物和实体房号核对。[房源](../content/projects/starcity/data/apartments/)提供租金和一期晚数。单户报价优先于整栋默认价，已有租约独立。长期免租以零租金、零到期日表示，恢复收费复验住户在家且没有值班。角色档的 `Tenancy` 保存[租金账簿](../modules/contracts/ApartmentLease.cs)，包括有效租约、腾房日、昨夜收据与累计实收。201 自住，不进入出租集合。三楼解锁、初始空置日和扣费同时写入。装修只影响空房后续默认价。楼层、装修与仓库扩容的支出记在当日 `DailyFunds.Improvements`。[街区日历](../modules/world/Progression/DistrictVisits.cs)只缓存当前租约对应的居民与房号，公开行程和实际到岗优先。返家预告限租期内。

[居民钱包](../modules/economy/ResidentWallet.cs)在角色档内按稳定居民 ID 保存余额。消费预览和正式成交使用相同余款上限，预览丢弃试算快照。实名成交同时记买家支出和店主收入，工资反向入账。前端只接收消费额度、应收与可补交金额。

[换日](../modules/world/Campaign.cs)先关闭当日营业，再由[租金规则](../modules/economy/ApartmentRent.cs)按住户现金收取当晚租金，记录差额并腾出到期房间，最后按当日工作日或周末的收入扣除生活开支。余额、欠租、营业流水、次日时间和地点一次提交。[补交与免除](../modules/economy/RentAccounts.cs)须复验当前住户、地点、修订号和金额，补交单列在当天资金记录，保留原始收据。预览、重载、取消和等待至下一时段都不触发收租。

[大厅卡组库](../modules/lobby/FreeDecks.cs)按预组或本地 ID 管理编辑器。自由选组与故事三选一使用独立场景。大厅、配方窗口、客户端目录和 YGOPro2 观战共享[牌盒网格](../modules/egogui/godot/decks/recipe_grid.gd)，只为屏幕附近的卡组创建封面节点。筛选后仍以配方 ID 或客户端原目录序号打开。进入大厅卡组页自动恢复已确认的卡库。[牌组目录](../apps/game/bridge/LoadoutCatalog.cs)后台按客户端与文件区分普通和 WindBot 牌组。前端只持有不透明 ID 和摘要，打开时复核页面和卡库。离页取消任务并释放快照。Mod 来源由预组声明文件映射到已挂载清单。页面与草稿各有版本号。每次编辑先校验快照，再提交历史。[文件存储](../modules/profiles/Storage/RecipeFiles.cs)在档案根的 `decks/` 下写入 YDK 和检索偏好。覆盖时先检查读取时的文件内容，冲突时保留磁盘和内存两份。热载前检查全部未保存草稿。

大厅可以浏览未完成和含外部卡的配方，切换默认出战只接收完整且不含外部卡的自由牌组。自由决斗与混编观战共用[选组目录](../apps/game/features/duel/lineup_catalog.gd)和[备战视觉组件](../apps/game/features/duel/formation/)。选组弹窗单独指定牌盒场景，沿用同一套虚拟滚动，工坊牌盒样式独立。暂不可用的牌盒保留来源和原因，不注册到本局配方表。工坊直接开局时 [FrontDesk](../modules/lobby/FrontDesk.cs) 另建试战快照，离开备战后释放，保留原稿和大厅选择。故事开局仍走剧情三选一。

[本次会话的卡表](../modules/lobby/WorkshopTables.cs)从档案模块的只读文件和玩家主动粘贴的文本建立。草稿选表只更新版本和[禁限校验](../modules/decks/DraftLimits.cs)，不改动原稿和撤销栈。外部规则不写入内容包或档案。[禁限窗口](../apps/game/features/decks/workshop/limit_list.gd)独立筛选、分页和检视，按卡号保留未知项。

[本地卡库](../modules/decks/README.md#本地卡库)不改变包内卡片目录。[桥接](../apps/game/bridge/LocalCardMount.cs)首次进入我的卡组、工坊、自由决斗或恢复含本机卡的故事档时读取[本机偏好](../modules/profiles/Storage/LocalSourcePreferences.cs)，首次配置须由玩家确认。桌面三个客户端各自可覆盖根目录，Android 仅列 YGOProMobile。两端分文件保存来源标识、顺序、开关与路径或授权 URI。自定义来源与预置项统一排序。

[自由决斗](../apps/game/bridge/FreePlaySetup.cs)复用牌盒的目录读取，按当前页冻结可出战的配方。前端按席位提交配方 ID，原生房间按席位建玩家，重复的 ID 只共享配方。对主卡及额外的外部卡号取并集，[授权](../apps/game/bridge/MatchScripts.cs)绑定有序阵容与搭档模式，仅当次开局可用。整个房间共用一处已核验的外部效果来源。取消、离场或换页会释放未消费的授权。纯内置与 Mod 可直接开局。混编观战使用 `ForMixedWatch`，授权绑定有序阵容与明牌开关。只按当时已获准展示的卡号取图，默认观战不传私有手牌。

[只读合并](../modules/duel/Cards/LocalCardCollection.cs)按来源顺序保留首份卡文，按卡号记录可补图的来源。[桌面解析](../modules/duel/Cards/LocalCardSource.cs)逐段复验本机路径。[安卓桥接](../apps/game/bridge/AndroidCardStorage.cs)通过 Godot SAF 访问授权目录或单个文档，不把 URI 转成本机路径。SQLite 从内存只读加载，图库按需从散图或[可定位 ZIP](../modules/duel/Cards/LocalCardArchive.cs)读取。校验页面与草稿版本后才接收结果。读档期间在城市、看牌、练习桌和本地对局回放之间切换可沿用同一项读取，离开相关页面即取消。回放只刷新当前公开帧。切换前校验各份草稿、原始快照与历史，无法安全切换时将生效时间延后至下次启动。右栏和独立浏览器各自保留筛选条件，通过[查询窗口](../apps/game/features/decks/workshop/local_results.gd)按可见行取数。宿主每批返回至多 12 张，滚动时释放越界批次。两处按编号共用[卡图队列](../apps/game/bridge/WorkshopArtQueue.cs)。浏览不加载外部 Lua。路径仅存本机来源偏好，卡文仅在内存中使用。角色档案、战报和发布资源不包含这些数据。

[本地配方](../modules/duel/Cards/LocalDeckLibrary.cs)只读受支持的客户端公共卡组和指定的 YgoMaster 结构预组。自由工坊确认导入时在独立新稿中验证。个人配方仅记录卡号和分区，未挂载所需卡库时暂不开放。[单局授权](../apps/game/bridge/LocalTrialSetup.cs)复验草稿、版本和参战卡，按所选安装读取卡片与配套脚本。单打建立独立的 [ArenaCatalog](../modules/duel/Cards/ArenaCatalog.cs)，本体与 Mod 同号优先。副卡不进入单局。离场释放来源，进入其他场次须重新确认。

[YGOPro2 观战](../apps/game/bridge/YgoPro2Watch.cs)按页面冻结单个安装的卡组目录，选择时只读卡库、卡组与封面。每次载入分配独立的配方 ID，切换来源使旧选择失效。开局时校验本次确认路径和全部席位，再由 [ArenaFeed](../apps/game/bridge/ArenaFeed.cs) 后台复核同源卡库并载入脚本。公开场格、明牌手牌和开局配方都使用本局卡库，不从故事包或工坊混合目录补卡。

[故事构筑](../modules/lobby/StoryWorkshop.cs)按角色保留草稿和撤销记录，导入客户端或个人配方只替换当前草稿内容。[故事配方](../modules/contracts/StoryDeck.cs)保存主卡、额外、副卡、封面编号及外部卡限张、别名和分区规则。读档先恢复编号，按已确认的来源后台加载卡库。缺库不妨碍进入城市，缺卡或规则冲突时不可保存和出战。[库存校验](../modules/decks/StoryStock.cs)按初始牌和个人散卡统计本体库存，外部卡按当前卡库限额混编。城市试抽和[街区练习桌](../modules/story/StreetTable.cs)共用保存的配方。战果计入自组首胜，脚本授权与配方分开，逐局失效。

[本地卡图队列](../apps/game/bridge/WorkshopArtQueue.cs)按页面版本校验，只接受当前库中的卡号。两个后台任务独立读盘、解码和缩图，主线程每帧最多上传两张纹理。[卡图缓存](../modules/egogui/godot/cards/local_art_stream.gd)只对存活的卡位保留待取图请求，按最近使用顺序缓存至多 36 张缩图，牌盘正在使用的纹理独立持有。原图只随详情保留。离页发出取消，销毁宿主前收回剩余任务。

[关联索引](../modules/cards/CardCatalog.cs)按加载的声明建立，工坊只查询当前选卡的关联编号。[虚拟卡池](../apps/game/features/decks/workshop/virtual_card_grid.gd)按可见行和上下缓冲行复用卡位，搜索和排序在数据上执行。手势按下时记录卡号、位置与卡位绑定版本。纵滑后释放卡位引用，点击与拖动遇到换牌则取消。

## 对局状态的归属

[ResolutionTrace](../modules/duel/Protocol/ResolutionTrace.cs)在连锁环确认后记录当时可见的来源与对象。[PlayerFrame](../modules/duel/PlayerFrame.cs) 只为当前连锁询问携带 `ResponseTo`。客户端用它说明玩家正在回应哪一环，不能依据随后翻开的卡倒推隐藏信息。查看来源不提交票据。观战仍从独立的公开帧读取。

[素材预览](../apps/game/bridge/BackendBridge.Duel.cs)按页面版本、局号和询问票据读取当前真人席的不可变询问。只在载入、选取和撤回时计算[可达合计与下一张候选](../modules/duel/Protocol/MaterialSums.cs)。客户端用结果同步卡窗和牌桌的高亮，不保存协议包。预览不消耗票据，实际应答再经 [PlayerConnection](../modules/duel/Protocol/PlayerConnection.cs) 复核。观众没有此入口。

[阵容](../modules/lobby/ArenaRoster.cs)固定大厅席序及显示身份。房间只接收各席的卡组 ID，两个席位使用同一配方也各自建立连接。[轮换](../modules/duel/Protocol/TurnOrder.cs)根据核心事件跟踪行动者。[房间进度](../modules/duel/Protocol/RoomProgress.cs)只发布等待席位和耗时等元数据，行动者和应答者可以不同。

[播放缓冲](../apps/game/bridge/ArenaPlayback.cs)按局隔离公开帧。仅开启本地明牌时，授权连接才采集[独立手牌快照](../modules/duel/Protocol/LocalHands.cs)，与对应播放事件一起出队。[观战投影](../modules/duel/Protocol/WatchProjection.cs)独立比较公开序号与不可变手牌快照。单独的洗手刷新不发送公开帧，不重复触发口上。[看牌映射](../apps/game/bridge/ScoutPresenter.cs)按已播放的席位读取，开局配方在打开窗口时单独提供。公开帧、故障和结果均不携带手牌。手动暂停只停止消费，后台继续推进，正常终场排在最后一帧之后。系统挂起与恢复通知由桥接节点传给[对局时钟](../apps/game/bridge/MatchClock.cs)。原生房间和观战超时检查共用扣除挂起时长的单调时间，恢复时保留此前已经等待的时长。故障立即保留最后的公开盘面，跳过积压，返回大厅先切断读取再异步取消。真人询问继续走独立的 [PlayerFeed](../apps/game/bridge/PlayerFeed.cs)。

本地双打在[房间](../modules/duel/Room/SpectatorRoom.cs)开局时为 A2 选择连接。接管模式使用独立真人席。智能保护由 [PartnerGuard](../modules/duel/Protocol/PartnerGuard.cs) 在客户端发出操作和核心收到回复之间分流，同一题只允许一个提交者。A2 的后续操作跟随实际改选，A1 提供唯一的一份共享演出。观察者、对手和牌堆顺序均不进入搭档查牌接口。

[场格跟踪](../modules/duel/Protocol/PartnerField.cs)只记录己方的占用位。手动审批通过 `PlayerFrame.Proposal` 传递有序候选索引，不能截取其中一项自动授权。[搭档确认窗](../apps/game/features/duel/match/partner_review.tscn)仅保留浏览进度，切换场面和查卡不会提交动作。[保护判断](../modules/duel/Protocol/PartnerPolicy.cs)对当前单一发动提议按同一快照的共享 LP 和 ERC 声明计算 `PlayerFrame.SharedCost`。固定和半数费用都只预估，扣费以 Lua 和核心消息为准。`SelectOption` 与 `AnnounceNumber` 直接交回玩家，答复仍传候选索引。只有确认且正在处理的环能为询问提供 `ResolvingEffect`，不得从卡文、上一张卡或未确认的费用推断来源。

真人局开始后，[收包适配](../modules/duel/Protocol/PlayerConnection.cs)由房间循环在关键协议消息处分段，避免一次上游更新跨过召唤和连锁。[席位](../modules/duel/Room/PlayerSeat.cs)在每段末尾投影一次，终场取走剩余事件。[过程记录](../modules/duel/Protocol/ResolutionTrace.cs)仅输出本席可见的动作、场格和数值，按帧取走一次。局内用 `ChainId` 和 `Link` 区分不同连锁的同一序号。只在确认发动后登记来源，费用可以先于确认到达。多环事件的 `Link` 表示展示对象，`ResolvingLink` 表示正在处理的环。两者不同时，[连锁演出](../apps/game/features/duel/match/chain_stage.gd)同时标出来源和被无效的环。`FinishedLinks` 仅保留当时已收到 `ChainSolved` 的正常环。`OpenChainId` 在整批播放完成后用于回收旧链。[公开场格](../modules/duel/Protocol/PublicFieldFaces.cs)按收包顺序冻结对象和攻击双方的明牌，未知时保留位置。同区域场卡跨队时由 Move 或 Swap 生成 `control`。`Side` 和 `Slot` 记录原格，`DestinationSide` 和 `TargetSlot` 记录落格。交换包的两个朝向对应两张原卡，先遮蔽里侧卡号，再在交给 AgentBridge 的数据中校正目的位置朝向。离场读取 Move 的原因与目的方，静态场面与累计发动历史都不用于推测破坏原因。真人界面在[演出](../apps/game/features/duel/match/resolution.gd)完成后展示新快照并开放下一张票据。逐步模式只控制本地演出，查看战报不提前展示本批后续事件。真人和观战在实际消费 `NewTurn` 后等同一回合的 `NewPhase` 再显示阶段，详见[阶段跟踪](../modules/duel/Protocol/TurnPhase.cs)。阶段未明时保留必要询问和终场，阶段名留空。搭档换手时按本地持牌席切换手牌，清除上一席的输入与查卡状态。真人席在 Start 后将断开通知和数据按序入队，先交付已收到的伤害和终场。观战没有该私有队列。[观战连接](../modules/duel/Protocol/ObserverTransport.cs)将断开通知排在先前收到的口上、胜负与终场消息之后，提前断线仍按故障处理。[真人输入](../modules/duel/Room/PlayerInput.cs)监听本局连接，关闭时唤醒正在等票据的 A1 或 A2，返回房间循环核对终场。不能替真人选项，也不能给真人思考时间设限。

提前断开由 `DuelDisconnectedException` 标识。[真人故障投影](../apps/game/bridge/PlayerFault.cs)只取最后已发布帧的公开场格、张数和席位，抹去己方里侧卡身份、数值与口上。首回合前没有可展示的场面。`ReadSeatFault` 独立于演出队列，撤销询问、搭档查看权限与积压帧。[中断页](../apps/game/features/duel/match/seat_failure.gd)替换操作页。观战暂停或看牌期间同样检查故障，关闭大图并收回明牌。再战创建新会话，旧票据失效。

两种模式共用[场区与命中测试](../apps/game/features/duel/match/field.gd)、[生命值栏](../apps/game/features/duel/match/life_plate.gd)、阶段和图片卡套。真人页按当前询问的席位、区域和位置显示[操作高亮](../apps/game/features/duel/match/action_light.gd)，提交时清除高亮与已选顺序。[真人投影](../apps/game/bridge/PlayerPresenter.cs)单独传递表示形式标识，卡面朝向不依赖翻译文案。[开局手势](../modules/duel/Protocol/PlayerBoard.cs)只从房间双方亮拳结果生成一次。[选牌目的](../modules/duel/Protocol/PromptLocations.cs)按白名单投影为文案键，重试保留，下一询问不继承。中央询问与横向选卡窗复用会话、票据和候选编号。客户端先交回复，再播放选择反馈。明牌入场、手牌移动和回合交接只暂停前端读帧，同帧的后续询问保留到演出结束。[真人演出时钟](../apps/game/features/duel/match/duel_tempo.gd)只缩放本局补间和显示等待，协议轮询和观战播放均独立。局内切速只写显示偏好，不重新建桌。真人和观战牌桌各自持有[配乐播放器](../apps/game/features/duel/music/duel_music.gd)，首个有效帧开播，观战主动暂停时冻结，结算淡出。播放速率独立于演出倍速，M 键的静音选择只在本次游戏保留。设置页的配乐和音效开关由显示偏好分别保存。[GameSfx](../apps/game/audio/game_sfx.gd) 用八个声道混合短音，节点退出时回收相关声音。同帧的明确操作反馈优先于普通按键声。[决斗声点](../apps/game/features/duel/match/cue_sound.gd)只随演出进度触发，减少动效时同批选一个主要结果。效果段落的勾选只读取对局确认记录。默认 [3D 牌桌](../apps/game/features/duel/spatial/board_3d.tscn)在独立 SubViewport 里渲染，Phantom Camera 在远景与对局机位间过渡。镜头移动或窗口改变时，[场区投影](../apps/game/features/duel/spatial/table_plan.gd)按当前 Camera3D 更新场格多边形和阶段坐标。2D 俯视、2D 斜视与 3D 共用选择、拖放和[战斗演出](../apps/game/features/duel/match/battle_motion.gd)。攻击宣言与交锋分帧，按每条消息当时的公开场格表现。3D 冲刺将屏幕位移通过当前镜头投回卡片抬升后的平面。[交锋镜头](../apps/game/features/duel/match/battle_camera.gd)只改牌桌投影，3D 保留 Phantom Camera 的机位。跳过和中断都恢复两张卡片及场格投影。正面纹理仅在卡面或异步插图变化时更新，里侧只贴卡套。[即时战报](../apps/game/features/duel/match/live_history.gd)复用已播放的日志条目，观战日志只取公开场区、LP、阶段与事件。观战页没有回复入口，局内回复只由真人页提交。真人询问不把原始提示透传给前端。
