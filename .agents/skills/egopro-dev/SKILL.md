---
name: egopro-dev
description: 维护新版 EgoPro 的 Godot 客户端、EgoGui、纯 C# 领域、EraScript 宿主、独立 OCG 对局和工作台。用于功能开发、跨层迁移、调试、构建和回归。只写住民扩展时用 egopro-mod。
---

# EgoPro 项目开发

从包含 [EgoPro.slnx](../../../EgoPro.slnx) 的仓库根执行命令。先读 [AGENTS.md](../../../AGENTS.md)、[目录与依赖方向](../../../docs/ARCHITECTURE.md) 和目标模块测试。Godot 项目位于 [apps/game](../../../apps/game/project.godot)。[路线图](../../../docs/ROADMAP.md) 记录目标，已实现能力以代码、契约和测试为准。

[主题配置](../../../modules/content/README.md#界面主题)由 ERC 声明。游戏使用 [Palette](../../../modules/egogui/godot/palette.gd) 为亮暗表面分别配色。修改设置时用 `-Rendered -Shots 34-theme` 验证取消、切换、重载和保留自选色，按需加 `34-story,34-table` 观察剧情和观战选人。

## 先确定改动归属

改动玩家路径时按[流程图](../../../docs/FLOW_LOOPS.md)区分沙盒、自由决斗和观战的返回点。寄信与拆信分两次提交，用 `LetterTests` 核对当天回执、跨日读档、主动拆信与重读。

| 目标 | 从哪里追踪 |
|---|---|
| 大厅选人、问候、初遇 | [大厅](../../../modules/lobby/) → [视图映射](../../../apps/game/bridge/LobbyPresenter.cs) → [页面](../../../apps/game/features/lobby/)。只增住民和对白用 [egopro-mod](../egopro-mod/SKILL.md) |
| 界面、动画、焦点、中文输入 | [入口及路由](../../../apps/game/bootstrap/) → [功能场景](../../../apps/game/features/) → [共用组件](../../../modules/egogui/godot/)。遵循[界面约定](references/ui.md) |
| 建档、选牌、行动、回信 | [故事流程](../../../modules/story/) → [世界](../../../modules/world/) → [档案](../../../modules/profiles/)、[卡组](../../../modules/decks/)、[收支](../../../modules/economy/)。[模拟](../../../modules/simulation/)提供街区日历。[Arch 实验](../../../labs/arch/)独立 |
| 故事组卡与复盘 | [持有量](../../../modules/decks/StoryStock.cs)按角色开局副本加当前个人散卡，三区共用，独立记录两条路线的首胜。[公开回放](../../../modules/duel/PublicRecording.cs)仅在战果提交后保存。用 `-PlayDuel -Shots 29-personal,29-return,29-replay` 验证买拆、恢复草稿、保存、自组战果与回放。工坊输入与缓存另用 `-Rendered -Shots 01e-pad,01e-cdb-art,01e-cdb-grid` |
| 街区借组与首胜 | [练习桌](../../../modules/story/StreetTable.cs) → [原生战果](../../../apps/game/bridge/BackendBridge.Duel.cs) → [落盘校验](../../../modules/world/Progression/CampaignRules.cs)。用 `-PlayDuel -Shots 27-challenge,27-result,27-return` 检查离场后开新局和重载。变更结算需覆盖迟到回执、重复领奖、写失败重试与零 DP 开局 |
| 卡店买存拆 | [报价](../../../modules/story/BoosterCounter.cs) → [拆封](../../../modules/economy/BoosterShop.cs) → [收据](../../../apps/game/bridge/BoosterPresenter.cs)。`-Rendered -Shots 28-shop,28-open,28-all` 检查取消和密封包不二次扣费，翻页、快进和重播只读已提交结果。批量改动用 `28-batch,28-hand` 检查跨包重复与保底、任选卡位和末张查卡。首胜同时核对 DP 和密封数量 |
| 预组货架 | [商品](../../../content/projects/starcity/data/retail/) → [报价](../../../modules/story/RetailCounter.cs) → [进销存](../../../modules/economy/DeckRetail.cs)。`-Rendered -Shots 28-retail,28-sold` 检查选款、取消、改价与收款。定向测 DeckRetailTests 与 RetailCounterTests，确认余货保留原价、当日重复交易被拒，店内库存不进入个人卡组 |
| 店主货架 | [整件零售](../../../modules/economy/ShopGoods.cs)统一接待密封包、预组和自组。定向跑 PackRetailTests、BuiltDeckRetailTests、ShopGoodsTests，再用 `-Rendered -Shots '30-goods','30-made','30-all-goods'` 对照库存划拨、三区卡表、下架和全店实收。用户配方要保护自用副本和未保存草稿 |
| 散卡店 | [柜台](../../../modules/story/SingleCounter.cs) → [个人买卖](../../../modules/economy/SingleMarket.cs)与[展柜](../../../modules/economy/CardShowcase.cs)。`-Rendered -Shots '28-singles','28-display','28-sale'` 核对原价回购、预算与确认收款。定向测 SingleTradeTests、ShowcaseTests 和 DisplayCounterTests，覆盖进店草稿、同号日限和撤架。批量陈列另测 `28-list,28-rack` |
| [顾客询价](../../../modules/economy/ShopInquiries.cs) | 每位顾客在场时各记一条。未成交便签跨日保留，用 `30-arrival` 复查到货和确定买家。用 [ShopInquiryTests](../../../tests/EgoPro.Journey.Tests/ShopInquiryTests.cs) 覆盖赴约后再访、具名收款、时段代售和日限。展示与结账须使用同一份买家和出价上限 |
| [住宅与阅读](../../../docs/SANDBOX_FLOW.md) | 住宅和街区共用档案。手机与桌面均按横屏验证，左侧本地行动，右侧移动。普通末句可轻点，交易、签约和选句保留明确确认。 |
| [街区](../../../docs/P3.md) | [世界](../../../modules/world/Progression/DistrictVisits.cs)按角色档时段查询在场人物，按改动选 `DistrictJourneyTests` 或 `PracticeInviteTests`，再用 `-Rendered -Shots '30-district','30-talk'` 验证到店、同日改约、相遇、读档和入座。跨日单独用 `-Rendered -Shots '30-makeup','30-tomorrow','30-reunion'` 核对补约和次日入座 |
| [散卡营业](../../../docs/P3.md#自动营业与展柜流水) | [挑卡](../../../modules/economy/ShopCustomers.cs)与[营业簿](../../../modules/economy/ShopLedger.cs)由世界提交。仅推进时段或休息结算。定向跑 ShopHoursTests 和 `-Rendered -Shots '30-business','30-yesterday'` |
| [自动经营](../../../docs/P3.md#自动补货) | `ShopAutomationTests`、`ShopRestockTests` 与 `-Rendered -Shots '30-auto','30-refill','30-funds'`。核对柜台净收与角色余额。先收款，按成交顺序补货，再一并写档。不要用预览、开关和读档触发交易。 |
| [店员排班](../../../docs/P3.md#店员与交班) | 实际到岗覆盖空闲时间，不影响公开行程。用 `StaffScheduleTests`、`ShopRosterTests`、`ShiftSalesTests` 和 `-Rendered -Shots '30-staff','30-duty','30-handover','30-repeat'` 验证。 |
| [签约、还款和仓储](../../../docs/P3.md#公寓产权与地下室设计交接) | `EstateTests` 与 `WarehouseTests` 直接使用正式星辉城配置。用 `-Rendered -Shots '30-sign','30-estate','30-basement','30-warehouse'` 核对登记、角色独立命名、还款、进货和重载。实物调仓不消耗补货预算。 |
| 涂山公寓 | [租约](../../../modules/world/Campaign.Housing.cs)按房号和人员办理，201 固定自住。营业后统一收租和到期腾房。用 `HousingTests`、`ApartmentRentTests`、`ApartmentContentTests` 和 `-Rendered -Shots '30-housing','30-rent','30-checkout'` 复验预览、相遇、两户续租与换日。另用 `30-free-rent,30-negotiate` 核对长期免租与当面重签。改动居民消费或房租实收时用 `ResidentWalletTests`，单独运行 `-Rendered -Shots 30-accounts,30-settle,30-rent-visit`，确认补交计入当天，退租后欠款随人保留。 |
| 同住与分时邀约 | `HouseholdTests` 核对室友与租户互斥。分别用 `30-housemate-talk`、`30-friends`、`30-friday` 复核同室交谈、两人约战和周五旁听。邀约入座后用 `-PlayDuel -Shots '27-challenge','27-hayate'` 核对林飒的原生战果与票根。 |
| 增层与装修 | 仅在公寓现场确认。`ApartmentExpansionTests` 和 `30-expansion` 验证三楼开放、空房装修、搬迁、过夜收款与读档。 |
| 201 自宅 | [房间布置](../../../docs/P3.md#自定义住宅)保存在角色档，与每日状态分开。实机用隔离档确认拖动、撤销、取消、跨日和重启。切换卧室布景后核对家具热点与房号。 |
| 故事补卡 | [商品来源](../../../modules/story/CardSources.cs) → [个人盒装](../../../modules/economy/PersonalBoxes.cs) 或[卡包目录](../../../modules/economy/BoosterCatalog.cs) → [构筑持有量](../../../modules/decks/StoryStock.cs)。单独用 `-Rendered -Shots 28-boxes,28-theme,28-source,28-unbox` 核对取消不入库、按款回看和查卡位置恢复。目录与购物车在同一路径按需加选 `28-catalog,28-cart,28-order`。定向测 MultiBoosterTests、PersonalBoxTests 与 CheckoutTests |
| 新的声明或公式 | [内容读取](../../../modules/content/README.md) → [跨模块契约](../../../modules/contracts/) → 使用方和[作者工具](../../../modules/authoring/)。查 [EraScript](../erascript/SKILL.md) 的工程约定 |
| 原创卡、AI 单打与双打、观战停顿与逐段播放 | [卡表](../../../modules/cards/) → [原生对局](../../../modules/duel/README.md) → [无头入口](../../../apps/headless/)及[对局定位](references/duels.md) |
| 组卡、封面、试手与实战 | [牌盒检查](../../../apps/game/checks/deck_library_check.gd)用 `-Rendered -Shots 01e-library,01e-recipes,01e-clients`，检查 Mod 清单名、跨客户端同名文件、独立草稿和返回定位。实装目录只在显式指定 `01e-library-live` 和 `EGOPRO_CDB_SAMPLE=all` 时验证，不留卡图。 [构筑规则](../../../modules/decks/README.md) → [独立草稿](../../../modules/lobby/FreeDecks.cs) → [工坊操作](../../../apps/game/checks/workshop_check.gd)和[试战验证](../../../apps/game/checks/player_check.gd)。核对预组默认排序与个人排法、分区、YDK／YDKE、保存冲突、热载保护和工坊返回。变更[外部表](../../../modules/decks/README.md#外部禁限表)或虚拟卡池时，复验切表、跨区配额、错表回滚、缺卡查号和长列表回收。[本地卡库](../../../modules/decks/README.md#本地卡库)用 `-Rendered -Shots 01e-cdb` 复查浏览、导出、禁限和授权确认，改动卡图时加 `01e-cdb-art,01e-cdb-grid` 核对独立纹理、滚至末卡、视图切换定位与选中项。改动客户端目录识别或右栏组卡时加 `01e-cdb-sources,01e-cdb-order,01e-cdb-pool`，确认桌面三项独立改目录与复位、来源排序、自动导入和补图。Android 仅用 YGOProMobile 与获授权的附加来源，设备权限另验。另按[验证指南](../../../docs/TESTING.md)单独测试已安装客户端 |
| 资源和导出 | [源内容](../../../content/projects/starcity/)、[随包扩展](../../../content/mods/) → [构建白名单](../../../apps/game/Resources.targets) → [导出预设](../../../apps/game/export_presets.cfg)。先核对[随包限制](../egopro-mod/references/loading.md) |

## 实现与边界

1. 写清初始状态、操作、预期反馈和会破坏预期的反例。按 ID 找到真正提交状态的模块，避免从翻译文本猜操作。每个文件围绕单一职责，先考虑可读性。
2. `modules/` 的 C# 保持纯 .NET 10。业务逻辑、可见性检查、存档提交放到相应模块。Godot 信号、文件读取与参数转换留在 [bridge](../../../apps/game/bridge/)。页面只管理表现与输入。主线程消费后台消息，离场解除订阅并取消本局。
3. 配置和界面标签用 `.erc`，发牌规则用 `.ers`，所有台词用 `.erk`。跨场景台词写在 `scripts/text/`，问候、题词和回信末句用对应场景的 `@TEXT greeting`、`@TEXT inscription`、`@TEXT reply`，演出写在 `@KOJO`。卡片效果走独立 OCG Lua。加载脚本沿用现有沙箱、严格文件分离和生成绑定。禁止为内容脚本开放系统库、文件或网络。
   剧本临时变量用 `@LET` 和 `@SET`。纯演出用 `@PRESET`，台词与流程用 `@FRAGMENT`。剧情配音和图片共用语言回退顺序。验证 `art/locales/` 变体时同时检查基础图所属包和工作台 WebP 与 PNG 诊断。
   - [译文](../../../content/localization/README.md)由内容模块按包校验。游戏启动只读当前语言回退链，工作台检阅全部语言。保留原始 `ContentKey` 与阅读版本，译文只替换可见文字。检查 [ReadingLanguageTests](../../../tests/EgoPro.Journey.Tests/ReadingLanguageTests.cs) 和无界面验证中的 `locale`。
   - [配置文本](../../../modules/content/Localization/ConfigTexts.cs)复用生成器的 `Localized` 标记。故事和卡库共用一次读取，最后再校验未绑定的键。扩展卡片按原路径导出。用 `--card 90001001 --locale ja --preview` 核对三条效果，用大厅测试检查家族分组保持稳定。
   - [阅读状态](../../../modules/story/Reading.Progress.cs)校验已读范围，独立[书签](../../../modules/profiles/Storage/ReadingStore.cs)只保存场景进度。用 [ReadingProgressTests](../../../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs) 验证玩家隔离与续读，用 [dialogue_check](../../../apps/game/checks/dialogue_check.gd) 验证自动阅读、显式停顿和已读跳过。活动结算只能来自最后一句手动确认。
   - [舞台](../../../apps/game/features/story/dialogue/stage.gd)负责切场景与主讲人动作，换拍清理动画，回看暂停。用 `-Rendered -AllLayouts -Shots 03-intro` 检查三种窗口。`dialogue_beat` 仅保存进度，不重建页面或标记整句已读。
   - [资源检查](../../../modules/content/Dialogue/SceneResources.cs)覆盖所有分支和片段的字面量。[演出规则](../../../modules/content/Dialogue/StoryDirections.cs)在同组走位完成后检查占位。[续读构图](../../../modules/story/Reading.Stage.cs)按拍恢复目标，省略角色列表表示沿用，空数组表示全员退场。用 `-Rendered -AllLayouts -Shots 03-intro,03-pair,03-focus,03-wipe,03-letter` 检查镜头、站位、回看暂停和减少动态效果。
   - 调整剧情立绘时，启用龙宫包后用 `-Rendered -Shots '03-cast','03-pair'` 核对八人对白和双人听者。用 `03-proud,03-shy,03-sad` 查看独立透明 WebP 立绘。追加 `03-expression,03-smile` 可对照白栞在同一场景连续两句的表情。表情取景与合成见[NAI 工具](../../../tools/nai/README.md)。
   - [图片依赖](../../../modules/content/Dialogue/StoryArtwork.cs)由工作台和游戏共同使用。新外观需有同包的普通表情，优先使用[立绘选择](../../../modules/content/Dialogue/StoryPortraits.cs)返回的图。通过 [StoryAppearanceTests](../../../tests/EgoPro.Content.Tests/StoryAppearanceTests.cs) 和 [ReviewTests](../../../tests/EgoPro.Workbench.Tests/ReviewTests.cs) 检查回退、无效键和跨包图片。
   - [回退范围](../../../modules/story/Reading.History.cs)由故事模块验证。回看页只提交已完成句的目标序号。验收时从第二句回退到第一句后再跳过已读，必须回到第二句。片段只通过[只读目录](../../../modules/content/Dialogue/SceneFragments.cs)提供。
4. 保留同级 `../EraScript` 与 `../YGOProSharp` 单向引用。修改引用时检查[结构约束](../../../tools/check_structure.py)和[第三方说明](../../../THIRD_PARTY_NOTICES.md)。不改上游。玩家确认来源后才只读访问外部卡库。街区自组允许将本机卡混编并保存为角色配方。保留缺卡占位，复验城市试抽和重载，不把外部卡记入开包库存。卡库管理从我的卡组进入。自由决斗真人单打和双打允许跨来源选组，用 `35-lineup` 核对取消保留阵容、`35-free` 核对实际开局。自由决斗与[混编观战](../../../docs/TESTING.md#混编观战)共享选组目录，`36-picker,36-watch` 核对选组和取消，`36-mixed` 单独核对明暗两种实局。混编观战、自由决斗、工坊单打与街区自组逐局确认一个可信桌面客户端并冻结同源脚本，按[本地试战](../../../docs/TESTING.md#本地试战)复核开局、战果、回放、重载与退出。[YGOPro2 专属观战](../../../docs/TESTING.md#ygopro2-观战)单独逐局授权，所有 AI 席使用同一安装的牌组、卡库和脚本。其他房间仍隔离，不把外部卡库、插画和脚本加入发行物。禁止手改或提交 `apps/game/generated/`。
5. [旧工程](../../../legacy/egopro/)及[旧开发说明](../../../legacy/egopro/.agents/skills/egopro-dev/SKILL.md)仅供历史对照。禁止把归档工程、工具、脚本或输出接到新版构建、验证与资源路径。迁移时重新建立本层契约和测试。

## 验证

使用 .NET 10、Python 3 和 Godot 4.7.2 .NET。先跑本次新增或修复的用例，再按直接影响补测。失败先复跑失败项。以下是按需选用的示例，替换为实际项目、用例和本机编辑器路径。

```powershell
python -X utf8 tools/check_structure.py
dotnet test tests/EgoPro.Journey.Tests -m:1 --filter "FullyQualifiedName~LocalTrialTests"
dotnet build apps/game/EgoPro.Game.csproj -m:1
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
./tools/verify.ps1 -Godot godot -Rendered
```

[verify.ps1](../../../tools/verify.ps1) 已含结构检查和客户端构建，无需提前重复执行。按目标选用 `-Rendered`、`-PlayDuel` 或 `-WatchAi`，多尺寸布局才加 `-AllLayouts`。全测仅按 [AGENTS.md](../../../AGENTS.md#验证) 的特殊情况启用 `-FullTests`，先说明原因。Windows 发行验证另加 `-ExportWindows`。成功后清理临时档案、副本与日志。只在需要截图时加 `-Shots` 和具体页面名，避免重复写入全流程图片或录像。手工排查设置独立 `EGOPRO_GAME_SLOTS`，不要使用用户档案。交付说明实际执行的命令、结果、失败用例、截图目录和未验证平台。
