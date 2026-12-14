# 界面与主题 Mod

要给当前项目换色、调整剧场按钮或扩展店面，在已启用 Mod 的 `mods/<id>/data/ui/` 下添加 UTF-8 的 `.erc` 文件。本文路径以外部项目根目录为起点。`ui_theme` 定义调色板，`ui_entry` 配置已注册的界面入口，`ui_text` 提供带键的原文。新增控件、交互方式或操作类型仍需前端和后端支持。

| 需要修改 | 对应文件 |
| --- | --- |
| 主题与色值 | [基础与派生配色](themes/)、[默认浅空蓝](themes/05_skyline.erc) |
| 首页、立绘与剧场底栏 | [首页配置](lobby/)、[stage.erc](stage.erc) |
| 地图背景与公寓目录 | [地图配图](map/)、[公寓及店面](residence/) |
| 委托与决斗中卡灵互动 | [委托](commissions.erc)、[卡灵操作](duel_spirits.erc)、[卡灵对白](../../scripts/kojo/duel_spirit_talk.erk) |
| 行动、图标与脚本入口 | [行动分类与定义](../actions/commands/)、[commands.ers](../../scripts/story/commands.ers) |
| 剧场面板、世界叙事、经营反馈原文 | [text/rpg](../text/rpg/)、[text/world](../text/world/)、[text/shop](../text/shop/) |
| 语言包与散文件 | [localization](../../localization/README_LOCALIZATION.md) |

## 用一个入口验证覆盖

若项目还没有这个 Mod，先在 `mods/ice/mod.ers` 声明它。

```ers
mod("ice")
    set_name("冰湖")
    set_enabled(true)
```

在 `mods/ice/data/ui/10_stage.erc` 中给行动总览改名。下面只改一个字段，保留原入口的种类。

```text
ui_entry("stage_actions")
    set_label("今日行动")
```

启用后在剧场看右下角按钮和打开后的标题。若语言包已翻译 `ui.entry.stage_actions.label`，先切换到原文检查，再更新译文。可参考[同键覆盖与热载测试](../../backend/EgoPro.Backend.Tests/ExternalProjectHotReloadAndLocalizationTests.cs)。

## 加载与热更新

先读取能探测到的默认 `data/`，再读取工作区 `data/`，最后加载已启用 Mod 的 `data/`。各目录递归扫描 `.erc` 并按路径排序，重复的绝对路径只读一次。相同类型、相同 ID 的后续声明可增量覆盖已加载字段。Mod 的启停与顺序由 `mods/mod_load_order.json` 和各自的 `mod.ers` 共同决定。

桌面工作区开启 `hot_reload_enabled` 后会监听已有目录。保存脚本、配置、语言文件后等待自动重载，或从工坊手动热载。Android 和 iOS 使用手动热载。新增根目录、更改图片后可手动刷新并核对资源索引，图片本身不在脚本监听扩展名中。修改项目清单里的根路径后重新打开项目。

## 在游戏中选色

打开「设置 → 常规与画面 → 界面配色」。默认目录的八份配置最终得到七个不同 ID。已选主题按 ID 保存，找不到时回退到默认的浅空蓝。

| 外观 | 主题与 ID |
| --- | --- |
| 浅色 | 浅空蓝 `skyline`（默认）、晴空蓝 `azure`（原白底）、海盐青 `lagoon`、鸢尾蓝 `iris` |
| 深色 | 深夜蓝 `midnight`、暮影紫 `dusk`、松夜青 `pine` |

浅空蓝以 `#ADD8E6` 为主色，背景用 `#B8D0E1`，卡片用 `#9FBFDC`，主按钮用 `#69A5D3` 搭配深色文字。

## 从现有主题派生

在 `mods/ice/data/ui/20_theme.erc` 中添加一个预设。

```text
ui_theme("ice")
    extends("skyline")
    set_name("冰湖")
    set_subtitle("深蓝文字与冰蓝按钮")
    set_order(80)
    set_colors({
        "Accent": "#006588",
        "AccentBright": "#005275",
        "AccentDark": "#063B5A",
        "TextOnAccent": "#FFFFFF",
        "AccentSelectedTint": "#D2F2FF",
        "TextPrimary": "#163654",
        "PanelGlass": "#F5FBFFF2",
        "LobbySky": "#6CE8FF"
    })
```

基类需要先加载。颜色按键继承，支持 `#RRGGBB` 和 `#RRGGBBAA`。如果只想改当前预设，直接使用原主题 ID 并省略 `extends`。通用颜色键见 [基础配色](themes/00_skyline_base.erc)。[晴空蓝](themes/04_azure.erc) 先继承原有白底，再由[浅空蓝](themes/05_skyline.erc) 更新 `skyline`。后续修改父项不会重新计算已经派生的配色。建议先改共享颜色。主按钮使用 `Accent` 搭配 `TextOnAccent`，面板正文用 `TextPrimary`、`TextMuted`，导航选中底色用 `AccentSelectedTint`。主面板和按钮使用 `BgModalTop`、`BgModalBot`、`BgSubmenuRow`、`BgBlackBtn`。正文和背景的目标对比度至少为 4.5∶1。

`LobbySky` 负责青色装饰，`LobbyNavy` 负责深蓝标题和字幕底色，`Highlight` 负责黄色提示，`LobbyShade` 负责阴影。可选的 `LobbyInk`、`LobbyOcean`、`LobbyGlass`、`LobbyHoverIce` 分别回退到 `TextPrimary`、`Accent`、`PanelGlass`、`PanelGlassHover`。这些字段供首页、剧场及原生面板共用。

深色配色可以继承 `midnight`、`dusk` 或 `pine` 并显式声明 `set_is_light(false)`。使用 `CyanBright` 标注价格和选中项。主按钮的渐变两端 `Accent` 和 `AccentDark` 都要能衬托 `TextOnAccent`。如果 `AccentBright` 与按钮文字对比度不足，界面会自动从 `Accent` 派生悬停色。切换配色时，检查同台角色和分支焦点是否保留，通知是否遮挡选项。

## 为界面和剧情添加翻译

把原文放到项目或 Mod 的 `data/text/` 下。键使用稳定 ID。下面的例子修改卡店的更名结果。

```text
ui_text("shop.counter.rename")
    set_text("店铺已更名为「{name}」。")
```

对应的 `localization/en-US/shop.json` 可以这样写。

```json
{
    "shop.counter.rename": "Shop renamed to {name}.",
    "ui.theme.ice.name": "Ice Lake",
    "ui.entry.venue_studio.label": "Craft Studio"
}
```

- 文本查询依次使用当前语言、同语种变体、`ui_text` 原文，再使用调用方给出的默认值或键名。翻译时保留 `{name}`、`{count}` 等命名占位符，顺序可以调整。
- 主题名和副标题用 `ui.theme.<id>.name` 与 `ui.theme.<id>.subtitle`。首页、住宅、装修和公共店面的名称与详情用 `ui.entry.<id>.label`、`ui.entry.<id>.detail`。没有译文时保留目录原值。
- 卡店目录支持 `shop.pack.<id>.name`、`shop.tier.<level>.title`、`shop.facility.<id>.name`、`shop.customer.<id>.line.<index>` 等键。顾客名称和候选台词的索引从 0 开始。避免重排已有的台词条目，以免对应译文错位。
- 世界脚本使用 `Story.text("键")`，例如 [world_journey.erk](../../scripts/kojo/world_journey.erk) 中的开局与同行事件。添加可翻译的自定义行动见 [脚本目录说明](../../scripts/README_SCRIPTS.txt)。

## 调整剧场与首页

```text
ui_entry("dock_rest")
    set_order(5)
    set_label("休息")

ui_entry("dock_sleep")
    set_hidden(true)

ui_entry("dock_talk")
    set_kind("stage_dock")
    set_action("talk")
    set_label("对话")
    set_order(25)
```

- 剧场快捷栏见 `stage.erc`。底部从左依次是「探索、人物、地图」。`player_sheet` 和 `transit` 分别直接打开人物和地图，其他入口的 `action` 匹配 `data/actions/` 中已经注册的 `action_key`，图标、颜色、启用状态和指令编号取自后端快照。未注册的入口跳过。宽度不足时，后面的操作仍可在行动总览中找到。
- 首页轮播、引导和立绘键见 `lobby/`。轮播 `kind` 为 `banner`，可用动作有 `world`、`duo`、`practice`、`deck`、`credits`。图片键使用启动器已注册的图像。试手在大厅直接启动，任务、关卡和 CG 由故事剧场打开。
- 改动作名称与图标用 `.erc`。行为与数值规则写入 `.ers`，口上事件写入 `.erk`。新增行动时在 `command` 里指定 `set_script_hook`，由对应的导出函数处理。避免与已有动作使用相同编号。

## 行动总览与多人互动

点剧场右下角的「行动总览」或按 A。宽屏在左侧选择分类，竖屏和窄屏在顶部选择。Q / E 或手柄肩键切换分类，Page Up / Page Down 或底部箭头翻页。数字键 1–9 选择本页的前九项。带锁的行动会保留条件提示。Esc 或点击面板外部退出。

备战页先查 `duel_showcase.<模式 ID>`，再查 `duel_showcase`。模式 ID 沿用 `single_1v1`、`match_bo3`、`tag_2v2` 和 `spectate`。默认使用已注册的 `bg:duel_partners`。可在 Mod 的 `data/` 内用独立的 `.erc` 给单局模式换一张已经注册的背景。

```text
ui_entry("duel_showcase.single_1v1")
    set_kind("stage")
    set_order(131)
    set_art("bg:academy")
```

图像居中裁切。主体放在中上部，底部留给标题和说明。按钮、文字和选中状态由界面绘制。详见[界面制作](../../.agents/skills/egopro-dev/references/ui.md)。

同室多人时默认同台，每次显示最多三位。按住立绘横拖会实时跟手，短促轻扫可以连续翻过几位。也可以点两侧箭头、按方向键或手柄肩键。点角色可单独互动，点「一起聊」可直接和当前展示的角色聊天。点「单人显示」后，可通过「多人同台」返回。

在同室角色栏点「多人互动」或按 G，勾选至少两人后确认。可以全选或点「调整成员」重选。选好后仍能滑动浏览其他同室角色。多人畅谈和赠礼只处理勾选名单，滑动不会替换它。剧情演出可同时展示四位，更多人参与时会跟随发言人切换。脚本事件可以使用自己的出场名单。

`scripts/world_gameplay.ers` 中的 `on_action_group_chat` 和 `on_action_group_gift` 使用下列宿主接口。

| 函数 | 含义 |
| --- | --- |
| `Chara.get_interaction_count()` | 当前实际在场的参与人数 |
| `Chara.get_interaction_id_at(i)` | 按选择顺序读取 ID，从 0 开始，越界为空字符串 |
| `Chara.get_interaction_names()` | 参与者短名摘要 |

旧脚本的 `Chara.get_room_npc_*` 仍查询整个房间。需要支持部分成员时，请改用以上接口。自定义礼物单价使用 `calc_gift_cost()`，界面预览和结算共用此值。

## 快捷键与验证

M 和 P 都打开探索地图。对话中空格或回车补全当前台词，再次按下继续。手柄方向键切换分支，确认键选择。决斗中 P 打开阶段选择。

编译 `EgoPro.csproj` 后，执行 `./tools/test_ui.ps1 -Godot <Godot 控制台程序路径>`。需要检查图形渲染时追加 `-Rendered`。两种模式都创建一次性外部项目，避免触碰游戏进度。触摸模拟测试覆盖输入焦点、多人选择、对话和地图，Android 系统键盘仍需在设备上核对。

## 建筑背景与寻人

探索地图默认显示以住家为中心的建设路线。选择相邻空地，再选一张建筑卡并确认建设。空地不会把路线继续向外延伸，旧存档的孤立建筑可移动或回收。选择「附近」或「当前」可查看玩家所在建筑。「街区」和「世界」用于远距离出行。

建设地块和访客规则位于 `data/altersphere/`。`fields/` 声明可建地块，`economy.erc` 控制费用和奖励，`visitors/` 与 `visitor_rules.erc` 分别定义指定访客和通用匹配条件。访客赠礼使用 `field_economy` 的 `gift_cost`，多人赠礼使用 `calc_gift_cost()`。

建筑卡片上显示头像，空间不足时以「+人数」汇总。点建筑看全员，点「找人」按角色查看所在建筑，再确认前往并聚焦。真实在场名单来自世界快照。住家建设中的「建筑访客」来自地块吸引名单，可以交谈、委托、联合值班或组队。

在外部项目 `backgrounds/` 放入以房间 ID 或建筑 ID 命名的 PNG、JPG、JPEG 或 WebP，可直接为单个地点配图。也可以通过 `mods/<id>/data/ui/map.erc` 让多个地点共用一张图。以下示例把工坊指向 `backgrounds/my_workshop.webp`。

```text
ui_entry("map_city_atelier")
    set_kind("map_art")
    set_art("my_workshop")
```

同名房间图片优先，其次按映射键加载图片。没有单独指定时，已揭示房间复用街区图片，建设地块按建筑类型匹配。默认示例见 [地图配图](map/)。缺头像时节点显示姓名首字。

## 卡店的库存与委托

- 「采购回收」可以整件购入卡包和卡组，也能收购每日限量单卡。「商品库存」支持市价上架、拆封或选择收礼人。已付款的密封库存拆开时不会再次扣款。批量开包是单独的即买即拆操作。
- 「营业柜台」可以调价、下架、手动接单、议价或决斗。成交后相关卡牌或卡组的热度上升，影响报价和之后进店的顾客构筑。跨日更新供货与热度，反复开关店不会刷新回收报价。
- 「店员伙伴」先安排驻店，再委托代售并开门营业。游戏时间推进时店员也会接单。基础报价由 [market.ers](../../scripts/shop/market.ers) 的 `calc_shop_quote` 控制，赠礼好感由 [promotion.ers](../../scripts/shop/promotion.ers) 的 `calc_trade_gift` 控制。[staff.ers](../../scripts/shop/staff.ers) 的 `shop_staff_minimum_percent` 默认将代售阈值设为市价的 85%。
- 赠礼从库存扣除一件，记录到收礼人名下。更换 NPC 的决斗卡组需在「店员伙伴」另行确认，可使用卡组编辑器保存的本地构筑。保留对应的本地卡组文件供后续决斗读取。

[卡店目录](../shop/) 按卡包、顾客、设施和等级分文件。抽包和主题卡池见 [shop_rules.ers](../../scripts/shop_rules.ers)，开局资金、配额和回收见 [stock.ers](../../scripts/shop/stock.ers)，议价逻辑见 [customer.ers](../../scripts/shop/customer.ers)，单卡报价和趋势见 [pricing.ers](../../scripts/shop/pricing.ers)。修改开局参数只影响新游戏。改价时请同时核对 `data/text/shop/market.erc` 中的趋势说明。

例如，想把每次调价的步长改为 5 DP，在 `mods/<id>/scripts/pricing.ers` 中只放下列导出函数即可。

```text
export function shop_ask_step() { return 5 }
```

热载后打开已上架的商品，确认报价按钮按新步长变化。后端的 `shop_market_view` 返回 `heat_limit`、`price_min` 和 `price_step`，有商品的货架还会返回 `price_down` 和 `price_up`。视图直接使用这些值，成交时仍由后端检查库存、资金和报价。

## 首页换人和游戏内换立绘

- 首页点「换人」，按姓名或 ID 搜索。勾选顺序就是从左到右的展示顺序。再次点选可取消，点「重新选择」后只选一位即可单人展示。确认后保存在当前项目的启动器设置中，最多三位。
- 游戏中点角色卡片的「换立绘」，或从角色图鉴打开选择窗口。选缩略图预览，确认后修改当前存档的角色立绘。筛选、预览和返回都不会修改存档。只有一套图时，剧场卡片省略换图按钮。
- 项目可将图片放在 `portraits/<角色 ID>/`，启用的 Mod 使用 `mods/<模组 ID>/portraits/<角色 ID>/`。支持 PNG、JPEG 和 WebP。文件名用作标签，例如 `默认.png`、`私服.webp`。首页以日常立绘作为候选，名称来自同 ID 的角色档案或首页配置，缺少名称时显示 ID。项目根目录的同名角色文件夹优先于 Mod。立绘文件夹提供图片，加入世界的 NPC 仍需角色档案。
- 在 `ui_entry` 中用 `set_kind("portrait")` 和 `set_art("npc:角色ID")` 指定首页优先展示的角色。移除 Mod 后无法解析的选项会跳过。

## 公寓与一楼公共区

地图 → 公寓。初始卡店位于一楼，自住的 201 室位于楼上，202 至 209 可安排入住。默认每层八间可分配住房，升级后容量依次为 32、96、224、512 户。空房不生成 NPC。一个角色只有一个住址，迁居自动腾出原房，值班或同行时保留当前行程。人物的实际位置会反映在附近地图上。

在「装修」预览并确认方案。同一栋楼已购买的方案可免费切换。「扩建」可新增公寓或共享卡店库存的分店。「公共区」提供餐厅、咖啡厅、游戏厅、超市和漫展。每个公共店面 ID 可建一次，默认配置下，所有新增楼宇和公共店面合计最多 20 个。建成后可以从附近地图进店。每日结算包含租金、零售分红和公共店面收益。公共区客流取决于入住人数及现场访客。

Mod 可在 `mods/<模组 ID>/data/ui/residence.erc` 加入下列配置。图片可放在外部项目的 `backgrounds/my_studio.webp`。

```text
ui_entry("venue_studio")
    set_kind("public_venue")
    set_label("手作体验馆")
    set_detail("居民可以来这里交流创作。")
    set_action("plaza")
    set_art("my_studio")
    set_order(60)
```

`action` 使用 `rest`、`arena`、`shop` 或 `plaza` 作为地点类型。沿用现有公共区的出行、人物和结算逻辑。新店默认需 600 DP。在 [venues.ers](../../scripts/housing/venues.ers) 中，`public_venue_value(id, operation, level, visitors)` 分别按 `build` 和 `daily` 返回造价与每日净收入。Mod 若导出同名函数，需要同时保留希望沿用的其他店面规则。

[住宅规则](../../scripts/housing/property.ers) 中的 `property_value(kind, level, count)` 管理住宅和分店的容量、造价、装修、租金与零售分红。`housing_units_per_floor()`、`housing_first_floor()`、`housing_level_limit()` 和 `housing_annex_limit()` 分别控制每层户数、起始楼层、最高等级与扩建上限。界面读取 `housing_view` 的 `first_floor` 和逐层房间数据。调低上限时保留已经购买的楼宇、等级和现有租约。

新增装修沿用 [装修目录](residence/02_interiors.erc) 的 `interior` 示例。已建店面卸载配置后保留公共空间并停止分红，重新加载同 ID 配置后恢复。

## 给界面开发者

- C# 后端装载 `EraGameContentSnapshot`，负责规则调用、状态校验、交易与存档。桥接层同步内容和语言，转发视图快照及玩家指令。
- 配置模型见 [EraUiConfigs](../../backend/EgoPro.Backend/Content/EraUiConfigs.cs)，覆盖顺序见 [EraGameContentRegistry](../../backend/EgoPro.Backend/Content/EraGameContentRegistry.cs)，调色板与回退逻辑见 [EgoProThemes](../../bridge/ui/components/EgoProThemes.cs)。
- [EgoGui 开发指南](../../egogui/README.md)列出了宿主与原生面板的绘制入口。GDScript 用 `BackendBridge.ui_text(key)` 读取纯文本，用 `BackendBridge.format_ui_text(key, arguments)` 传递命名参数。现有 EgoGui 窗口使用 `ViewText.Get`、`ViewText.Format`。新页面复用 [stage_skin.gd](../../frontend/rpg/stage_skin.gd) 与 [stage_panel.gd](../../frontend/rpg/stage_panel.gd)。
- 面板在收到 `locale_changed` 或 `project_hot_reloaded` 后重新取值。使用角色、商品和房间的稳定 ID 保存选择，避免根据翻译后的标题找回选中项。除输入、布局与演出状态外，角色位置、报价、好感和扣款结果均从后端读取。
