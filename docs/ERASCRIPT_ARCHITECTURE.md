# EraScript 内容分层与扩展

修改一个数值、名称或剧情时，先从下面的表定位其来源。编辑原文和配置用 UTF-8。使用独立测试项目启动，避免改动玩家存档。

| 目标 | 内容入口 | 校验与运行 |
| --- | --- | --- |
| 默认卡组、初始地点、角色和签名卡 | [project.erc](../data/project.erc)、[characters](../data/characters/)、[opening.ers](../scripts/story/opening.ers) | [Content](../backend/EgoPro.Backend/Content/)、[World](../backend/EgoPro.Backend/World/) |
| 选择角色、演出和剧情分支 | [dialogue.erc](../data/story/dialogue.erc)、[kojo](../scripts/kojo/)、[story](../scripts/story/) | [剧场运行时](STORY_RUNTIME.md)、[脚本宿主](../backend/EgoPro.Backend/Scripting/) |
| 自定义序章 | [开局场景](../data/story/opening.erc)、[渡口示例](../mods/harbor_opening/README.md) | [登记与发牌](../backend/EgoPro.Backend/World/EraRpgWorldService.Onboarding.cs) |
| 选牌与宿敌 | [分配规则](../scripts/story/rivals.ers)、[站位](../data/story/rivals.erc)、[个人剧本](../scripts/kojo/rivals/) | [宿敌数据、关系与图像](RIVAL_ART_AND_STORY.md) |
| 角色委托与伙伴成长 | [委托配置](WORLD_COMMISSIONS.md)、[共鸣教室](../mods/era_training/README.md) | [世界服务](../backend/EgoPro.Backend/World/)、[剧场面板](../frontend/rpg/) |
| 场上怪兽互动 | [动作](../data/ui/duel_spirits.erc)、[口上](../scripts/kojo/duel_spirit_talk.erk) | [决斗指南](DUEL_CONTROLS.md#场上伙伴) |
| 剧场、地图、住家和主题 | [界面数据](../data/ui/README.md)、[原文](../data/text/) | [GDScript 视图](../frontend/rpg/)、[EgoGui 宿主](../bridge/ui/) |
| 卡店供货、报价、店员和公共店面 | [商品](../data/shop/)、[经营规则](../scripts/shop/)、[住家规则](../scripts/housing/) | 后端 PlayerCardShopService 分文件与 World 下的住宅模块 |
| 地块、反应、访客和报价 | [星域配置](../data/altersphere/)、[地块规则](../scripts/altersphere_rules.ers) | [星域服务](../backend/EgoPro.Backend/AlterSphere/) |
| 迷宫节点、奖励和奇遇 | [迷宫数据](../data/dungeon/)、[迷宫脚本](../scripts/dungeon/) | 后端 RoguelikeDungeonService 分文件 |
| 单打、双打与试手 | [defaults.erc](../data/duel/defaults.erc) | [场次服务](../backend/EgoPro.Backend/Duel/)、[决斗前端](../frontend/duel/) |
| 本地化与翻译模板 | [语言包指南](../localization/README_LOCALIZATION.md) | [文本目录工具](../backend/EgoPro.TextCatalog/) |
| 卡组编辑、回退与试手 | [卡组原文](../data/text/deck/) | [编辑会话、导入、历史和校验](../backend/EgoPro.Backend/Decks/) |
| 玩家存档和卡组 | 玩家工作区的 saves 目录 | [存档服务](../backend/EgoPro.Backend/Saves/) |

## 从修改内容到游戏生效

1. 在项目的 `data/` 或已启用 Mod 的 `data/` 新建对应模块的 `.erc` 文件。相同 ID 的后续配置可以覆盖已声明的字段。保持原始 ID 稳定，避免存档、跳转和翻译失去对应关系。
2. 需要计算时在 `scripts/` 的功能子目录写 `.ers` 导出函数。需要演出时在 `.erk` 编写事件与分支。脚本通过已注册宿主申请扣款、改变好感或发放奖励。宿主负责核验余额、目标、状态和重复执行。
3. 后端从默认内容、项目和启用的 Mod 构建快照。使用 `EraGameContentSnapshot.WithLocalization` 绑定当前语言。外部项目热重载会先检查配置解析与脚本编译。配置语法错误或脚本编译失败时沿用上一次生效的内容。新代码发布涉及配置类型或宿主 API 时需要重新构建。
4. `BackendBridge` 在主线程转换事件，按职责拆在 `bridge/BackendBridge.*.cs`。GDScript 收集输入并渲染。已有 EgoGui 页面对接同一快照。交互命令发送稳定的 ID、卡位或选项序号，不发送翻译后的标题充当指令。
5. 回归时比较更改前后同一项目的数值、语言切换、关闭后重开和保存恢复结果。参见 [回归清单](TESTING.md)。

## 例子

### 让试手继承单打 LP，另配手牌

在 Mod 的 `data/duel/defaults.erc` 写入下面的声明。

```text
duel_defaults("default")
    set_tag_lp(20000)
    set_practice_hand(7)
    set_practice_lp(0)
```

场次明确传入的值优先。试手参数为零时继承单打，普通和双打共用默认手牌数。世界修正随后叠加，后端将 LP 限制在 500 到 99999，手牌限制在 1 到 15。界面以场次创建事件和实际棋盘快照为准。改动影响后续新局。

### 修改星域建设价格

```text
field_economy("default")
    set_reforge_cost(75)
    set_free_below(40)
    set_gift_cost(45)
```

地图通过同一个价格查询显示可用报价，实际操作仍需后端核验。余额严格低于免费阈值才免收重铸费用。

### 新增配置类型

- 在 `Content/<领域>/` 单独声明带 `[EraConfig]`、`[EraConfigKey]` 的配置类型和只读定义。把空值、上下限和兼容旧项目的行为写清楚。
- 在 [EraGameContentRegistry](../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs) 的 `CreateContentCatalog` 注册源生成描述符。为合并表、配置分派和快照各补一个入口。测试默认值、目录加载、同 ID 的局部覆盖。
- 将可翻译字段加入 [SourceStrings](../backend/EgoPro.TextCatalog/SourceStrings.cs) 和运行时查找逻辑。为文本或规则添加独立回归，避免引入第二份硬编码数据表。

## 边界与迁移范围

已有 EgoGui 页面仍由 C# 绘制。纯后端保留协议、状态机、合法性校验、旧存档迁移、沙箱配额和缺配置时的兼容值。历史日志、外部卡库文本、用户自定义名称及部分旧界面或诊断提示仍保留生成时原文。新增内容应走上述接口。每个模块的迁移以运行时使用、翻译导出和对应回归全部接通为准。

## 交互参考

以下目录相对 EgoPro 仓库根目录，供本机开发时只读对照。它们不参与构建和分发。目录名相近的客户端有各自独立的实现。

| 工程与本地版本 | 源码目录 | 交互入口 |
| --- | --- | --- |
| MDPro3，Unity 6000.0.24f1 | `../YGOProSharp/.external/MDPro3-master/MDPro3-master/Assets/Scripts/MDPro3/` | `Duel/Message/DuelMessage.cs` 的 `GameMessage_SelectChain`、`GameMessage_SelectPlace`，`UI/ServantUI/OcgCoreUI.cs` 的选卡弹窗与三档连锁，`UI/ServantUI/DeckEditorUI.cs` 的拖放、换副、试手 |
| YGOPro，C++ 客户端，`nanahira/ygopro`，`f90d5bb08` | `../YGOProSharp/.external/ygopro-scripting-workflow/ygopro/gframe/` | `duelclient.cpp` 的消息解析和应答，`event_handler.cpp` 的 `ClientField::CancelOrFinish`，`deck_con.cpp` 的卡组编辑与筛选 |
| YGOPro v2，Unity 5.6.7f1，`lllyasviel/YGOProUnity_V2`，`b90f5bb` | `.external/YGOProUnity_V2/Assets/SibylSystem/` | `Ocgcore/Ocgcore.cs` 的 `realizeCardsForSelect`、`ES_placeSelected`、`ES_mouseUpRight`，`deckManager/DeckManager.cs` 的拖放与 YDK 存取 |
| YGOPro3，Vue / Tauri，`jwyxym/YGOPro3`，`e97495e` | `.external/YGOPro3/src/pages/` | `duel/scene/activate.ts` 的点选、`duel/selecter/cards.vue` 的确认条件及 `deck/drag.vue` 的分区拖放 |

MDPro3 的源码包有两层同名目录，Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准。本机实际对照的客户端来自启动器 BYOD 目录设置，分别为 MDPro3 v1.4.0 与 YGOPro2 v2.4.d 1036.2。隔离验证包含各自的卡组编辑与一局本地人机对战。源码目录与本机安装版不要求一一对应。EgoPro 自身的连锁按键和选区状态分别在 [duel_chain_input.gd](../frontend/duel/duel_chain_input.gd) 与 [duel_board_selection.gd](../frontend/duel/duel_board_selection.gd)。协议数据由 [后端监视器](../backend/EgoPro.Backend/DuelBackendService.Monitor.cs) 适配。

分支锁定和进度恢复的交互参考 [Naninovel 的选项说明](https://naninovel.com/guide/choices) 与 [状态管理](https://naninovel.com/guide/state-management)。项目使用现有的 EraScript 语法、C# 运行时及原创界面，未引入上述项目的脚本、运行库或美术。
