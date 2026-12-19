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
| 大厅的操作位置 | **部分** · [布局](../apps/game/features/lobby/home/home_layout.gd)保留左上档案、中央立绘与横滑、右侧故事和问候。[底栏](../apps/game/features/lobby/home/home_dock.gd)用单色剪影进入卡组、试手、自由决斗、观战、人物选择和读档。悬停和聚焦用主题提示色及下划线，减少动效时保留标记。左下打开章节。 | 补齐创作工坊及外部素材入口。旧版点击卡数进入外部设置，新版当前进入试手。接回外部来源时要明确区分卡池和持有量。 |
| 当前决斗者与值班成员独立 | **部分** · [当前档案](../modules/lobby/FrontDesk.cs)和[大厅偏好](../modules/lobby/HomeSelection.cs)分别处理故事角色、自由用牌和站位。未建档时左上可创建，建档后显示姓名、日期和 DP。 | 建 A、B 两档，继续 A 后只浏览 B，再换人、换自由牌、观战并重启。继续入口仍应进 A。补齐跟随当前档的头像与性别显示。 |
| 设置与主题 | **部分** · [设置](../apps/game/features/lobby/home/options.gd)保留减少动效、全屏与卡牌外观，新增三套[主题](../content/projects/starcity/data/themes/)与自选三色。已检查设置预览、取消、重载和回到默认，保留玩家调色。 | 核对极端配色、手柄、放大字体及长译名。扩展包只能追加主题，不能修改交互顺序。 |

## 从签约到第一封回信

上版的[箱庭设定](../legacy/egopro/docs/EGOALTERSPHERE_DESIGN.md)把前任店主失踪、遗产卡店、涂山契约、宿敌和街区经营连在一起。新版《潮汐来信》先让决斗者沿旧港的时差查信。起手路线要能解释店铺为何交给自己、谁在等自己选牌、选完以后能去哪里。

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| 涂山三姐妹先出场 | **可用** · 新游戏从[包内开场配置](../content/projects/starcity/data/pack.erc)进入[涂山契约](../content/projects/starcity/scripts/scenes/welcome_tushan.erk)。清芷核账、若桃交钥匙、绯樱引出两位宿敌，随后登记。 | 逐句阅读与跳过都能登记。离开登记或选牌页不产生半份档案。继续已建档的故事时不重发初始资源。 |
| 剧情与大厅台词回看 | **可用** · [当前场景](../modules/story/Reading.History.cs)按进度过滤已完成台词，略过 `LOG: false`。合说只占一行。[回看](../apps/game/features/story/dialogue/history.gd)期间暂停播放，关闭后恢复焦点。 | [实机检查](../apps/game/checks/dialogue_check.gd)覆盖第一句无入口、第二句回看、返回与计时暂停。「从这里读」重放当前场景内选中的整句，保留最远已读位置，不能跨越隐藏台词或回滚结算。 |
| 续读与自动播放 | **可用** · [书签](../modules/profiles/Storage/ReadingStore.cs)保存当前句的位置、拍号及已读范围，回看暂停自动翻页。「跳过已读」停在未读句或活动结算前。 | [重启与换档测试](../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs)校验活动不会重复提交。重启后按句恢复，当前句内从头显示。 |
| 身份登记和[三副牌轮选](../legacy/egopro/docs/RIVAL_ART_AND_STORY.md) | **可用** · [登记](../apps/game/features/profiles/registration/)后，林飒和白栞在[柜台读信](../content/projects/starcity/scripts/scenes/intro.erk)。[确认卡组](../apps/game/features/decks/draft/)才创建档案，[轮选脚本](../content/projects/starcity/scripts/deal.ers)把另两副分给宿敌。 | 三种首选各建一档，核对三人不撞牌。改自由用牌后重读故事，宿敌和自己的配方均不被覆盖。上版沿用自建卡组的快速路线另行验收。 |
| 居民独立于宿敌 | **可用** · [涂山清芷、绯樱、若桃](../content/projects/starcity/data/residents/)随主包提供。[龙宫青璃、青音、青夜](../content/mods/ryugu_sisters/README.md)来自可选住民包。两组均支持个人对白和三人初遇。[个人会话](../content/mods/ryugu_sisters/scripts/scenes/talk_ryugu_aori.erk)里的 `@TEXT` 提供问候与可选题词，不占剧情句数。场景写到最后一句即结束，提前退出用 `@RETURN`。龙宫包在「人物 → 纪念卡」支持纪念卡和怪兽卡，怪兽卡可切换卡框、全身图和全身图带效果版。透明立绘独立于冰晶背景，竖屏可翻页，浏览不改变选择。 | 核对四类性别的[称呼替换](../modules/story/Reading.cs)。不载入龙宫包时仍能签约。参照[上版龙宫设计](../legacy/egopro/mods/ryugu_sisters/README.md)，龙威和神抽只参与对白，不能改变抽牌。地图位置、每位住民的个人卡组与约战尚未迁入。 |
| 选择出场成员 | **可用** · [舞台与换人](../apps/game/features/lobby/cast/)支持一至三人、整组选择、混搭、拖动轮换和点选。只有出场成员集合与[群聊剧本](../modules/lobby/Reception.cs)发言人匹配才进入群聊。 | 单独点青璃、整组点「一起聊」、混搭后取消并重开，核对姓名、发言人和站位。禁用已选角色所属的包后应回到可用阵容。 |
| [街区练习桌](../legacy/egopro/docs/SOLO_DESIGN.md) | **部分** · [练习桌](../apps/game/features/world/challenge/)沿用[星光首战](../legacy/egopro/data/solo/01_starlight.erc)的免费借组与首胜奖励（180 DP 和一包密封的星辉新星）。点借组封面看牌、试抽，挑战白栞，终场返回同一任务。落败也留记录，退出或中断不发奖。 | 实机核对过离场、重开、败局、回原任务和读档。首次胜利、重复胜利与写失败重试经领域测试验证。已接入自组路线与独立的 180 DP 首胜奖励，同一档可持新卡再战、读档后回看最近一场公开盘面。完整协议录像尚未迁入。 |
| 调查、代班与回信 | **可用** · [现场互动](../apps/game/features/world/city/)与[练习桌便签](SANDBOX_FLOW.md)可为同一张票根提供不同来历。白栞可收下厨房的热饮，或由玩家在现场付 80 DP。手记跨日保留，[回信](../apps/game/features/story/letter/)寄出锁定信尾，当日留回执，次日起可主动拆信与重读。 | [两份隔离档实玩](FLOW_LOOPS.md)都完成配牌和送货，败局贴票根余 920 DP，现场请客余 840 DP。两种信尾均核对跨日读档。后续验收同住者赴约。 |
| 卡店契约的长期后果 | **部分** · 保留[旧序章](../legacy/egopro/scripts/kojo/tushan_onboarding.erk)的两把钥匙与两亿 DP 契约。[签约](P3.md#公寓产权与地下室设计交接)同时继承公寓与卡店，资金三选一。已核对免费改名、分项还款、读档与营业簿。 | 月末处理、带路和试炼未迁入。接手后无周期物业费。 |
| 立绘剧场、图鉴与互动名单 | **部分** · [对话页](../apps/game/features/story/dialogue/)底部渐变区显示说话人和正文，右上用自动与菜单，回看独立显示。普通末句轻点结束，签约、选择与活动确认保留明示操作。大厅同台、故事同行、同室互动和双打搭档仍需分别处理。 | 沿用[原剧场](../legacy/egopro/frontend/rpg/era_rpg_stage.gd)和[初遇设计](../legacy/egopro/docs/TUSHAN_SISTERS_ART_AND_DESIGN.md)。从多人聊天查卡再返回原句，切换立绘不丢选项。验证日志、CG、任务、紧急通知与站位互不干扰。 |

## 把日常接回世界

[女儿成长与亲子生活](FAMILY.md) 在 201 客厅自愿开启。决斗者收养的女儿是龙族决斗精灵。首周已核对亲历、陪看、转述、失约后补约和读档重看。第二周起按独立作息相遇，点立绘或左栏可一起画画、摆牌、练解说。已核对与室友同室、切换会话撤销、每周一次、跨周换题和第 91 天的季度统计。年龄成长和亲子搭档待接入。

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| [同一张地图](../legacy/egopro/frontend/rpg/world_map.gd)连接住家、建筑和街区 | **部分** · [探索街区](P3.md)连接 201、公寓、卡店、滨海街区、旧港与星光卡牌咖啡馆。已[实测](../apps/game/checks/outing_check.gd)日历预览不移动、到场旁听、重载与次日回忆。 | 从楼上到一楼卡店，再去旧港。预览不移动人。201 店长住处与出租房分开。建筑头像按实际在场者显示，访客意向另列。 |
| [沙盒菜单](SANDBOX_FLOW.md#让玩家判断下一次点击的含义) | 住宅与街区通过右上角菜单进入返回确认，默认取消。左侧返回只退出局部浏览。签约前与购物车未结账时另有提示。 | 桌面实机确认取消保留购物车，返回后继续沙盒，核对位置、时间、余额和布置。Android 系统返回待真机复核。 |
| [201 房间布置](P3.md#自定义住宅) | **部分** · 自宅可改名、换采光、摆放物件与初始卡画。六间卧室的布景可独立选择。 | 取消不写档，过夜和重启后保留布置。卡画不占库存，门与家具仍可点击。固定家具暂不可移动。 |
| [公寓、装修和公共商铺](../legacy/egopro/frontend/rpg/residence_panel.gd) | **部分** · [居民模拟](../modules/simulation/README.md)有独立租约和占用校验。已[实测](../apps/game/checks/housing_check.gd)七间房选房，双户入住、外出、换房、续租、逐夜入账与到期腾房。保留每层八间，支持逐户定价、长期免租与当面重签。[实收与欠租](P3.md#居民钱包与租金对账)跟随住户，退租后再见面也能补交。B1 可进货、调拨、扩建仓库和查看空车位。已核对三楼增建、空房装修、跨层换房和次日收租。四名成年申请人也可改为 201 室友，独占卧室、在公共区相遇。[楼栋管理](P3.md#楼栋街坊与一楼商铺)与一楼商铺已实测增建、同号迁居、取消、街坊返家协商和次晨分账。[满租检查](../apps/game/checks/full_house_check.gd)走通 175 户逐户签约、换日读档。退租街坊可在主楼 09:00 补交。车辆存取归 P5。 | 安排入住后升级公寓、增加一层店面、跨月读档。相同楼栋与户号不能重复出租。大规模重建用 [Arch 实验](../labs/arch/README.md)对照。 |
| [居民日程与次日口上](../legacy/egopro/docs/NPC_SCHEDULES.md) | **部分** · [日历](../modules/simulation/DistrictCalendar.cs)驱动工作日和周末六人行程，次晨从 201 出发。[试牌邀约](P3.md#白栞的试牌邀约)实机走通同日改约、错过后补约、读档过夜和次日入座。排班与赴约互斥。到店[询价](P3.md#顾客询价)按本人卡组或稀有度偏好选卡，交货才更新收藏与营业簿。 | 已核对双宿敌分时约战、周五无人旁听与亲历、次晨两种回忆和多人到货。[街区日历](P3.md#街区日历)支持隔周、月内多周、月末和年末替换。[九级时钟](../tests/EgoPro.World.Tests/IdleClockTests.cs)与[千户跨年](../tests/EgoPro.World.Tests/CityScaleTests.cs)已在模拟层核对。正式世界按三个时段推进，[满租存档](../tests/EgoPro.Journey.Tests/NeighborTests.cs)已核对 175 户。千户实玩未验。 |
| [卡店交易](../legacy/egopro/frontend/rpg/shop_market.gd)、[开包收据](../legacy/egopro/docs/PACK_RECEIPTS.md)和[发行年表](../legacy/egopro/docs/SHOP_RELEASE_BROWSER.md) | **部分** · [卡店](../apps/game/features/world/booster/)沿用星辉新星单包 80 DP、五张与末张保底。恢复单包与十连，支持中间数量、先看收录与概率、存放或拆库存。整排预览、撕封、按卡位翻看、同卡汇总与按款重播。综合包、三款主题包分库存。横幅货架按分类浏览，卡名和卡号可查商品，卡包和整盒预组可同车勾选下单。新增[店主货架](../apps/game/features/world/retail/)，六款预组可进货、改价、下架、按预算销售。 | 已核对取消、跨包保底、滚动查卡、回看不重扣、预算不足与真实收款。个人可独立购买、取消拆组和确认入库。故事缺卡直达固定预组或随机包，已复验返回草稿的卡位、筛选与滚动位置。店员已可代售。待做多单历史与赠礼。OCG 与 TCG 的地区、日期和商品版本分别保留。 |
| 散卡交易与开店 | **部分** · 「卡店 → [散卡店](../modules/story/SingleCounter.cs)」提供滚动展柜、批量上架、买入、卖出和回购。个人补卡与接客分开，店主选择三档标价并确认收款。 | 已[实测](../apps/game/checks/singles_check.gd)供应商原价回购、顾客预算与取消收款。已验证跨筛选批量上架、末格撤回及集卡客按时到店。[自动营业](P3.md#自动营业与展柜流水)支持顾客看卡、按时段成交、闲置副本补货和两日流水。已接入[店员代售](P3.md#店员与交班)、结班工资和街区订单。 |
| 卡店流水与角色日常 | **部分** · [营业簿](P3.md#营业簿与角色收支)区分柜台净收和角色收支，显示未成交原因与公开行程。 | [实机](../apps/game/checks/automation_check.gd)核对手动进货、个人买包、两次自动补货和换日。待做库存成本与月账。 |
| 整件零售与店主构筑 | **部分** · 「卡店 → [店主货架](../apps/game/features/world/retail/)」保留预组柜台与个人拆组。密封卡包、个人整盒、按保存配方装盒的自组均能上架、调价、撤回和成交。 | [实机](../apps/game/checks/goods_check.gd)核对三区卡表、下架余货和营业簿。[定向测试](../tests/EgoPro.Journey.Tests/ShopGoodsTests.cs)覆盖时段成交、缺卡与读档。[自动经营](../apps/game/checks/automation_check.gd)支持每日营业、按品类补货、预算及保留余额。综合成本日结待接入。 |
| 个人、创业与势力自由切换 | **尚未迁入，原规划** · [旧路线](../legacy/egopro/docs/ROADMAP.md)提出共用世界和区域 4X。 | 从一个街区开始，个人开店后加入或建立势力。切换管理范围不复制库存、不重置时间和身份，独自生活仍能完成日常。 |

## 卡组、决斗与学院

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| [原创卡组](../legacy/egopro/docs/ORIGINAL_DECKS.md)与试手 | **部分** · 新版有 [61 张卡的定义](../content/projects/starcity/data/cards/)、[三套开局预组](../content/projects/starcity/data/decks/)、[三套自由预组](../content/projects/starcity/data/free_decks/)和[五张试抽](../apps/game/features/decks/practice/)。机甲同调、星咏超量、宙隙融合。自由共鸣构筑含灵摆与连接。启用[龙宫包](../content/mods/ryugu_sisters/README.md)后共 64 张卡、7 副预组。三姐妹各限一张，共用青眼字段及青眼白龙附加卡名。 | 复核同名跨区合计最多三张，额外卡组为空时也能试抽。逐套确认起手与实际发动条件，龙宫三人联动仍需实战逐项验收。 |
| [构筑编辑与禁限表](../legacy/egopro/docs/DUEL_CONTROLS.md) | **部分** · [我的卡组](../apps/game/features/decks/library/)保留三张封面扇形展示、独立牌盒、空白草稿和明确的出战确认。工坊配方与客户端目录共用牌盒。大厅分列内置、自组、启用的 Mod 和三个桌面客户端，按来源筛选，标明 Mod 名和 WindBot 预组。客户端文件各自打开副本。[工坊](../apps/game/features/decks/workshop/)恢复左检视、中牌盘、右卡池和紧凑双栏。预组与卡池默认按怪兽、魔法、陷阱排列，小卡用加粗色框区分类别，导入与个人配方保留原顺序。支持五类统计、右键加减、拖放换序与换区、收藏、历史、关联、多条件筛选、[多表切换与限张检查](../modules/decks/README.md#外部禁限表)、撤销重做、试手、YDK／YDKE、三卡封面、自组存盘及试战。 | 保留旧版仅本组筛选、未知卡查号、横屏效果预览与窄屏返回。外表选择仅限本次会话。已用一万条模拟记录检查卡位复用。[本地卡库](../modules/decks/README.md#本地卡库)支持桌面 MDPro3、YGOPro 和 YGOPro2 分别指定目录，保留旧版 YGOProMobile 的 `cards.cdb` 与 `pics.zip` 目录组织。安卓改用系统授权目录，待真机复核。新增首次排序、附加卡库、重启自动导入和同号卡缺图回退。再次进工坊直接展示本地卡，后台导入完成时保留进行中的搜索。右栏按名、编号与卡文查卡，直接拖入牌盘。右栏和独立浏览均支持连续滚动、列表与网格原位切换。选中项滚出视口后仍可读效果。独立浏览保留缩图先显和离页取消。整卡图沿用原比例，方形插画使用当前卡框。缺图仍能看效果，默认卡池混合内置、Mod 与本地卡，客户端公共配方和 YgoMaster 预组可打开、保存、重载并试手。故事工坊可查缺卡、从最近一包加卡并带回原关。MDPro3 和 YGOPro 公共预组可直接载入故事草稿，支持混编与撤销。保存后城市试抽和自组挑战共用该角色配方，移走卡库保留编号和位置。已用模拟手柄事件核对加减、查卡和焦点恢复。实体手柄、真机触控和完整卡盒装扮待验收。卡库管理位于我的卡组，查卡保留原图并按当前卡框排版。工坊单打、街区自组和自由决斗真人单打及双打可单局授权同源脚本。只有街区自组挑战计入自组首胜。[YGOPro2 观战](../apps/game/features/duel/arena/ygopro_source.gd)支持同一安装中任选两席或四席卡组，按名称筛选和逐局确认脚本。[混编观战](TESTING.md#混编观战)和自由决斗共用同一牌盒，支持单打、双打各席选组和重复配方。备战以人物和卡组封面区分换人、换组，蓝红席签对应两队，开局按钮聚焦和悬停时沿用同一前景色。不可用的客户端牌组保留原因，退出选组或取消授权保留原阵容。 |
| 卡片检视 | **可用** · [卡框版、全身图版、全身图带效果版](CARD_FRAMES.md)均提供 Ego 和 RD 系列。Ego 卡名居中，RD 左排标题，星阶和红蓝攻守位于插画底边。默认 Ego 全身图，工坊、试手、对局共用样式偏好。[对局查卡](../apps/game/features/duel/cards/inspector.gd)以小图并列卡名，优先显示效果。放大时卡面保留唯一底印，正文可独立滚动，可查看原画、灵摆双刻度和连接箭头。两种印字版用连续渐变承接图文。超长段落在卡面省略，详情保留全文。本席确认发动的效果按段打钩。场上用实心三角表示连接方向。共享图标着色器可由前端换色。 | 核对怪兽、魔法、陷阱、长卡文、横竖图与减少动态效果。小图和里侧卡保持静态。异刻度批量灵摆召唤待接入。手机实机与 200% 字号待验。 |
| 原生 AI 观战 | **可用** · [大厅观战](../apps/game/features/duel/arena/)和[无头入口](../modules/duel/README.md)共享原生房间。两席和四席可重复选牌，四席独立换人，按实际先攻与交接展示行动者。恢复对角共享 LP、中央牌桌、手牌背面与右下播放控制。抽卡口上跟随持牌席，宽屏用[静态头像小窗](../apps/game/features/duel/speech/rival_strip.gd)。发动口上与本环特写同步，保留发言席。先点亮公开发动格与对象，再展示实际离场和 LP 变化。真人和观战共用[交锋节拍](../apps/game/features/duel/match/strike_clock.gd)。目标方在交锋紧接的伤害中归零时，出击卡后撤蓄势，双侧警示与两次短音同步，撞击后才结算 LP。公开模式可暂停、单步、查看表侧卡或本环已公开的来源。本地明牌模式可在开局前选择，按实际持牌席展示双方手牌，点[看牌](../apps/game/features/duel/scout/)查看各自的开局配方。已复验暂停离场、重开单打、双打、原阵容再战及共享 LP 结算。原生换牌演练覆盖洗手和牌顶排序。匿名重排保留原占用场格及卡背。 | [公开帧](../modules/duel/Protocol/SpectatorTrace.cs)排除私有询问与手牌，故障只保留最后公开盘面和简短原因。已核对桌面模拟挂起时保持手动暂停，以及四席明牌观战和接管搭档待答时的[断线与再战](TESTING.md#断线与再战)。真实设备挂起恢复待验。空回合不能单独判定卡手。 |
| [亲自参战与搭档](../legacy/egopro/docs/DUEL_CONTROLS.md) | **部分** · [自由决斗](../apps/game/features/duel/match/)可逐席筛选内置、Mod、自组及客户端牌组，混编开局取消后保留阵容。备战页可对 WindBot 单打，另有[搭档双打](../modules/duel/README.md#搭档双打)。A2 可独立操作、共享手牌和配方、由玩家接管或启用智能保护。保留四席独立选择、共享 LP 和换人交接。[交接条](../apps/game/features/duel/match/turn_banner.gd)显示移交席位，手牌整扇换入，左下显示操作权。[搭档确认](../apps/game/features/duel/match/partner_review.gd)可查卡、切回场面看提议位置和改选，多张同名场卡按位置和顺序区分。发动前可对照当前、预计支付和剩余 LP，低余额另有提示。短数字和分支由[中央选择窗](../apps/game/features/duel/match/center_prompt.gd)逐次应答，结算中可查看对应卡片后返回。横屏默认 3D 牌桌、左查卡、对角 LP，右栏可回看[公开事件](../apps/game/features/duel/match/live_history.gd)。保留旧版入场镜头和 V 键，依次切换 3D、2D 俯视与 2D 斜视。手牌与场牌用[金色和蓝色轮廓](../apps/game/features/duel/match/action_light.gd)提示可发动和其他合法动作。开局双方亮拳，发牌逐张翻面，明牌怪兽先放大再落场，单张同调怪兽按卡面等级点亮[星轨](../apps/game/features/duel/match/entrance.gdshader)。按 F 或点倍率可在真人对局中切换标准与快速动画，保留当前询问。常用动作贴近卡片显示，场上单选点亮起的场格。牌堆与多目标用[横向选卡窗](../apps/game/features/duel/match/card_choice.gd)，查卡与收起保留选择。攻守用[竖牌与横牌](../apps/game/features/duel/match/position_button.gd)并排选择。保留右键取消、拖动盖放与[拖动攻击](../apps/game/features/duel/match/attack_intent.gd)、[三档时点](../apps/game/features/duel/match/timing_switch.gd)与按住覆盖。攻击目标可在场上点选或取消。[原生演练](../apps/game/checks/battle_check.gd)核对同名目标、宣言、2D 交锋回位、3D 直攻和扣血。受击、推镜与后退跟随可暂停的进度。保留末击的两次视觉警示和蓄力。真人与观战循环播放[《子午线》](../apps/game/features/duel/music/)。[动作音效](../apps/game/features/duel/match/cue_sound.gd)区分宣言、冲刺、命中、扣血、破坏与归零。变速不补播跳过的装饰，查卡、回看战报和镜头重排不重播。按[真实事件](../modules/duel/Protocol/ResolutionTrace.cs)亮牌、圈出对象、显示破坏或离场去向和 LP，战报可回看对应段落。沿用按住牌桌暂留和轻点快进，[逐步查看](../apps/game/features/duel/match/cue_strip.gd)保留当前来源卡和连锁序号。暂停时可查效果与已播放的记录。保留[原版场卡移动](../legacy/egopro/frontend/duel/duel_board_2d.gd)的起落格与防重复入场，新增[换边指引](../apps/game/features/duel/match/control_shift.gd)和里侧遮蔽。备战独立换人，角色[口上特写](../apps/game/features/duel/speech/)跟随确认事件，未读取 WindBot 的自由聊天。 | 同名多选、牌顶排序、指示物分配、双值素材和逐项组建五环已跑原生 Lua。素材暂选保留固定数值，撤回重新计算。[五环实机](../apps/game/checks/chain_check.gd)用金光指示处理环，红叉与紫斜线分别标明发动无效和效果无效。中央卡面与侧栏均可查当次效果。继续核对独立 SortChain 消息、多人联机双打、换副、卡灵交互与 2D/3D 切换。打开战报再返回原询问，已选顺序不变，不重复回复。再逐核心验证 [EDO 与 KCG](../legacy/egopro/docs/OCG_CORES.md)。 |
| [星讯、学院与季度赛事](../legacy/egopro/docs/CITY_LINK.md) | **部分迁入** · 住宅与街区可按 Y 打开星讯，Q、E 或肩键切换家庭和两位宿敌。已接通试牌邀约、同住记忆和公开活动记录。旧港回信仍从信箱读取。公共车库、学院档案室和 WC 成绩待接入。 | 未入学也能读线、借车、开店和报名。比赛胜负都能凭真实终场回执查档。先恢复公开训练课，再单独验收原规划中的完整骑乘规则、人物技能与年度赛。 |

### 会话复用与语音

[开场信件](../content/projects/starcity/scripts/scenes/intro.erk)保留四句。`@SCENE harbor fade 0.35` 指定背景。确认后同页追加后半句，同时请求主讲人点头和配音。`[@STOP_VOICE]` 和 `[@CLEAR]` 分别控制句中停声与清屏。已读和回看按整句记录，续读可恢复到句内当前拍。复用演出片段不增加剧情序号。

第二句把 `@LET guest` 传给[双人预设 `@PRESET pair`](../content/projects/starcity/scripts/fragments/letter.erk)让林飒站在右侧，白栞从中间移至左侧。停顿后镜头靠近白栞，同时林飒由 `confident` 切到 `normal`。读信时向左擦入卡店，转向林飒，末句复位。回看暂停镜头，换拍或减少动态效果时直接落到目标位置。续读恢复当前构图。[立绘回退](../modules/content/Dialogue/StoryPortraits.cs)优先使用当前外观下的完整透明 WebP，支持同名 PNG。两位宿敌和涂山、龙宫两组姐妹各有 [16 种表情](../modules/content/README.md#剧情表情)。剧情按实际语气取用，集卡客也有同样的表情素材，由展柜报价和收款状态选择。已通过[八人实机检查](../apps/game/checks/expression_check.gd)，包含单人对话、双人听者和同一角色连续换表情。展柜议价和成交另由[卡店检查](../apps/game/checks/singles_check.gd)验证。初遇合照和对战横幅单独构图。

涂山姐妹在初遇和日常中穿各自的旗袍。龙宫沿用[旧版人物设定](../legacy/egopro/mods/ryugu_sisters/ART_PROMPTS.md)，青璃主造型改为中分银白长发。青夜在直播回放切换高马尾与龙角，回到卡店时恢复抱书遮眼的日常造型。两套表情独立存放。养女在家庭对话中随台词换图，失约回忆保留空椅子。十人共十一套造型，每套 16 张，加上三张专属反应和三张全身图，共 182 张。每张用整幅人物参考或独立生成，换表情时整图过渡。[资源检查](../tools/nai/check_cast.gd)覆盖剧本未调用的表情，[实机路线](TESTING.md)另验场景切换与台词。

剧情图片支持在原包的 `art/locales/<语言>/` 下提供背景与立绘变体，缺失时依次查父语言、中文和通用图。工作台检查越包替换和损坏文件。当前开场仍使用通用图。[独立译文包](../content/localization/README.md)已用于界面文案、剧情、决斗短句、角色资料、活动和卡文。星辉城开场和龙宫初遇提供日语示例，切换语言后可从原节拍续读。

[龙宫初遇](../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)使用文件内别名和带参段落，仍为四句，末句三人共用一个剧情序号。大厅和故事会话支持同包 Ogg 配音，回看暂停和恢复当前音频。现有包未附录音。工作台和决斗口上保留文字呈现，自动翻页暂不等待音频结束。见[会话说明](../modules/content/README.md)。

## 创作与设备

| 保留的设计 | 新版状态与入口 | 下一次验收 |
|---|---|---|
| EraScript 内容分层、Mod 与热载 | **部分** · [内容加载](../modules/content/PackReader.cs)分离配置、发牌规则和对白。[住民扩展](../modules/content/ContentAddons.cs)与[游戏资源读取](../apps/game/bridge/PackFiles.cs)有受限的合并范围。大厅热载重读当前资源。 | 参照[旧内容边界](../legacy/egopro/docs/ERASCRIPT_ARCHITECTURE.md)，重复 ID、失效立绘要定位到来源并保留上次有效画面。进一步验证外部项目、启用顺序、换语种和主题覆盖。 |
| 作者工具 | **部分** · [独立工作台](../apps/workbench/README.md)可按住民、宿敌、活动、场景和卡号检阅与预览。`--export-schema` 供独立语言服务补全配置字段、显示类型和校验字面量，见[同步测试](../tests/EgoPro.Workbench.Tests/SchemaTests.cs)。 | 验证角色落到建筑、写开场、隔离试玩、撤销再打开。地图与可视化编辑属于原规划。[CardForge](../legacy/egopro/docs/CARD_AUTHORING.md)的声明、Lua 差异、卡面和试局也要另验。 |
| 移动、焦点和输入法 | **部分** · [宿主](../apps/game/bootstrap/entry.gd)处理安全区和返回，[登记页](../apps/game/features/profiles/registration/registration.gd)用原生输入框。[决斗画面](../apps/game/features/duel/screen_fill.gd)将桌垫和全屏演出延伸至屏幕边缘，操作控件留在安全区。[横屏设置](../apps/game/features/lobby/home/display_options.gd)提供六档窗口和三档手机比例预览。自宅支持按门换房和右侧直达。`32-safe` 模拟横屏挖孔左右切换。 | 以[上版界面回归](../legacy/egopro/docs/TESTING.md)检查真机输入法候选、旋屏、触摸惯性、手柄和 200% 字号。输入时不触发全局快捷键，关闭弹窗回原焦点。窗口模拟单独记录。 |

## 同一时段内的操作与反馈

- 201 客厅进入星讯，切换联系人会撤回未确认的操作并保留姓名、称呼，关掉星讯才丢弃未交表单。家庭约定到点时，卡店有多条求购也要显示完整的赴约入口。耗时委托在确认前点明会错过的约定，选择暂不行动保留时钟、余额和到场资格。
- 在街区和散卡店看同一张求购便签时，两处都要扣除故事构筑草稿占用的副本。展柜可以选普通柜台或指定顾客，按选中的买家复核收款，普通售出不能写成顾客已收货。活动报酬不能倒填当班工资，外出同行者不能同时来店里消费。
- 导出客户端备战背景应铺满舞台，猜拳和确认选项在牌桌中心。3D 手牌抬起时给邻牌留出读数位置。直攻宣言、命中和 LP 变化分开呈现。公开回放保留未知牌堆数量，不补猜牌面。
- 个人目录、工坊和本机牌盒共用 YDK 分区与扩展行解析，空封面位不算牌。工坊会定位格式错误行，非法导入不替换草稿。
- 街区公开旁听须读完才记亲历。跳过已读按离场处理，菜单先提示后果。
- 编辑器双打费用演练和 Windows 导出包的真实双打分别核对终场、返回和进程退出。应用退出时停止出帧，在 Godot 关闭前等待临时帧包装的终结器完成。正常换页和离桌不强制回收。

## 怎么复验

1. 先测本次改动，再用[隔离测试入口](../tools/verify.ps1)按需复验[序章操作](../apps/game/checks/prologue.gd)或指定对战。`-Rendered` 默认横屏，涉及多尺寸布局时加 `-AllLayouts`，按需用 `-Shots` 留下相关页面。不要复用个人档案。
2. 按变更选择标题、大厅、涂山签约、龙宫换人、试手、街区回信或观战结算，避免重复保存全流程。记录版本、屏幕尺寸、启用的 Mod 和操作顺序。截图只能证明所见画面，涉及扣款、存档与可见性时还要核对状态。
3. 同一项至少测一次反例，例如预览后返回、关掉扩展或在结算前退出。只有入口、结果和返回路径都能复验，再更新状态。新工程的报告独立记录，旧版的测试场次和通过数仅作历史对照。
