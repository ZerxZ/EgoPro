# EgoAlterSphere · 星辉城的箱庭设计

这份文档说明默认项目怎样把开局选牌、探索、经营和还账串在一起。它记录示例的创作背景和当前规则。Mod 可以替换其中的角色、剧本和接受覆盖的配置。玩家身份始终来自独立的决斗者档案。

学院与遗产卡店的后续故事见[星辉决斗学院设计提案](DUEL_ACADEMY.md)。课程、学年赛与前任店主的调查线仍在规划中。

## 第一日的三个选择

上一任店主失踪，留下街角卡店、一封信和两亿 DP 的契约。涂山清芷管理账本，绯樱负责试炼，若桃安排住处和委托。创作时可以从两层理解 E.G.O.，一层是 Entity、Genesis、Odyssey，代表地块、重建与旅程。另一层是 Empathy、Gate、Origin，代表伙伴、跨界与同源。

- **要不要听完故事**。故事模式可以跟随介绍、直接登记，或沿用建档卡组快速开始。自由模式跳过这段引导。路由与站位见[开局配置](../data/story/opening.erc)，任务、住址与奖励键见[开局规则](../scripts/story/opening.ers)。具体台词在[序章与月账](../scripts/kojo/tushan_onboarding.erk)。
- **选哪副牌**。确认预组后两位宿敌按[轮选规则](../scripts/story/rivals.ers)分配剩余构筑。沿用其他卡组时两人选择星钢与星咏。缺少任一宿敌、会面地点或所需构筑时保留角色原档案。角色与剧情入口见[宿敌记录](RIVAL_ART_AND_STORY.md)。
- **先往哪里去**。可以接[街区委托](#剧场委托)、探索、约战或回店营业。[住家地图](../data/world/maps/10_starlight/02_home_shop.erc)中的 `home_shop_floor` 是一楼营业厅，`home_bedroom` 是店长公寓 201 室。若桃安排的 `tushan_apt_204` 是另一个可就寝的剧情地点。三者有独立的房间 ID。

## 开局构筑与觉醒

| 系列 | 构筑 ID | 系列码 | 原型 / 觉醒 / 黑暗同源 |
| --- | --- | --- | --- |
| [星钢机神](../data/cards/10_triad/01_astral_mecha.erc) | `builtin:astral_mecha` | `0x0E61` | 90000301 / 90000305 / 90000306 |
| [星咏契约](../data/cards/10_triad/02_lyra_magica.erc) | `builtin:lyra_magica` | `0x0E62` | 90000313 / 90000317 / 90000318 |
| [宙隙时龙](../data/cards/10_triad/03_chrono_dragon.erc) | `builtin:chrono_dragon` | `0x0E63` | 90000325 / 90000329 / 90000330 |

[共享特异点系列](../data/cards/10_triad/04_shared.erc)使用 `0x0E60`，覆盖空白契约、觉醒、反噬与同源四张卡。修改[预组清单](../data/cards/10_triad/decks/)时同步核对卡号和[卡效脚本](../data/cards/scripts/)。普通怪兽无需为此设置性别。

[C# 觉醒模型](../backend/EgoPro.Backend/AlterSphere/EgoAwakeningModels.cs)中的 `ValidateEgoAwakeningSummon` 检查目标形态、素材数量、允许区域、系列或共鸣条件和等级总和。当前三套觉醒目标要求至少两枚素材、等级合计 8，至多一枚来自卡组。该方法有独立单元测试。实战结算还需逐个核对所选决斗核心与 Lua 卡效，模型校验通过不代表对局已经验证。

## 建设、访客与收益

在同一张地图上查看住家周边地块与实际房间。房间里的人来自世界位置快照。建筑吸引的访客由场地规则另行匹配。两份名单分别维护。地图操作、建筑配图和公共区扩展见[界面指南](../data/ui/README.md)。

| 内容 | 修改位置 |
| --- | --- |
| 起始布局与手中的建筑卡 | [field_initial_tile](../scripts/altersphere/opening.ers) |
| 地块、共鸣与场地反应 | [fields](../data/altersphere/fields/) 和[布局重算](../backend/EgoPro.Backend/AlterSphere/AlterSphereRecalcEngine.cs) |
| 重铸、赠礼、地图快捷还款 | [field_economy](../data/altersphere/economy.erc) |
| 指定访客与通用匹配 | [visitors](../data/altersphere/visitors/)、[visitor_rules](../data/altersphere/visitor_rules.erc) |
| 周期收益与访客委托 | [field_cycle 和 field_commission](../scripts/altersphere/economy.ers) |

## 还款和月账

[存档模型](../backend/EgoPro.Backend/AlterSphere/AlterSphereModels.cs)设置初始债务 200,000,000 DP 和 30 天账期。账本按经营、决斗赏金、探索、羁绊委托和钱包直付分别记账。前四种可经 [calc_altersphere_debt_repayment](../scripts/altersphere_rules.ers) 折算，钱包直付按实际扣款入账。

首次账单在第 30 天到期。尚有欠款且没有待处理账单时才会挂账。`calc_monthly_debt_bill` 的第一个参数以万 DP 为单位，返回值为 DP。默认按约 1.5% 计算最低应还额，另计延期次数的加成，再限制在 50,000 至 3,000,000 DP 之间。最终金额不超过剩余债务。

- 钱包有余额时可部分缴付，未付部分产生滚存利息。扣款失败时账单保留。
- 清芷的利息重组、绯樱的决斗抵扣、若桃的委托抵扣分别配置联系人、免息比例、最低减免额、折算基数和补贴。见 [bills.ers](../scripts/altersphere/bills.ers)。减免额不会超过已累计利息。
- 纯延期不产生实际还款。滚存利息累计上限为初始债务的 20%。结算成功才推进下个账期。[债务服务](../backend/EgoPro.Backend/AlterSphere/AlterSphereService.Debt.cs)负责校验、扣款、记账和里程碑。

修改后用独立测试项目检查登记中断后读档、重复领奖、账单部分缴付、延期与清偿。自动化用例见[开局流程](../backend/EgoPro.Backend.Tests/OnboardingFlowTests.cs)、[三套卡组与月账](../backend/EgoPro.Backend.Tests/TushanOnboardingAndTriadTests.cs)、[地块](../backend/EgoPro.Backend.Tests/AlterSphereGridTests.cs)和[探索](../backend/EgoPro.Backend.Tests/AlterSphereJourneyTests.cs)。

## 剧场委托

在剧场按 `A`，从「全部」或「探索」打开[委托板](../data/actions/commissions.erc)。选中委托后先看人物、地点、步骤和 DP，再按「接受委托」。同一人可以同时参与几项不同的委托。

[委托定义](../data/ui/commissions.erc)决定步骤与排序，[报价函数](../scripts/story/commissions.ers)决定接单时锁定的 DP。下表为默认项目值，星域建筑的访客委托另走 `field_commission`。

| 委托 | ID | 步骤 | 默认 DP |
| --- | --- | --- | ---: |
| 街区采访 | `dispatch_intro` | 与目标对话一次。多人群聊要把对方勾进名单 | 50 |
| 约一场练习赛 | `dispatch_scrim` | 先对话，再向同一人发起一场剧场决斗 | 160 |
| 赛后复盘 | `dispatch_review` | 先与目标完成决斗，再见面聊一次 | 120 |

要指定对象，先在剧场选中同室角色。未选人时优先推荐同室角色，空房间则推荐有已知位置的角色。接单后，「选中角色」或「前往见面」会沿用地图的移动与耗时规则，并切换为该角色的单人互动。人物换房间后可以重新定位。

决斗以剧场的实际对手为准，胜负不限。仅打开决斗菜单、未打出回合、对战店内顾客、处理突发事件或作为双打搭档均不推进对手目标。每次行动在每个匹配的委托上最多前进一步。

按顺序完成后，从委托板领取报酬。每项委托每个游戏日只能领取一次，隔天重新开放。进行中和待领取的委托会跨日保留。中途放弃会清空该项的当前进度。世界存档保存委托状态，卡店保存 DP。

添加自己的委托可参考[委托配置](ERASCRIPT_ARCHITECTURE.md#添加剧场委托)。
