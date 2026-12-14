# EraScript 内容分层与扩展

用 UTF-8 编辑项目或 Mod。配置和原文放在 `data/*.erc`，数值函数与宿主钩子放在 `scripts/*.ers`，台词、分支和演出提示放在 `scripts/*.erk`。各目录可按功能分层。原生卡片效果脚本另由决斗核心加载。

## 星讯、居民与奖励

[星讯](CITY_LINK.md)将通信、试乘、季度赛和查档分别放在 [scripts/circuit/](../scripts/circuit/) 的四个 `*.activity.ers` 文件中，预览和执行使用同一份只读规则。世界侧校验档案、时钟、选项与开赛凭据。奖励在 [data/missions/03_circuit.erc](../data/missions/03_circuit.erc) 声明。文本目录同时收集 `mission.<id>.*` 与 `deck.<id>.title`。

[居民日程](NPC_SCHEDULES.md)由 [data/world/schedules/](../data/world/schedules/) 声明。读取公开活动不改变角色所在房间。脚本需要顺延或改期时遵守日历和存档的优先级。

## 同级 EraScript 更新后的接口

以本机 EraScript `4a4a39d` 源码及工作区说明核对。EgoPro 单向引用同级库。项目专用的剧场指令通过源生成器注册，不需要修改上游解析器。

| 内容 | 当前写法与注册位置 | 迁移要点 |
|---|---|---|
| `.erc` | `solo_gate("id")` 后接 `set_title("标题")` 等调用。参考[声明](../data/solo/01_starlight.erc)和[对应配置类型](../backend/EgoPro.Backend/Content/Solo/SoloConfigs.cs)。 | 上游已移除花括号配置块。目录默认值使用 `_defaults.erc` 与 `defaults("类型")`。普通 `.ers` 函数体和 `@DO { ... }` 仍允许花括号。 |
| 配置扩展 | `[EraConfig]`、`[EraConfigKey]` 与字段、组合动词或映射描述生成目录与读取器。[内容注册表](../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs)在 `CreateContentCatalog` 中注册。 | 仍需接入合并、范围校验、快照和消费方。生成描述符不自动实现业务。 |
| `.erk` | 上游 `[EraKojoHook]` 可描述新事件。`[EraKojoLibrary]`、`[EraKojoCommand]`、`[EraKojoMetaKey]` 分别声明指令库、动作和选项元数据。 | 新钩子还需有实际触发方和上下文。静态目录、运行时、工作台及语言服务都要按使用范围加载描述符。不能仅靠通用命令行工具判断项目扩展是否可用。 |
| 剧场执行 | [共享目录](../backend/EgoPro.Backend/Scripting/EraScriptCatalogRegistrar.cs)注册指令。[剧场会话](../backend/EgoPro.Backend/Scripting/EraVnTheaterEngine.Runtime.cs)对当前 VM 安装生成的函数。 | `SchemaOnly` 仅生成描述。实际可调用范围取决于宿主。世界钩子、数值沙箱和剧场各有运行时，不能假定共享同一套舞台动作。 |

[剧场指令、资源条件和存档](STORY_RUNTIME.md)说明当前已接入的写法。[GAL 与 SLG](GAL_SLG.md)将已有能力和后续的已读跳过、回顾及经营交接分开。新增脚本先用真实项目目录编译，再分别检查运行、读档和翻译。相关用例见[剧场指令回归](../backend/EgoPro.Backend.Tests/VnCheckpointTests.TheaterCommands.cs)。

## 按功能查找文件

| 目标 | 内容入口 | 校验与运行 |
| --- | --- | --- |
| 默认卡组、初始地点、角色和签名卡 | [project.erc](../data/project.erc)、[角色](../data/characters/)、[预组](../data/cards/)、[opening.ers](../scripts/story/opening.ers) | [Content](../backend/EgoPro.Backend/Content/)、[World](../backend/EgoPro.Backend/World/) |
| 城市、片区和房间 | [地图数据](../data/world/maps/)、[地图背景](../data/ui/map/) | [地图界面](../frontend/rpg/world_map.gd) |
| 选择角色、演出和剧情分支 | [dialogue.erc](../data/story/dialogue.erc)、[kojo](../scripts/kojo/)、[story](../scripts/story/) | [剧场运行时](STORY_RUNTIME.md)、[脚本宿主](../backend/EgoPro.Backend/Scripting/) |
| 自定义序章 | [开局场景](../data/story/opening.erc)、[初遇素材](TUSHAN_SISTERS_ART_AND_DESIGN.md)、[渡口示例](../mods/harbor_opening/README.md) | [登记与发牌](../backend/EgoPro.Backend/World/EraRpgWorldService.Onboarding.cs) |
| 选牌与宿敌 | [分配规则](../scripts/story/rivals.ers)、[站位](../data/story/rivals.erc)、[个人剧本](../scripts/kojo/rivals/) | [宿敌数据、关系与图像](RIVAL_ART_AND_STORY.md) |
| 角色委托与伙伴成长 | [委托配置](#添加剧场委托)、[共鸣教室](../mods/era_training/README.md) | [世界服务](../backend/EgoPro.Backend/World/)、[剧场面板](../frontend/rpg/) |
| 场上怪兽互动 | [动作](../data/ui/duel_spirits.erc)、[口上](../scripts/kojo/duel_spirit_talk.erk) | [决斗指南](DUEL_CONTROLS.md#场上伙伴) |
| 剧场、地图、住家和主题 | [界面数据](../data/ui/README.md)、[原文](../data/text/) | [GDScript 视图](../frontend/rpg/)、[EgoGui 宿主](../bridge/ui/) |
| 卡店供货、报价、店员和公共店面 | [商品](../data/shop/)、[经营规则](../scripts/shop/)、[住家规则](../scripts/housing/) | 后端 PlayerCardShopService 分文件与 World 下的住宅模块 |
| 地块、反应、访客和报价 | [星域配置](../data/altersphere/)、[地块规则](../scripts/altersphere_rules.ers) | [星域服务](../backend/EgoPro.Backend/AlterSphere/) |
| 迷宫节点、奖励和奇遇 | [迷宫数据](../data/dungeon/)、[迷宫脚本](../scripts/dungeon/) | 后端 RoguelikeDungeonService 分文件 |
| 单打、双打与试手 | [defaults.erc](../data/duel/defaults.erc) | [场次服务](../backend/EgoPro.Backend/Duel/)、[决斗前端](../frontend/duel/) |
| 本地化与翻译模板 | [语言包指南](../localization/README_LOCALIZATION.md) | [文本目录工具](../backend/EgoPro.TextCatalog/) |
| 卡组编辑、回退与试手 | [卡组原文](../data/text/deck/) | [编辑会话、导入、历史和校验](../backend/EgoPro.Backend/Decks/) |
| 玩家存档和卡组 | 玩家工作区的 saves 目录 | [存档服务](../backend/EgoPro.Backend/Saves/) |

## 创建和启用 Mod

新包使用 [mod.ers 与写卡声明](CARD_AUTHORING.md)。读取时只分析字面量，清单不执行代码，旧版 JSON 只作兼容。

建议先在隔离工作区复制一个最接近的例子。下表给出仓库中 `mod.ers` 的默认值，本地启用状态可能已在工坊中更改。

| 示例 | 默认启用 | Godot 内置导出 | 学习重点 |
| --- | --- | --- | --- |
| [共鸣教室](../mods/era_training/README.md) | 是 | 是 | 自定义行动、预览与持久化 |
| [清晨渡口](../mods/harbor_opening/README.md) | 否 | 否 | 替换故事序章，保持签约和选牌进度 |
| [龙宫三姐妹](../mods/ryugu_sisters/README.md) | 是 | 是 | 按角色拆分档案、多人事件、换装与图鉴 |

1. 建立 `mods/<目录名>/mod.ers`，使用独立的 `id`。复制示例后先把 `bundle` 设为 `false`，再调整角色、事件 ID 和所有包含目录名的路径。仅需改价时，写一份同 ID 的字段覆盖即可。
2. 在工坊启用 Mod，检查 `mods/mod_load_order.json`。当前[扫描器](../backend/EgoPro.Backend/Studio/StudioManifestService.cs)按**目录名**处理本地禁用和排序。禁用列表优先，显式排序的其余项启用并先加载，剩余项依次按清单 `load_order` 和目录名排序。不要依赖 `add_dependency` 声明自动排好覆盖顺序。
3. 在 Mod 下按需创建 `data/`、`scripts/`、`localization/`、`package/` 及立绘等目录。工作区根目录名称可由 [egopro.project.json](../egopro.project.json) 指定。Mod 内仍使用约定的子目录名。
4. 单独决定是否随 **Godot** 导出。导出预设排除本地 `mods/`，[项目 Mod 插件](../addons/project_mods/plugin.gd)只收集 `set_bundle(true)` 的清单及指定子目录、扩展名。插件不打包本地排序、存档、符号链接和 ZIP 语言包。随 Mod 导出的译文使用 JSON、PO、CSV 或 TSV 散文件。

## 从文件到游戏画面

- **配置**由 [EraGameContentRegistry](../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs) 依次读取可探测到的默认目录、工作区和启用的 Mod。各目录递归按路径排序，重复的绝对路径只读一次。同类型同 ID 的后续声明增量覆盖已提供的字段。`extends` 的父项应先加载。移动配置文件时保留实体 ID，移除旧汇总文件中的重复声明。
- **脚本**由[工作区](../backend/EgoPro.Backend/EgoProWorkspaceLocator.cs)按项目及启用的 Mod 枚举。每个脚本目录先读 `.ers` 再读 `.erk`。部分玩法服务还会通过 [EraScriptFileLocator](../backend/EgoPro.Backend/Scripting/EraScriptFileLocator.cs) 先探测默认脚本。数值查询可能反复执行，避免在报价或预览阶段扣款、发奖。不同服务按各自接口分派钩子，见[脚本目录说明](../scripts/README_SCRIPTS.txt)。
- **执行**由 C# 宿主限制脚本可用接口和资源，校验目标、余额、状态与重复提交，再更新世界和存档。`BackendBridge` 在主线程派发视图事件。GDScript 和已有的 EgoGui 页面显示快照，提交稳定 ID、卡位或选项序号。译文只用于展示。
- **热重载**可在桌面开启 `hot_reload_enabled`，移动端可手动重载。检查 [project_hot_reloaded](../backend/EgoPro.Backend/DuelBackendService.Workspace.cs) 的 `success` 和诊断。配置或前置脚本编译被拒绝时保留原快照，随后各玩法服务另行装入脚本，仍需实际触发目标事件。修改较长剧情前先结束对话并另存，恢复时会核对剧本摘要。
- **资源刷新**有单独的边界。[文件监听器](../backend/EgoPro.Backend/ExternalProjectHotReloader.cs)不监听普通图片。新增立绘后手动刷新并重开面板。替换已挂载的同路径 `.pck` 后重新启动，详见[资源包说明](../package/README_PACKAGE.txt)。

## 例子

### 让试手继承单打 LP，另配手牌

在 Mod 的 `data/duel/defaults.erc` 写入下面的声明。

```text
duel_defaults("default")
    set_practice_hand(7)
    set_practice_lp(0)
```

[场次参数解析](../backend/EgoPro.Backend/Content/Duel/DuelDefaults.cs)优先使用请求中明确给出的正值。试手参数为零时继承单打，普通和双打共用默认手牌数。世界修正随后叠加，后端将 LP 限制在 500 到 99999，手牌限制在 1 到 15。界面以场次创建事件和实际棋盘快照为准。改动影响后续新局。

### 修改星域建设价格

```text
field_economy("default")
    set_reforge_cost(75)
    set_free_below(40)
    set_gift_cost(45)
```

地图通过同一个价格查询显示可用报价，实际操作仍需后端核验。余额严格低于免费阈值才免收重铸费用。

### 添加剧场委托

接单、结算和存档规则见[剧场委托](EGOALTERSPHERE_DESIGN.md#剧场委托)。
1. 在项目或 Mod 的 `data/` 下创建 `.erc`，使用独立且长期稳定的 `ui_entry` ID。委托使用 `commission` 类型。步骤用 `+` 连接 `talk` 和 `duel`，区分大小写，长度上限为 80 个字符。非法步骤会使该条目不可用。

```ers
ui_entry("dispatch_repeat")
    set_kind("commission")
    set_label("再约一局")
    set_detail("同一位对手，打完两局再回来登记。")
    set_action("duel+duel")
    set_order(40)
```

2. 在项目的 `world_commission_dp(id)` 函数中、最终 `return 0` 之前加入以下分支。Mod 通过同名导出函数覆盖时要保留其他仍需开放的委托报价。

```ers
if (id == "dispatch_repeat") { return 200 }
```

3. 报酬函数返回 1 至 1,000,000 的整数 DP。无有效报价的委托暂停接单。已接取的对象、步骤和报酬会保留到领取或放弃。停用提供该委托的 Mod 时，这笔委托不再显示或推进，恢复同一 ID 后可以继续。
4. 译名使用 `ui.entry.dispatch_repeat.label` 和 `ui.entry.dispatch_repeat.detail`。缺译时使用原文。操作与状态的原文在 [界面文案](../data/text/rpg/commissions.erc)。

#### 委托回归

```powershell
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter FullyQualifiedName~WorldCommissionTests
dotnet build EgoPro.csproj
./tools/test_ui.ps1 -Godot $Godot -Cases commission_smoke
```

`$Godot` 指向 Godot .NET 可执行文件，参见[隔离测试](TESTING.md)。重点检查错误目标不推进、重复领取被拒绝、存读档后仍按接单时的报酬结算。需要图形渲染时为最后一条命令追加 `-Rendered`。

### 新增配置类型

- 在 `Content/<领域>/` 单独声明带 `[EraConfig]`、`[EraConfigKey]` 的配置类型和只读定义。把空值、上下限和兼容旧项目的行为写清楚。
- 在 [EraGameContentRegistry](../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs) 的 `CreateContentCatalog` 注册源生成描述符。为合并表、配置分派和快照各补一个入口。测试默认值、目录加载、同 ID 的局部覆盖。
- 将可翻译字段加入 [SourceStrings](../backend/EgoPro.TextCatalog/SourceStrings.cs) 和运行时查找逻辑。为文本或规则添加独立回归，避免引入第二份硬编码数据表。

## 边界与迁移范围

已有 EgoGui 页面仍由 C# 绘制。纯后端保留协议、状态机、合法性校验、旧存档迁移、沙箱配额和缺配置时的兼容值。历史日志、外部卡库文本、用户自定义名称及部分旧界面或诊断提示仍保留生成时原文。新增内容应走上述接口。每个模块的迁移以运行时使用、翻译导出和对应回归全部接通为准。

## 交互参考

剧场分支、事件候选和恢复规则见[剧场运行时](STORY_RUNTIME.md)。决斗选区和连锁的操作约定见[决斗与卡组编辑](DUEL_CONTROLS.md)，输入实现位于 [duel_chain_input.gd](../frontend/duel/duel_chain_input.gd) 与 [duel_board_selection.gd](../frontend/duel/duel_board_selection.gd)，协议适配见[后端监视器](../backend/EgoPro.Backend/DuelBackendService.Monitor.cs)。

改完内容后在隔离项目中依次检查新档、已有存档、Mod 同键覆盖、缺译、越界和热重载失败后的恢复。执行步骤见[回归清单](TESTING.md)。
