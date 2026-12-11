# 《EgoAlterSphere（自我异界箱庭）》世界观、涂山三姐妹与核心玩法设计规范

> **架构与合规基准**：基于 **EgoPro**（Godot 4.7.2 .NET + 纯 2D / `EgoGui` 视图 + 极薄 C# 桥接层 + 纯 C# 14 / .NET 10 后端 + `EraScript` `.ers`/`.erc`/`.erk` 热重载），**不使用 3D Voxel / HD-2D 方案**，**不依赖 JSON 配置文件驱动核心规则**。灵感源于《游戏王》系列（漫画原作：**高桥和希**，原作权利归 **高桥和希 / Studio Dice、集英社、KONAMI（科乐美）** 等原权利方所有），无官方关联或授权；放弃个人排他归属宣示，代码与框架遵循 **EDOPro License** 开放复用，全卡组、本家与素材坚持 100% 原创、零官方版权素材、纯非商用。

---

## 一、 世界观与主角定位

### 1. 世界观：《EgoAlterSphere（自我异界箱庭）》
- 独立于历代原作时间线之外的异界箱庭空间，允许原创角色、外部 Mod 客串角色与自定义玩家档案在统一规则框架中共存。
- **`E.G.O.` 双重释义**：
  - **系统运转层**：`Entity`（实体与场地拼图）/ `Genesis`（创生与构筑重铸）/ `Odyssey`（漫游探索与跨界旅程）
  - **羁绊跨界层**：`Empathy`（共情好感与角色委托）/ `Gate`（跨界之门与客串邂逅）/ `Origin`（原典共鸣与敌我同源）

### 2. 主角身份与“2 亿 DP 债务 · 多路线自由还债”
- **主角定位**：表面是略显寒酸的红帽**路人决斗者**（支持自定义姓名、四性别切换与立绘选择），内里是唯一能随时改写箱庭场地拼图的**特异点**。
- **开局处境**：承接上一任失踪决斗者遗留的街角**遗产卡店（`home_shop_floor`）**与 **200,000,000 DP（2 亿决斗信用点）**债务，同时由涂山若桃安排入住**涂山公寓 204 室（`tushan_apt_204`）**，埋下遗产与特异点伏笔。
- **经营彻底改为可选路线，绝不绑死玩家**：
  1. **打牌 / 赏金流（`DuelBounty`）**：场地决斗、踢馆对决、实战抵息与悬赏委托赢取 DP 冲抵债务。
  2. **探索 / 淘金流（`Exploration`）**：携搭档探索险域地块节点，回收重构碎片与稀有遗物自动折价还债。
  3. **Gal / 羁绊委托流（`BondCommission`）**：与涂山三姐妹及城内原创伙伴/客串互动、接委托与触发抵息担保。
  4. **箱庭经营流（`Management` · 可选 SLG）**：按需切换「经营可选 / 轻松托管 / 深度经营」，空场或零经营亦有基础运转保底绝不卡死。
  5. **钱包直还（`DirectWallet`）**：随时动用可用 DP 主动偿还本息。

---

## 二、 涂山三姐妹设定、差异化边界与月度催债机制

### 1. 差异化铁律（完全独立原创）
涂山三姐妹（`tushan_qingzhi` / `tushan_feiying` / `tushan_ruotao`）作为本体主线**引导人 + 可攻略角色 + 2 亿债务掌管者**，在发色穿搭、体型比例、性格内核、萌点反差与牌风上与外部 Mod 角色完全区隔，三人各自拥有鲜明的**不同体型、不同发型、不同穿搭风格、刀子嘴豆腐心与笨拙萌点**：

| 角色 ID | 姓名与分工 | 发型与体型/穿搭特征 | 性格与刀子嘴豆腐心 | 笨拙萌点 | 专属抵息途径 & 卡组 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `tushan_qingzhi` | **涂山清芷**<br>账本核销 · 契约规则 · 遗产债务 | **低马尾 + 斜刘海**<br>高挑纤秾、匀称修长；知性克制、清冷账房/契约风（`#34D399`） | 嘴硬心软、公事公办；还不上债时悄悄批下**利息重组与账房杂务抵扣**留活路 | 较真算账时易盖错红章、拨飞算盘珠子，或查旧档案睡着 | `QingzhiInterestRestructure`<br>「宙隙时龙 · 契约核销轴」 |
| `tushan_feiying` | **涂山绯樱**<br>催收裁决 · 危机评估 · 实战试炼 | **高马尾 + 利落碎发**<br>中等偏高、紧致健美、腰臀线条利落；明艳飒爽、热辣催收/实战风（`#FB7185`） | 说话带刺却极护短；还不上债时准你用**决斗胜场直接抵息** | 生活技能堪忧、方向感极差常拿倒地图；被正面夸奖瞬间炸毛红脸 | `FeiyingDuelOffset`<br>「星钢机神 · 炽烈裁决轴」 |
| `tushan_ruotao` | **涂山若桃**<br>公寓住宿 · 资金流转 · 委托情报 | **双马尾 + 齐刘海**<br>娇小玲珑、偏娇俏圆润感；甜美灵动、俏皮流转/情报风（`#FBBF24`） | 笑里藏刀把账算清，暗地里却常往 204 室门缝塞高薪委托与补贴，允许**委托/日常折算利息** | 小算盘偶尔反被自己绊住，遇直球夸奖或凑近会愣住结巴 | `RuotaoCommissionOffset`<br>「星咏契约 · 灵动流转轴」 |

### 2. 每月上门催债与利息滚动（绝无破产死局）
- **催债周期**：每 30 天（`DebtCycleDays = 30`，第 30 / 60 / 90 日…）触发涂山三姐妹月度上门催债（`MonthlyBillDuePending = true`），基准应还由 `scripts/altersphere_rules.ers` 的 `calc_monthly_debt_bill(...)` 热重载计算（默认月息 1.5%，带柔和上限）。
- **5 种零卡死处置路径（`AlterSphereDebtReliefKind`）**：
  1. **`QingzhiInterestRestructure`**：涂山清芷减免 45% 滚存息 + 账房杂务核销本金 + 清芷好感；
  2. **`FeiyingDuelOffset`**：涂山绯樱核销 55% 滚存息 + 决斗战绩冲抵本金 + 绯樱好感；
  3. **`RuotaoCommissionOffset`**：涂山若桃折免 50% 滚存息 + 委托抵债 + 附赠 120 DP 应急补贴 + 若桃好感；
  4. **`PayFromWallet`**：动用当前钱包 DP 支付账单（不足额部分自动温和滚存）；
  5. **`InterestRolloverExtend`**：纯利息滚动顺延 30 天（累计滚存息设有本金 20% 软顶上限，彻底杜绝雪球死局）。

---

## 三、 新档创建 -> Gal 引导 -> 建档任务 -> 开局危机选卡流程

1. **新档创建（`WorldSaveSlotService.StartNewGame` -> `EraRpgWorldService.ResetForNewGame`）**：
   - 在独立角色存档下初始化 `tushan_onboarding_stage = "pending_intro"`、`tushan_apartment_room = "tushan_apt_204"` 与 `tushan_legacy_shop_assigned = "true"`，并将涂山三姐妹驻锚在星辉决斗大厅迎接玩家。
2. **Gal 引导与建档任务（`scripts/kojo/tushan_onboarding.erk` · `@EVENT("tushan_newgame_onboarding")`）**：
   - 玩家进入新档后自动拉起原生 `EraVnTheaterEngine` 剧场：清芷、绯樱、若桃轮番出场办理红帽决斗者注册，移交遗产卡店与涂山公寓 204 室钥匙，交代 2 亿 DP 债务、可选经营与每月催债/利息滚动规则，埋下上一任失踪者与特异点伏笔，并调用 `World.complete_duelist_registration()` 创建开局任务（`tushan_register_duelist` / `tushan_crisis_deck_adapt` / `tushan_first_debt_payment`）。
3. **开局危机事件与多变形态卡组适配（`World.adopt_crisis_starter_deck(deckId)`）**：
   - 遗产卡店封存的「黑暗残响」突发裂隙暴走，掌心的「空白契约卡」响应特异点，由玩家在 3 套**完全原创多变形态本家**中三选一完成危机平息与卡组适配；后端原子化复制 40 张牌组进故事模式独立卡盒、全量解锁进角色持有卡池，并额外赠与 UR「空白契约卡 · 特异点未定原胚」与 +300 DP！

---

## 四、 多变形态原创本家三件套 & Ego 觉醒 / 空白 / 黑暗体系

全卡池声明于 [ego_triad_archetypes.erc](../data/cards/ego_triad_archetypes.erc)（卡号 `90000301–90000340`，全怪兽严格默认 `genderless`），全量配套真实可运行的 `.lua` 卡牌脚本（`data/cards/scripts/c900003xx.lua`），强类型规则模型位于 [EgoAwakeningModels.cs](../backend/EgoPro.Backend/AlterSphere/EgoAwakeningModels.cs)：

| 本家三件套 | Setcode & 内置 Deck ID | 多变形态体系 | Ego 觉醒王牌（场地/手牌/卡组叠合） | 黑暗卡牌 · 敌我同源体 |
| :--- | :--- | :--- | :--- | :--- |
| **1. 特摄机甲本家「星钢机神」** | `0x0E61`<br>`builtin:astral_mecha` | 素体核心 (`90000301`) + 突击 (`302`) / 重炮 (`303`) / 苍穹疾风 (`304`) 武装换装 + 必杀爆裂斩 (`307`) | **星钢合体巨神 · 黎明裁决者** (`90000305`, ATK 3100) | **失控黑钢 · 噬星暴走体** (`90000306`, 支付 1000 LP 破敌) |
| **2. 魔法少女本家「星咏契约」** | `0x0E62`<br>`builtin:lyra_magica` | 契约初响 (`90000313`) + 晨光咏唱 (`314`) / 绯月剑舞 (`315`) / 苍穹圣歌 (`316`) 灵动连锁变招 | **星咏圣歌姬 · 终焉共鸣体** (`90000317`, ATK 2900) | **蚀月堕咏 · 镜面反噬体** (`90000318`, 承受 900 LP 反噬清场) |
| **3. 时空龙族本家「宙隙时龙」** | `0x0E63`<br>`builtin:chrono_dragon` | 时序观测体 (`90000325`) + 过去回溯 (`326`) / 现世斩界 (`327`) / 未来观测 (`328`) 三相位法则干涉 | **宙隙终焉龙 · 逆时主宰** (`90000329`, ATK 3200) | **崩坏悖论龙 · 零时噬界体** (`90000330`, 消耗 1200 LP 强破) |

- **特异点共用核心（`0x0E60`）**：`90000337` 空白契约卡 · 特异点未定原胚（Blank Card）、`90000338` Ego 觉醒共鸣阵（Ego Awakening 媒介）、`90000339` 黑暗残响 · 异界反噬（Dark Card）、`90000340` 敌我同源 · 镜界呼应（Shared Origin）。
- **Ego 觉醒召唤校验（`EgoOriginalTriadCatalog.ValidateEgoAwakeningSummon`）**：严格校验**同调式等级总和对齐（8 星）** + **超量式素体叠加（≥2 枚且含本家/共鸣/空白卡）** + **跨区素材调动（支持场地 / 手牌 / 卡组，单次卡组调动上限 1 枚）**。

---

## 五、 核心代码、脚本与测试索引

- 原创三本家多变形态与 Ego 觉醒模型：[EgoAwakeningModels.cs](../backend/EgoPro.Backend/AlterSphere/EgoAwakeningModels.cs)
- 自由改图、可选经营与月度催债/利息滚动后端：[AlterSphereModels.cs](../backend/EgoPro.Backend/AlterSphere/AlterSphereModels.cs) / [AlterSphereRecalcEngine.cs](../backend/EgoPro.Backend/AlterSphere/AlterSphereRecalcEngine.cs) / [AlterSphereService.cs](../backend/EgoPro.Backend/AlterSphere/AlterSphereService.cs)
- 新档建档与危机适配流程：[EraRpgWorldService.cs](../backend/EgoPro.Backend/EraRpgWorldService.cs) / [DuelBackendService.cs](../backend/EgoPro.Backend/DuelBackendService.cs) / [EraWorldScriptApiModule.cs](../backend/EgoPro.Backend/Scripting/EraWorldScriptApiModule.cs)
- 原创三件套卡池与 34 份卡效脚本：[ego_triad_archetypes.erc](../data/cards/ego_triad_archetypes.erc) & `data/cards/scripts/c90000301.lua`–`c90000340.lua`
- 涂山三姐妹角色、公寓房间与开局任务：[cast.erc](../data/characters/cast.erc) / [open_world.erc](../data/world/open_world.erc) / [missions.erc](../data/missions/missions.erc)
- 涂山三姐妹 Gal 开局引导、危机选卡与月度催债剧本：[tushan_onboarding.erk](../scripts/kojo/tushan_onboarding.erk) & [altersphere_rules.ers](../scripts/altersphere_rules.ers)
- 纯 2D UI 与新档向导：[MainLobbyWorldEntryViews.cs](../bridge/ui/lobby/MainLobbyWorldEntryViews.cs) / [ExplorationEgoUiHost.cs](../bridge/ui/ExplorationEgoUiHost.cs) / [ExplorationAlterSphereView.cs](../bridge/ui/exploration/ExplorationAlterSphereView.cs)
- 自动化单元测试：[TushanOnboardingAndTriadTests.cs](../backend/EgoPro.Backend.Tests/TushanOnboardingAndTriadTests.cs) / [AlterSphereGridTests.cs](../backend/EgoPro.Backend.Tests/AlterSphereGridTests.cs)
