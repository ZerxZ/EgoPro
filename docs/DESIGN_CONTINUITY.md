# EgoPro 设计保留与迁移验收

**重写实现，保留决斗者熟悉的选择、反馈和后果。** 判断一条玩法是否迁入，要能从入口走到结果，再退出、读档或回到原位置。新工程用独立存档、页面路由和模块契约。归档仅供查阅行为，不参与新工程的编译、资源加载或存档读取。

本次对照依据为 2026 年 12 月 13 日 09:06 复测的改造前标题与大厅实机画面、[大厅操作源文件](../legacy/egopro/bridge/ui/lobby/MainLobbyHomeViews.cs)、[当时的玩法说明](../legacy/egopro/README.md)和[原重构计划](../legacy/egopro/docs/ROADMAP.md)。新版入口以[客户端路由](../apps/game/bootstrap/routes.gd)、[大厅流程](../modules/lobby/FrontDesk.cs)和[故事流程](../modules/story/Prologue.cs)为准。后续实施顺序见[重构路线](ROADMAP.md)。

- **可用**表示列出的具体操作已有新入口。平台、特殊数据和跨系统的额外验证单列在右栏。
- **部分**表示已有一段流程、独立模块或只读工具，仍缺少后续操作。
- **尚未迁入**表示新版暂无相应可玩路径。标明「原规划」的内容在上版也未完整交付。

## 先看第一分钟

旧版标题用夜色天文台、中央标志和「点击进入大厅」引出白天校园。大厅点亮后，左上回答“我正在用谁的档”，中央回答“今天谁在这里”，右侧回答“接下来做什么”。从标题进入大厅不应自动建档、发卡或推进故事。

旧截图的卡库数、牌组数、版本号和站位来自当时的本地环境。复验以当前实际载入数据为准。没有可用外部资源时，随附内容仍应能独立开局。

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| 标题与大厅分开 | **可用** · [标题](../apps/game/features/lobby/title/title.gd)可点背景或主按钮进入[大厅](../apps/game/features/lobby/home/home.gd)。设置和许可可单独打开。 | 分别用鼠标、触摸和手柄进入。弹窗打开时点击背景不能误进大厅。返回标题再进入仍是同一档案和站位。 |
| 大厅的操作位置 | **部分** · [布局](../apps/game/features/lobby/home/home_layout.gd)保留左侧换人、中间立绘、右侧故事与出战入口、底部常用操作。卡组、试手、自由决斗、观战和人物可直接进入。 | 补齐创作工坊及外部素材入口。旧版点击卡数进入外部设置，新版当前进入试手。接回外部来源时要明确区分卡池和持有量。 |
| 当前决斗者与值班成员独立 | **部分** · [当前档案](../modules/lobby/FrontDesk.cs)和[大厅偏好](../modules/lobby/HomeSelection.cs)分别处理故事角色、自由用牌和站位。未建档时左上可创建，建档后显示姓名、日期和 DP。 | 建 A、B 两档，继续 A 后只浏览 B，再换人、换自由牌、观战并重启。继续入口仍应进 A。补齐跟随当前档的头像与性别显示。 |
| 设置与主题 | **部分** · [大厅设置](../apps/game/features/lobby/home/options.gd)有减少动效和桌面全屏选项，另有许可说明。现有[共享样式](../modules/egogui/godot/skin.gd)负责浅色界面。 | 沿用[旧主题约定](../legacy/egopro/data/ui/README.md)，从默认浅空蓝切到深色再重启。逐页验证对比度、弹窗焦点及偏好保存，新增主题不能改变操作顺序。 |

## 从签约到第一封回信

上版的[箱庭设定](../legacy/egopro/docs/EGOALTERSPHERE_DESIGN.md)把前任店主失踪、遗产卡店、涂山契约、宿敌和街区经营连在一起。新版《潮汐来信》先让决斗者沿旧港的时差查信。起手路线要能解释店铺为何交给自己、谁在等自己选牌、选完以后能去哪里。

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| 涂山三姐妹先出场 | **可用** · 新游戏从[包内开场配置](../content/projects/starcity/data/pack.erc)进入[涂山契约](../content/projects/starcity/scripts/scenes/welcome_tushan.erk)。清芷核账、若桃交钥匙、绯樱引出两位宿敌，随后登记。 | 逐句阅读与跳过都能登记。离开登记或选牌页不产生半份档案。继续已建档的故事时不重发初始资源。 |
| 剧情与大厅台词回看 | **可用** · [当前场景](../modules/story/Reading.cs)按进度过滤已完成台词，略过 `LOG: false`。合说只占一行。[回看](../apps/game/features/story/dialogue/history.gd)期间暂停播放，关闭后恢复焦点。 | [实机检查](../apps/game/checks/dialogue_check.gd)覆盖第一句无入口、第二句回看、返回与计时暂停。跨场景归档和回滚不在本次范围内。 |
| 身份登记和[三副牌轮选](../legacy/egopro/docs/RIVAL_ART_AND_STORY.md) | **可用** · [登记](../apps/game/features/profiles/registration/)后，林飒和白栞在[柜台读信](../content/projects/starcity/scripts/scenes/intro.erk)。[确认卡组](../apps/game/features/decks/draft/)才创建档案，[轮选脚本](../content/projects/starcity/scripts/deal.ers)把另两副分给宿敌。 | 三种首选各建一档，核对三人不撞牌。改自由用牌后重读故事，宿敌和自己的配方均不被覆盖。上版沿用自建卡组的快速路线另行验收。 |
| 居民独立于宿敌 | **可用** · [涂山清芷、绯樱、若桃](../content/projects/starcity/data/residents/)随主包提供。[龙宫青璃、青音、青夜](../content/mods/ryugu_sisters/README.md)来自可选住民包。两组均支持个人对白和三人初遇。[个人会话](../content/mods/ryugu_sisters/scripts/scenes/talk_ryugu_aori.erk)里的 `@TEXT` 提供问候与可选题词，不占剧情句数。场景写到最后一句即结束，提前退出用 `@RETURN`。龙宫包在「换人 → 纪念卡」支持纪念卡和怪兽卡，怪兽卡可切换卡框、全身图和全身图带效果版。透明立绘独立于冰晶背景，竖屏可翻页，浏览不改变选择。 | 核对四类性别的[称呼替换](../modules/story/Reading.cs)。不载入龙宫包时仍能签约。参照[上版龙宫设计](../legacy/egopro/mods/ryugu_sisters/README.md)，龙威和神抽只参与对白，不能改变抽牌。地图位置、每位住民的个人卡组与约战尚未迁入。 |
| 选择出场成员 | **可用** · [舞台与换人](../apps/game/features/lobby/cast/)支持一至三人、整组选择、混搭、拖动轮换和点选。只有出场成员集合与[群聊剧本](../modules/lobby/Reception.cs)发言人匹配才进入群聊。 | 单独点青璃、整组点「一起聊」、混搭后取消并重开，核对姓名、发言人和站位。禁用已选角色所属的包后应回到可用阵容。 |
| 调查、代班与回信 | **可用** · [今日行程](../apps/game/features/world/city/)可送货、请喝热可可或代班。逐句确认后由[世界模块](../modules/world/Campaign.cs)结算，线索跨日保留。收齐后可[选择回信](../apps/game/features/story/letter/)。[信件正文](../content/projects/starcity/scripts/text/chapter.erk)与[结局末句](../content/projects/starcity/scripts/scenes/reply_wait.erk)均从 `@TEXT` 读取。 | 新档 600 DP，三项分别加 120、减 80、加 200，全部完成后为 840 DP。中途返回不结算。两档分别选等候和搭船，读档重看不能改写选择或重复获利。 |
| 卡店契约的长期后果 | **尚未迁入** · [旧序章与月账](../legacy/egopro/scripts/kojo/tushan_onboarding.erk)含还账、带路和试炼。新版先呈现钥匙与月账的来历。 | 单独确认两亿 DP 契约的账本、还款和月末处理。先验证读档后只扣一次。初始手头 DP、契约余额和经营净收入分开显示。 |
| 立绘剧场、图鉴与互动名单 | **部分** · [对话页](../apps/game/features/story/dialogue/)有说话人、推进、返回和活动确认。大厅同台、故事同行、同室互动和双打搭档仍需分别处理。 | 沿用[原剧场](../legacy/egopro/frontend/rpg/era_rpg_stage.gd)和[初遇设计](../legacy/egopro/docs/TUSHAN_SISTERS_ART_AND_DESIGN.md)。从多人聊天查卡再返回原句，切换立绘不丢选项。验证日志、CG、任务、紧急通知与站位互不干扰。 |

## 把日常接回世界

新增规划 [女儿成长与亲子生活](FAMILY.md) 尚未实装。验收时从同一次邀请分别体验共同出席和事后听她转述，确认次日记忆、住家物件和读档结果一致。女儿保留自己的日程和选择。

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| [同一张地图](../legacy/egopro/frontend/rpg/world_map.gd)连接住家、建筑和街区 | **尚未迁入** · 当前行程按活动进入，地点来自故事描述。 | 从楼上到一楼卡店，再去旧港。预览不移动人。201 店长住处与若桃安排的 204 保留不同地点。建筑头像按实际在场者显示，访客意向另列。 |
| [公寓、装修和公共商铺](../legacy/egopro/frontend/rpg/residence_panel.gd) | **部分** · [居民模拟](../modules/simulation/README.md)有独立租约和占用校验。正式世界还缺住户分配、装修和扩建操作。 | 安排入住后升级公寓、增加一层店面、跨月读档。相同楼栋与户号不能重复出租。大规模重建用 [Arch 实验](../labs/arch/README.md)对照。 |
| [居民日程与次日口上](../legacy/egopro/docs/NPC_SCHEDULES.md) | **部分** · [日历](../modules/simulation/DistrictCalendar.cs)可单独计算周期与冲突。故事里的结束今天尚未驱动全城居民。 | 周五试牌遇上值班，两人共同改约。决斗者缺席时也能赴约，次日只在双方完整出席后回忆。验证周月年边界及三档九级的低频居民。 |
| [卡店交易](../legacy/egopro/frontend/rpg/shop_market.gd)、[开包收据](../legacy/egopro/docs/PACK_RECEIPTS.md)和[发行年表](../legacy/egopro/docs/SHOP_RELEASE_BROWSER.md) | **尚未迁入** · [收支检查](../modules/economy/Balance.cs)服务于活动。卡店代班只结算事件 DP。 | 先验单包、十连、持有密封品与固定预组。揭示中断后回同一收据。再验售卡、拆组、回购、赠礼与店员代售。OCG 与 TCG 的地区、日期和商品版本分别保留。 |
| 个人、创业与势力自由切换 | **尚未迁入，原规划** · [旧路线](../legacy/egopro/docs/ROADMAP.md)提出共用世界和区域 4X。 | 从一个街区开始，个人开店后加入或建立势力。切换管理范围不复制库存、不重置时间和身份，独自生活仍能完成日常。 |

## 卡组、决斗与学院

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| [原创卡组](../legacy/egopro/docs/ORIGINAL_DECKS.md)与试手 | **部分** · 新版有 [61 张卡的定义](../content/projects/starcity/data/cards/)、[三套开局预组](../content/projects/starcity/data/decks/)、[三套自由预组](../content/projects/starcity/data/free_decks/)和[五张试抽](../apps/game/features/decks/practice/)。机甲同调、星咏超量、宙隙融合。自由共鸣构筑含灵摆与连接。启用[龙宫包](../content/mods/ryugu_sisters/README.md)后共 64 张卡、7 副预组。三姐妹各限一张，共用青眼字段及青眼白龙附加卡名。 | 复核同名跨区合计最多三张，额外卡组为空时也能试抽。逐套确认起手与实际发动条件，龙宫三人联动仍需实战逐项验收。 |
| [构筑编辑与禁限表](../legacy/egopro/docs/DUEL_CONTROLS.md) | **部分** · [工坊](../apps/game/features/decks/workshop/)恢复左检视、中牌盘、右卡池和紧凑双栏。预组与卡池默认按怪兽、魔法、陷阱排列，小卡用加粗色框区分类别，导入与个人配方保留原顺序。支持五类统计、右键加减、拖放换序与换区、收藏、历史、关联、多条件筛选、[多表切换与限张检查](../modules/decks/README.md#外部禁限表)、撤销重做、试手、YDK／YDKE、三卡封面、自组存盘及试战。 | 保留旧版仅本组筛选、未知卡查号、横屏效果预览与窄屏返回。外表选择仅限本次会话。已用一万条模拟记录检查卡位复用。[本地卡库](../modules/decks/README.md#本地卡库)支持桌面 MDPro3、YGOPro 和 YGOPro2 分别指定目录，保留旧版 YGOProMobile 的 `cards.cdb` 与 `pics.zip` 目录组织。安卓改用系统授权目录，待真机复核。新增首次排序、附加卡库、重启自动导入和同号卡缺图回退。再次进工坊直接展示本地卡，后台导入完成时保留进行中的搜索。右栏按名、编号与卡文查卡，直接拖入牌盘。右栏和独立浏览均支持连续滚动、列表与网格原位切换。选中项滚出视口后仍可读效果。独立浏览保留缩图先显和离页取消。整卡图沿用原比例，方形插画使用当前卡框。缺图仍能看效果，外部卡可临时构筑并导出。外部效果脚本、真机触控、完整卡盒装扮、借组与补卡后返回原关待做。 |
| 卡片检视 | **可用** · [卡框版、全身图版、全身图带效果版](CARD_FRAMES.md)均提供 Ego 和 RD 系列。Ego 卡名居中，RD 左排标题，星阶和红蓝攻守位于插画底边。默认 Ego 全身图，工坊、试手、对局共用样式偏好。[对局查卡](../apps/game/features/duel/cards/inspector.gd)以小图并列卡名，优先显示效果。放大时卡面保留唯一底印，正文可独立滚动，可查看原画、灵摆双刻度和连接箭头。两种印字版用连续渐变承接图文。超长段落在卡面省略，详情保留全文。本席确认发动的效果按段打钩。场上用实心三角表示连接方向。共享图标着色器可由前端换色。 | 核对怪兽、魔法、陷阱、长卡文、横竖图与减少动态效果。小图和里侧卡保持静态。异刻度批量灵摆召唤待接入。手机实机与 200% 字号待验。 |
| 原生 AI 观战 | **可用** · [大厅观战](../apps/game/features/duel/arena/)和[无头入口](../modules/duel/README.md)共享原生房间。两席和四席可重复选牌，四席独立换人，按实际先攻与交接展示行动者。恢复对角共享 LP、中央牌桌、手牌背面与右下播放控制。抽卡和发动口上绑定实际发言席，宽屏使用[静态头像小窗](../apps/game/features/duel/speech/rival_strip.gd)，在同队一侧淡入淡出。公开模式只可检视场上公开卡。本地明牌模式可在开局前选择，按实际持牌席展示双方手牌，点[看牌](../apps/game/features/duel/scout/)查看各自的开局配方。已复验暂停离场、重开单打、双打、原阵容再战及共享 LP 结算。原生换牌演练覆盖洗手和牌顶排序。匿名重排保留原占用场格及卡背。 | [公开帧](../modules/duel/Protocol/SpectatorTrace.cs)排除私有询问与手牌，故障只保留最后公开盘面和简短原因。已核对桌面模拟挂起时保持手动暂停，以及四席明牌观战和接管搭档待答时的[断线与再战](TESTING.md#断线与再战)。真实设备挂起恢复待验。空回合不能单独判定卡手。 |
| [亲自参战与搭档](../legacy/egopro/docs/DUEL_CONTROLS.md) | **部分** · [自由决斗](../apps/game/features/duel/match/)可对 WindBot 单打，另有[搭档双打](../modules/duel/README.md#搭档双打)。A2 可独立操作、共享手牌和配方、由玩家接管或启用智能保护。保留四席独立选择、共享 LP 和换人交接。[交接条](../apps/game/features/duel/match/turn_banner.gd)显示移交席位，手牌整扇换入，左下显示操作权。[搭档确认](../apps/game/features/duel/match/partner_review.gd)可查卡、切回场面看提议位置和改选，多张同名场卡按位置和顺序区分。发动前可对照当前、预计支付和剩余 LP，低余额另有提示。短数字和分支由[中央选择窗](../apps/game/features/duel/match/center_prompt.gd)逐次应答，结算中可查看对应卡片后返回。横屏默认全景、查卡侧栏和对角 LP，V 切斜视或俯视，手牌与场牌用[金色和蓝色轮廓](../apps/game/features/duel/match/action_light.gd)提示可发动和其他合法动作。开局双方亮拳，发牌逐张翻面，明牌怪兽先放大再落场，单张同调怪兽按卡面等级点亮[星轨](../apps/game/features/duel/match/entrance.gdshader)。按 F 或点倍率可在真人对局中切换标准与快速动画，保留当前询问。常用动作贴近卡片显示，场上单选点亮起的场格。牌堆与多目标用[横向选卡窗](../apps/game/features/duel/match/card_choice.gd)，查卡与收起保留选择。攻守用[竖牌与横牌](../apps/game/features/duel/match/position_button.gd)并排选择。保留右键取消、拖动盖放与攻击、[三档时点](../apps/game/features/duel/match/timing_switch.gd)与按住覆盖。按[真实事件](../modules/duel/Protocol/ResolutionTrace.cs)亮牌、圈出对象、显示破坏或离场去向和 LP，战报可回看对应段落。沿用按住牌桌暂留和轻点快进，[逐步查看](../apps/game/features/duel/match/cue_strip.gd)保留当前来源卡和连锁序号。暂停时可查效果与已播放的记录。保留[原版场卡移动](../legacy/egopro/frontend/duel/duel_board_2d.gd)的起落格与防重复入场，新增[换边指引](../apps/game/features/duel/match/control_shift.gd)和里侧遮蔽。备战独立换人，角色[口上特写](../apps/game/features/duel/speech/)跟随确认事件，未读取 WindBot 的自由聊天。 | 同名多选、牌顶排序、指示物分配、双值素材和逐项组建五环已跑原生 Lua。素材暂选保留固定数值，撤回重新计算。[五环实机](../apps/game/checks/chain_check.gd)用金光指示处理环，红叉与紫斜线分别标明发动无效和效果无效。中央卡面与侧栏均可查当次效果。继续核对独立 SortChain 消息、多人联机双打、换副、卡灵交互与 2D/3D 切换。打开战报再返回原询问，已选顺序不变，不重复回复。再逐核心验证 [EDO 与 KCG](../legacy/egopro/docs/OCG_CORES.md)。 |
| [星讯、学院与季度赛事](../legacy/egopro/docs/CITY_LINK.md) | **尚未迁入** · 旧港回信已能完成，仍缺星讯频道、公共车库、学院档案室和 WC 成绩。 | 未入学也能读线、借车、开店和报名。比赛胜负都能凭真实终场回执查档。先恢复公开训练课，再单独验收原规划中的完整骑乘规则、人物技能与年度赛。 |

## 创作与设备

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| EraScript 内容分层、Mod 与热载 | **部分** · [内容加载](../modules/content/PackReader.cs)分离配置、发牌规则和对白。[住民扩展](../modules/content/ContentAddons.cs)与[游戏资源读取](../apps/game/bridge/PackFiles.cs)有受限的合并范围。大厅热载重读当前资源。 | 参照[旧内容边界](../legacy/egopro/docs/ERASCRIPT_ARCHITECTURE.md)，重复 ID、失效立绘要定位到来源并保留上次有效画面。进一步验证外部项目、启用顺序、换语种和主题覆盖。 |
| 作者工具 | **部分** · [独立工作台](../apps/workbench/README.md)可按居民、宿敌、活动和场景检阅与预览。 | 验证角色落到建筑、写开场、隔离试玩、撤销再打开。地图与可视化编辑属于原规划。[CardForge](../legacy/egopro/docs/CARD_AUTHORING.md)的声明、Lua 差异、卡面和试局也要另验。 |
| 移动、焦点和输入法 | **部分** · [宿主](../apps/game/bootstrap/entry.gd)处理安全区和返回，[登记页](../apps/game/features/profiles/registration/registration.gd)用原生输入框。 | 以[上版界面回归](../legacy/egopro/docs/TESTING.md)检查真机输入法候选、旋屏、触摸惯性、手柄和 200% 字号。输入时不触发全局快捷键，关闭弹窗回原焦点。窗口模拟单独记录。 |

## 怎么复验

1. 用[隔离测试入口](../tools/verify.ps1)运行结构、编译、测试和[序章操作](../apps/game/checks/prologue.gd)。渲染模式覆盖横屏、竖屏和超宽，按需用 `-Shots` 留下相关页面。不要复用个人档案。
2. 按变更选择标题、大厅、涂山签约、龙宫换人、试手、街区回信或观战结算，避免重复保存全流程。记录版本、屏幕尺寸、启用的 Mod 和操作顺序。截图只能证明所见画面，涉及扣款、存档与可见性时还要核对状态。
3. 同一项至少测一次反例，例如预览后返回、关掉扩展或在结算前退出。只有入口、结果和返回路径都能复验，再更新状态。新工程的报告独立记录，旧版的测试场次和通过数仅作历史对照。
