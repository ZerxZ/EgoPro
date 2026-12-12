# 界面与主题 Mod

在外部项目的 `mods/<id>/data/ui/` 下创建 UTF-8 的 `.erc` 文件。启用该 Mod，修改文件后等待自动重载，或点工坊的「热载」。相同 ID 合并，后加载的 Mod 覆盖同名字段。新主题会加入主题列表，修改正在使用的主题时无需切走再切回。

## 在游戏中选色

打开「设置 → 常规与画面 → 界面配色」。选色会同时更新大厅、建档、剧场、行动总览、地图、卡组、决斗 HUD 和工坊。已选主题按 ID 保存，找不到时回退到默认的浅空蓝。

| 外观 | 主题与 ID |
| --- | --- |
| 浅色 | 浅空蓝 `skyline`（默认）、晴空蓝 `azure`（原白底）、海盐青 `lagoon`、鸢尾蓝 `iris` |
| 深色 | 深夜蓝 `midnight`、暮影紫 `dusk`、松夜青 `pine` |

浅空蓝以 `#ADD8E6` 为主色，背景用 `#B8D0E1`，卡片用 `#9FBFDC`，主按钮用 `#69A5D3` 搭配深色文字。已有四套基础配色的外部项目可将 `themes_palette.erc` 放在原 `themes.erc` 旁边，热载后即可选用。原先选用 `skyline` 的玩家会看到新版浅空蓝，喜欢原白底时可切换到晴空蓝。

## 从现有主题派生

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

基类需要先加载。颜色按键继承，支持 `#RRGGBB` 和 `#RRGGBBAA`。如果只想改当前预设，直接使用原主题 ID 并省略 `extends`。通用颜色键见同目录的 `themes.erc`。建议先改共享颜色。主按钮使用 `Accent` 搭配 `TextOnAccent`，面板正文用 `TextPrimary`、`TextMuted`，导航选中底色用 `AccentSelectedTint`。主面板和按钮使用 `BgModalTop`、`BgModalBot`、`BgSubmenuRow`、`BgBlackBtn`。保留文字和背景至少 4.5:1 的对比度。

`LobbySky` 负责青色装饰，`LobbyNavy` 负责深蓝标题和字幕底色，`Highlight` 负责黄色提示，`LobbyShade` 负责阴影。可选的 `LobbyInk`、`LobbyOcean`、`LobbyGlass`、`LobbyHoverIce` 分别回退到 `TextPrimary`、`Accent`、`PanelGlass`、`PanelGlassHover`。这些字段供首页、剧场及原生面板共用。

深色配色可以继承 `midnight`、`dusk` 或 `pine` 并显式声明 `set_is_light(false)`。使用 `CyanBright` 标注价格和选中项。主按钮的渐变两端 `Accent` 和 `AccentDark` 都要能衬托 `TextOnAccent`。如果 `AccentBright` 与按钮文字对比度不足，界面会自动从 `Accent` 派生悬停色。切换配色时，剧情分支保留当前同台角色，通知会避开选项。

## 调整剧场与首页

```text
ui_entry("stage_actions")
    set_label("今日行动")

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

- 剧场快捷栏见 `stage.erc`。底部从左依次是「探索、人物、地图」。`player_sheet` 和 `transit` 分别直接打开人物和地图，其他入口的 `action` 匹配 `data/actions/commands.erc` 中已经注册的 `action_key`，图标、颜色、启用状态和指令编号取自后端快照。未注册的入口跳过。宽度不足时，后面的操作仍可在行动总览中找到。
- 首页轮播、引导和立绘键见 `lobby.erc`。轮播 `kind` 为 `banner`，可用动作有 `world`、`duo`、`solo`、`deck`、`credits`。图片键使用启动器已注册的图像。
- 改动作名称与图标用 `.erc`。改行为和数值用 `.ers`。按钮只传递选择，C# 根据最新快照验证，GDScript 处理布局、分页和切场。现有 EgoGui 画布及部分窗口仍由 C# 绘制。

## 行动总览与多人互动

点剧场右下角的「行动总览」或按 A。宽屏在左侧选择分类，竖屏和窄屏在顶部选择。Q / E 或手柄肩键切换分类，Page Up / Page Down 或底部箭头翻页。数字键 1–9 选择本页的前九项。带锁的行动会保留条件提示。Esc 或点击面板外部退出。

同室多人时默认同台，每次显示最多三位。按住立绘横拖会实时跟手，短促轻扫可以连续翻过几位。也可以点两侧箭头、按方向键或手柄肩键。点角色可单独互动，点「一起聊」可直接和当前展示的角色聊天。点「单人显示」后，可通过「多人同台」返回。

在同室角色栏点「多人互动」或按 G，勾选至少两人后确认。可以全选或点「调整成员」重选。选好后仍能滑动浏览其他同室角色。多人畅谈和赠礼只处理勾选名单，滑动不会替换它。剧情演出可同时展示四位，更多人参与时会跟随发言人切换。脚本事件可以使用自己的出场名单。

`scripts/world_gameplay.ers` 中的 `on_action_group_chat` 和 `on_action_group_gift` 使用下列宿主接口。

| 函数 | 含义 |
| --- | --- |
| `Chara.get_interaction_count()` | 当前实际在场的参与人数 |
| `Chara.get_interaction_id_at(i)` | 按选择顺序读取 ID，从 0 开始，越界为空字符串 |
| `Chara.get_interaction_names()` | 参与者短名摘要 |

旧脚本的 `Chara.get_room_npc_*` 仍查询整个房间。需要支持部分成员时，请改用以上接口。自定义礼物单价使用 `calc_gift_cost()`，界面预览和结算共用此值。

## 操作与回归

M 和 P 都打开探索地图。对话中空格或回车补全当前台词，再次按下继续。手柄方向键切换分支，确认键选择。决斗中 P 打开阶段选择。

编译 `EgoPro.csproj` 后，执行 `./tools/test_ui.ps1 -Godot <Godot 控制台程序路径>`。需要检查图形渲染时追加 `-Rendered`。两种模式都创建一次性外部项目，避免触碰游戏进度。触摸模拟测试覆盖输入焦点、多人选择、对话和地图，Android 系统键盘仍需在设备上核对。

## 建筑背景与寻人

探索地图默认显示以住家为中心的建设路线。选择相邻空地，再选一张建筑卡并确认建设。空地不会把路线继续向外延伸，旧存档的孤立建筑可移动或回收。选择「附近」或「当前」可查看玩家所在建筑。「街区」和「世界」用于远距离出行。

建筑卡片上显示头像，空间不足时以「+人数」汇总。点建筑看全员，点「找人」按角色查看所在建筑，再确认前往并聚焦。真实在场名单来自世界快照。住家建设中的「建筑访客」来自地块吸引名单，可以交谈、委托、联合值班或组队。

在外部项目 `backgrounds/` 放入以房间 ID 或建筑 ID 命名的 PNG、JPG、JPEG 或 WebP，可直接为单个地点配图。也可以通过 `mods/<id>/data/ui/map.erc` 让多个地点共用一张图。以下示例把工坊指向 `backgrounds/my_workshop.webp`。

```text
ui_entry("map_city_atelier")
    set_kind("map_art")
    set_art("my_workshop")
```

同名房间图片优先，其次按映射键加载图片。没有单独指定时，已揭示房间复用街区图片，建设地块按建筑类型匹配。默认示例见 [map.erc](map.erc)。缺头像时节点显示姓名首字。

## 卡店的库存与委托

- 「采购回收」可以整件购入卡包和卡组，也能收购每日限量单卡。「商品库存」支持市价上架、拆封或选择收礼人。已付款的密封库存拆开时不会再次扣款。批量开包是单独的即买即拆操作。
- 「营业柜台」可以调价、下架、手动接单、议价或决斗。成交后相关卡牌或卡组的热度上升，影响报价和之后进店的顾客构筑。跨日更新供货与热度，反复开关店不会刷新回收报价。
- 「店员伙伴」先安排驻店，再委托代售并开门营业。游戏时间推进时店员也会接单。基础报价、赠礼好感和代售阈值分别由 `scripts/shop_rules.ers` 中的 `calc_shop_quote`、`calc_trade_gift`、`shop_staff_minimum_percent` 控制，代售阈值默认是市价的 85%。
- 赠礼从库存扣除一件，记录到收礼人名下。更换 NPC 的决斗卡组需在「店员伙伴」另行确认，可使用卡组编辑器保存的本地构筑。保留对应的本地卡组文件供后续决斗读取。

## 首页换人和游戏内换立绘

- 首页点「换人」，按姓名或 ID 搜索。勾选顺序就是从左到右的展示顺序。再次点选可取消，点「重新选择」后只选一位即可单人展示。确认后保存在当前项目的启动器设置中，最多三位。
- 游戏中点角色卡片的「换立绘」，或从角色图鉴打开选择窗口。选缩略图预览，确认后修改当前存档的角色立绘。筛选、预览和返回都不会修改存档。只有一套图时，剧场卡片省略换图按钮。
- 项目可将图片放在 `portraits/<角色 ID>/`，启用的 Mod 使用 `mods/<模组 ID>/portraits/<角色 ID>/`。支持 PNG、JPEG 和 WebP。文件名用作标签，例如 `默认.png`、`私服.webp`。首页以日常立绘作为候选，名称来自同 ID 的角色档案或首页配置，缺少名称时显示 ID。项目根目录的同名角色文件夹优先于 Mod。立绘文件夹提供图片，加入世界的 NPC 仍需角色档案。
- 在 `ui_entry` 中用 `set_kind("portrait")` 和 `set_art("npc:角色ID")` 指定首页优先展示的角色。移除 Mod 后无法解析的选项会跳过。

## 公寓与一楼公共区

地图 → 公寓。初始卡店位于一楼，自住的 201 室位于楼上，202 至 209 可安排入住。每层八间可分配住房，默认升级到 32、96、224、512 户。空房不生成 NPC。一个角色只有一个住址，迁居自动腾出原房，值班或同行时保留当前行程。人物的实际位置会反映在附近地图上。

在「装修」预览并确认方案。同一栋楼已购买的方案可免费切换。「扩建」可新增公寓或共享卡店库存的分店。「公共区」提供餐厅、咖啡厅、游戏厅、超市和漫展。每个公共店面 ID 可建一次，所有新增楼宇和公共店面合计最多 20 个。建成后可以从附近地图进店。每日结算包含租金、零售分红和公共店面收益。公共区客流取决于入住人数及现场访客。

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

`action` 使用 `rest`、`arena`、`shop` 或 `plaza` 作为地点类型。沿用现有公共区的出行、人物和结算逻辑。新店默认需 600 DP。编辑或覆盖 [shop_rules.ers](../../scripts/shop_rules.ers) 的 `public_venue_value(id, operation, level, visitors)` 可定制 `build` 造价及 `daily` 净收入。住宅与分店使用 `property_value(kind, level, count)`。新增装修沿用 [residence.erc](residence.erc) 的 `interior` 示例。已建店面卸载配置后保留公共空间，停止分红，重新加载同 ID 配置后恢复。
