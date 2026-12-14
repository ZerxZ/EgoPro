# 回归测试与隔离工作区

## 重构功能的验证入口

- [星讯](CITY_LINK.md)使用 `tools/circuit_smoke.gd` 验证回复、过期操作、切换、车库进度、开赛确认、通信记录、深色主题和大字号。用 `tools/circuit_duel_smoke.gd` 进入真实单打并返回赛季页，核对场数、时间和积分。确认对局时的默认焦点应为取消，当前频道保持深底。
- [卡店](PACK_RECEIPTS.md)用 `pack_receipt_smoke` 验证预览取消、十连、逐张揭示、跳过、读档和回看。卡组用 `deck_scroll_smoke`、`deck_banlist_smoke` 和 `deck_layout_smoke` 检查滚动与拖动的互斥、禁限筛选和布局。对话用 `dialogue_choices_smoke` 检查长选项和回看。
- [居民日程](NPC_SCHEDULES.md)随常规后端测试运行。[Arch 对照](WORLD_LAB.md)需要单独运行 `dotnet test backend/EgoPro.WorldLab/EgoPro.WorldLab.csproj -m:1`。双打或观战停顿用[决斗诊断](DUEL_DIAGNOSTICS.md)记录席位和演出确认。
- Windows 图形测试使用注入的触控事件。发布移动版前还需在设备上核对系统输入法、手势返回、刘海安全区、挂起恢复和长时间滚动。

## Windows 玩家包

`starter_art_smoke` 检查示例工程的 59 张原创插画能否按卡号载入、解码和缩放。对本地新构建的可信 Windows 玩家包，还可直接验证发行环境下的真实单局流程。

```powershell
./tools/test_windows_player.ps1 -Player ./dist/EgoPro_Player_win64 -Rendered -EmbeddedArt
```

[玩家包验证脚本](../tools/test_windows_player.ps1)在 `.external/player-checks/` 下创建独立副本，使用副本里的测试入口。不会复制用户存档、外置 Mod 或自备数据库。省略 `-Rendered` 可无窗口运行。`-EmbeddedArt` 省略散装 PNG，逐张比对 PCK 释放的卡图与构建目录原件的 SHA-256。检查两份内置 Mod、预组卡图、实际单打、返回时的成绩与回执查档。成功时日志包含 `Circuit duel UI smoke OK`。脚本保留临时副本、日志及渲染截图，试玩包本身没有自动操作入口。

## Mod 与 DIY 卡

- `ModManifestScriptTests` 覆盖工坊读写、两种 ZIP 布局、重复字段与坏清单隔离。用[示例 Mod](../.agents/skills/egopro-mod/SKILL.md)验证隔离目录中的中英两条分支。
- `CardPackCompilerTests` 检查写卡 DSL、SQLite 数据、外部挂载识别和拒绝覆盖。`CardForgeDuelTests` 包含 EDO 与 KCG 的四个结算场景，需要相应平台的原生库。步骤见[写卡与制图](CARD_AUTHORING.md)。

## 选择测试入口

从仓库根目录用 PowerShell 运行。需要 .NET 10 SDK、Godot 4.7.2 .NET、同级 EraScript 和 YGOProSharp 工程。完整对局测试还需要对应平台的 [EDO、KCG 原生库](OCG_CORES.md)。下面以 PATH 中的 `godot` 为例，Windows 可以改用 Godot .NET 控制台程序的绝对路径。

```powershell
# 完整回归，含无头和图形两轮
./tools/test_all.ps1 -Godot godot -Rendered
```

[总入口](../tools/test_all.ps1) 依次构建主项目、[校验文案并导出模板](../localization/README_LOCALIZATION.md)、运行后端和 EgoGui 测试，再运行 Godot 无头回归。去掉 `-Rendered` 可跳过第二轮图形渲染。失败时脚本中止，请先查看首个失败步骤的原始日志。

脚本为后端测试创建临时项目，复制 `egopro.project.json`、`data/`、`scripts/`、`localization/`，并设置 `EGOPRO_PROJECT_DIR`。命令行和 Android 工作区定位测试单独在清空该变量后运行。文案工具读取仓库原文，模板输出到临时项目，检查静态调用键和已有译文的命名占位符。它无法验证所有动态键和缺译场景。

每个 Godot 用例有独立的临时项目和测试 Mod。脚本根据用例准备临时立绘、店面、译文、试手 LP、禁限表或示例 Mod。结束时恢复原有环境变量并按标记清理临时项目。不要复制个人存档，也不要直接用 `godot -s` 运行这些脚本。

## 单独检查文案和界面

```powershell
dotnet run --project backend/EgoPro.TextCatalog -- .
dotnet build EgoPro.csproj
./tools/test_ui.ps1 -Godot godot
./tools/test_ui.ps1 -Godot godot -Rendered -Cases world_ui_smoke,duel_live_smoke
foreach ($core in @("edo", "kcg")) {
    ./tools/test_ui.ps1 -Godot godot -DuelCore $core -Rendered -Cases duel_live_smoke,duel_match_smoke
}
```

`-DuelCore` 仅影响这两个用例，默认值为 `native`。它们会先将核心选项写入临时项目，再比对 `duel_session_created` 中实际启动的核心 ID。试手还要检查返回编辑器时的草稿，单打需要通过游戏中的询问和演出队列走到结算。

[界面脚本](../tools/test_ui.ps1) 每次只运行一轮，`-Rendered` 将该轮切到图形模式。两种模式都指定 `Dummy` 音频驱动。通过需同时满足退出码为 0、未捕获行首 `ERROR:` 或 `SCRIPT ERROR:`、出现 `UI smoke OK`。缺少成功标记时检查首个错误和退出帧数。`duel_match_smoke`、`world_duel_smoke` 和 `circuit_duel_smoke` 的帧数上限是 4000，其余为 1600。

| 用例 | 自动检查内容 |
| --- | --- |
| [ui_smoke](../tools/ui_smoke.gd) | 标题进入大厅、Mod 换人、多人顺序、取消预览、建档输入框、手柄菜单、卡组搜索和决斗场景加载 |
| [duel_hub_smoke](../tools/duel_hub_smoke.gd) | 用真实触摸切四种模式、切换双打观战、从四席分别打开选牌再返回。检查启动信号和四种视口下的热区安全边界，不创建对局 |
| [card_skin_smoke](../tools/card_skin_smoke.gd) | 效果、连接、灵摆超量和魔法预览，分层字库及停用卡面包后的回退。无头与图形模式均检查放大后中英文短效果能完整显示。图形模式另验首次合成 PNG 的 720 × 1048 尺寸 |
| [screen_smoke](../tools/screen_smoke.gd) | 12 个大厅页的加载与可见性、隐藏焦点、设置与工作台开关。覆盖 1280 × 720、2560 × 1080、1080 × 2340、854 × 480 和模拟安全区，小屏请求 200% 字号 |
| [world_ui_smoke](../tools/world_ui_smoke.gd) | 切换语言、热重载、剧场同台、紧急通知、拖动、多人名单、地图与行动、分支存读档入口、舞台恢复、店铺进货、租约与迁居 |
| [story_start_smoke](../tools/story_start_smoke.gd) | 从建档确认页触摸签约，依次选择登记、选牌和试牌，检查故事卡组、指定对手和退出后恢复行动 |
| [rival_invitation_smoke](../tools/rival_invitation_smoke.gd) | 序章选择宿敌、调整卡组并返回同一个对手 |
| [lobby_profile_smoke](../tools/lobby_profile_smoke.gd) | 从角色存档到大厅头像、继续入口、故事关卡与返回 |
| [story_missions_smoke](../tools/story_missions_smoke.gd) | 故事模式任务列表、领取、焦点、重开与尺寸变化 |
| [opening_smoke](../tools/opening_smoke.gd) | 在临时项目启用渡口 Mod，进入开局预览，实际选择切磋，核对对手、友好赌约及取消后返回行动 |
| [commission_smoke](../tools/commission_smoke.gd) | 在行动总览接单、选人、对话，检查对白独占输入和防重复领奖 |
| [partner_activity_smoke](../tools/partner_activity_smoke.gd) | 从行动总览打开独立 Mod，检查练习解锁、凝珠、能力提升、过期请求、字号和焦点 |
| [world_duel_smoke](../tools/world_duel_smoke.gd) | 取消邀约、编辑故事卡组、恢复指定对手和赌约，完成实战并核对战绩、好感与单次结算 |
| [duel_interaction_smoke](../tools/duel_interaction_smoke.gd) | 三档连锁、撤回与跨局隔离、悬停到菜单、滚动后旧菜单失效、双击、2D 和 3D 滑选及拖动攻击 |
| [duel_board_2d_smoke](../tools/duel_board_2d_smoke.gd) | 梯形区域边缘命中、共享区守备横置、阶段条、对方手牌、卡堆和发牌落点 |
| [duel_hand_smoke](../tools/duel_hand_smoke.gd) | 26 张手牌横向浏览、首尾触达、出牌手势、抽牌复位、两种视角的 32 个区域中心和禁用邻格 |
| [duel_modal_smoke](../tools/duel_modal_smoke.gd) | 连锁排序、逐卡分配指示物与撤回、多选上限、凑数和权重、搜索确认、快捷键、手柄、触摸取消及四种尺寸 |
| [deck_interaction_smoke](../tools/deck_interaction_smoke.gd) | 右键增删后详情固定、快捷换副、鼠标和触屏拖动、取消、撤销、键盘焦点跟随、未保存保护和试手菜单 |
| [deck_scroll_smoke](../tools/deck_scroll_smoke.gd) | 横屏并排、跨栏滑动、反向滑动、拖卡、撤销、210% 下排序取消与筛选输入裁剪、菜单字号调节 |
| [deck_banlist_smoke](../tools/deck_banlist_smoke.gd) | 切表、分类、搜索、窄屏查看详情、退出后保留卡组草稿 |
| [duel_live_smoke](../tools/duel_live_smoke.gd) | 从真实编辑器试手，按测试 Mod 的 LP 开局，触控召唤，分别在 3D 与 2D 呼唤、倾听、鼓励场上伙伴，拒绝无效请求，检查原询问和未保存草稿 |
| [duel_match_smoke](../tools/duel_match_smoke.gd) | 使用项目示例卡组进入单打，检查主要阶段、重复点击代打、询问所属会话和终场结算 |

运行上面两个渲染用例时可临时设置 `$env:EGOPRO_CAPTURE_HUB = "1"`，截图写入 `.external/egopro-skill-ui/`。恢复原值后再次执行不留截图。卡面测试在独立进程中先强制使用内置包，随后禁用卡面包检查回退。参见[卡面字体与回退](UI_FONTS.md)。

## 后端覆盖范围

- [开局与宿敌](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.cs) 覆盖三种轮选、沿用旧卡组、真实交手、读档与 Mod 回退。[个人路线](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.Relationships.cs) 从真实初始好感验证约会门槛、单次加成、婉拒与确认。
- [角色进度](../backend/EgoPro.Backend.Tests/WorldProgressionTests.cs) 验证跨档隔离和旧记录归属。[断点更新](../backend/EgoPro.Backend.Tests/OpeningCheckpointRecoveryTests.cs) 核对同源开局恢复与错误来源拒绝。[邀约返回](../backend/EgoPro.Backend.Tests/DuelInvitationResumeTests.cs) 核对焦点、换档和对手离开。

- [开局](../backend/EgoPro.Backend.Tests/OnboardingFlowTests.cs)、[预组](../backend/EgoPro.Backend.Tests/StarterDeckQualityTests.cs) 和 [通用口上](../backend/EgoPro.Backend.Tests/GenericKojoTests.cs) 检查自由模式、签约续读、专属优先、Mod 路由与预组质量。
- [委托](../backend/EgoPro.Backend.Tests/WorldCommissionTests.cs)、[伙伴活动](../backend/EgoPro.Backend.Tests/PartnerActivityTests.cs) 检查分步目标、跨日保存、开销校验、热更与停用。
- [月账](../backend/EgoPro.Backend.Tests/MonthlyBillStoryTests.cs) 验证无账单、余额不足、纯延期、实际偿还、首次任务与收据重放。
- [本地玩家协议](../backend/EgoPro.Backend.Tests/LocalDuelWireTests.cs) 通过真实会话及构造的协议包检查连锁顺序、指示物分配与驳回重试。[剧场回程](../backend/EgoPro.Backend.Tests/WorldDuelReturnTests.cs) 和 [怪兽互动](../backend/EgoPro.Backend.Tests/DuelMonsterInteractionTests.cs) 检查对手、卡组库存、取消或断开、互动范围和单次结算。

- [询问恢复](../backend/EgoPro.Backend.Tests/DuelPromptRecoveryTests.cs) 覆盖排序名次转换、凑数、权重、驳回重试和跨局旧响应。[会话释放](../backend/EgoPro.Backend.Tests/DuelLifetimeTests.cs) 检查开局中止、停止排队以及重复销毁。
- [完整对局](../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs)、[会话](../backend/EgoPro.Backend.Tests/DuelBackendServiceTests.cs)、[协议跟踪](../backend/EgoPro.Backend.Tests/DuelClientPacketTrackerTests.cs) 覆盖单打、双打、提示和公开信息。
- EDO、KCG 的[事件转换](../backend/EgoPro.Backend.Tests/ModernEventTests.cs)检查公开位、帧尾和截断数据，[询问转换](../backend/EgoPro.Backend.Tests/ModernPromptTests.cs)检查阶段指令、连锁、凑数、排序与指示物，[查询转换](../backend/EgoPro.Backend.Tests/ModernQueryTests.cs)比对单卡、区域、全场记录和隐藏卡。协议转换测试使用托管序列化器和构造报文，实际加载原生库还要跑完整对局。
- [卡组](../backend/EgoPro.Backend.Tests/DeckEditorBackendTests.cs)、[角色文件](../backend/EgoPro.Backend.Tests/StudioRoundTripTests.cs)、[剧场续读](../backend/EgoPro.Backend.Tests/VnCheckpointTests.cs) 检查存取、分支及编辑保真。
- [经营和住家](../backend/EgoPro.Backend.Tests/ShopHouseholdTests.cs)、[迷宫](../backend/EgoPro.Backend.Tests/DungeonJourneyTests.cs)、[星域](../backend/EgoPro.Backend.Tests/AlterSphereJourneyTests.cs) 检查交易、跨日、领奖、移动、支付和读档。
- [热重载](../backend/EgoPro.Backend.Tests/ExternalProjectHotReloadAndLocalizationTests.cs)、[内容配置](../backend/EgoPro.Backend.Tests/EraTextAndViewDataTests.cs)、[打包服务](../backend/EgoPro.Backend.Tests/PackagingTests.cs) 检查语法错误回退、同键覆盖、命名参数与项目文件筛选。

## 剧场指令与资源条件

使用隔离工程执行后端测试。可用筛选器 `FullyQualifiedName~VnCheckpointTests|FullyQualifiedName~WorldDialogueContentTests|FullyQualifiedName~OpeningRivalsTests` 核对新旧剧场写法、选择和读档。

- [剧场指令用例](../backend/EgoPro.Backend.Tests/VnCheckpointTests.TheaterCommands.cs)检查站位和 CG 恢复、临时提示不重复、选项资源变动、非法数值与不重复消费。
- [本地化用例](../backend/EgoPro.Backend.Tests/WorldDialogueContentTests.cs)检查中英文标签、原因和分支 ID。用无学籍的示例角色测试校外选项。
- [季度赛历与校外入口](OPEN_CIRCUIT.md)目前仅有设计和交互原型。模拟晋级只验证页面状态，不计入实战覆盖。

## 双打与 AI 观战卡住时

先记录 EgoPro、YGOProSharp 和 EraScript 的提交、模式、卡组来源、已启用 Mod、操作系统及实际核心。区分“电脑没有行动”“对局等待决斗者应答”“演出队列没有消费”三种现象。以下是复现路径，未对当前版本给出通过结论。

1. 在隔离项目中以同一组示例卡组分别跑单打、决斗者与 AI 搭档双打、四个 AI 双打观战。记录最后正常的回合、阶段、行动席位和耗时。观战时检查是否出现了要求观众答复的弹窗。
2. 记录 `duel_session_created` 的 `ocg_engine`、会话 ID、最后一次公开询问的类型和 ID、最近演出的序号、队列长度、驳回或运行时错误。离开后重新开局，核对旧响应不会推进新局。只保存对该席位可见的信息。
3. 对照 [EgoOcgFullDuelTests](../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs) 中 `ego_ocg`、`edo`、`kcg` 的单打、双打搭档和双打观战。EDO 和 KCG 另有单打 AI 观战。各用例会核对实际会话引擎。`duel_match_smoke` 仅跑单打，后端双打测试也无法代替图形观战。
4. 用相同配置重跑已知可用的提交，记录上游版本是否也变动。切换[决斗核心](OCG_CORES.md)时，单独记录实际加载的库、版本、平台与同场景结果。将未安装、回退和未测分别标明。

## 发布前人工验收

- **存档隔离**。将 `EGOPRO_PROJECT_DIR` 指向独立测试项目。验证新档、迁移用旧档副本、切换角色、读档断点、关闭 Mod、重载失败和缺失资源后的恢复。
- **窗口与内容**。检查 1280 × 720、2560 × 1080、1080 × 2340、854 × 480、安全区和 200% 字号。对照浅色与深色主题、中英日长文本。测试脚本按窗口搭配部分主题和语言，需人工检查跨组合的遮挡和可读性。
- **输入与实机**。检查中文候选、软键盘遮挡、触摸滚动和拖牌、系统返回、切后台、手柄焦点、音频及卡组编辑帧率。合成输入未覆盖系统事件到游戏窗口之间的链路。
- **发行包**。按[构建与签名指南](CI_AND_RELEASE_GUIDE.md)核对许可附件、内置 Mod、独立项目、安装、覆盖升级和原生库。每次报告写明命令、平台、提交、通过与失败数量、跳过原因和未测项目，测试与发布记录分别保存。
