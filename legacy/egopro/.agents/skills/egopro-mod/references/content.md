# 按目标查入口

以下路径从 EgoPro 源码根目录查找。先读对应的一个现有样例，再对照 `backend/EgoPro.Backend/Content/` 的配置类型和 `EraGameContentRegistry.CreateContentCatalog`。EraScript 编译器认识某个关键字，不代表该玩法会调用它。

## 角色与口上

从 [知羽档案](../assets/signal_post/data/characters/signal_post_yu.erc)、[场景](../assets/signal_post/data/story/signal_post.erc) 和[剧本](../assets/signal_post/scripts/kojo/signal_post.erk) 追踪同一角色。

- 一人一份 `data/characters/<角色ID>.erc`。发言标识符要符合 `[A-Za-z_][A-Za-z0-9_]*`，避开 `player`、`self`、`target`。前两者都表示独立决斗者，最后一个由当前交互目标决定。性别键为 `male`、`female`、`futanari`、`genderless`。自定义显示名不会改变 ID。
- 配对 `set_home_city`、`set_home_district`、`set_home_room`，必要时指定 `set_spawn_room`。核对项目地图中的真实 ID。无效房间可能回退到城市入口或项目出生点，老档通常保留当前地点。纯说话人用 `set_script_only(true)`，不会进入房间名单。卡灵需另查 `set_is_spirit`、`set_card_code` 和解锁条件。依据见 `World/EraRpgWorldService.Cast.cs`。
- 验证专属剧场时，在同室角色中单选目标 NPC，确认当前焦点是该角色，再从剧场入口触发 `vn_theater`。默认项目可从行动总览选择「分支对话」（`cmd_vn_theater`，605）。宿主用当前 `FocusedTarget` 查找 `vn_scene("npc.<角色ID>")`。例如选中知羽后，应进入 `signal_post_letter` 并看到寄信和留信两个选项。
- 把 `set_script` 写成 `mods/<文件夹名>/scripts/kojo/<文件>.erk`，使用正斜杠和项目相对路径。即使宿主更改了物理 `mods_dir`，这里仍用逻辑前缀 `mods/`。令 `set_entry` 对应 `@EVENT`，`set_cast` 用逗号分隔已声明的角色 ID。单配站位也会抢占 NPC 路由。没有专属路由时可用角色 `set_kojo` 和 `vn_theater_<id>` 或 `world_talk_<id>`。具体回退见 `DuelBackendService.Dialogue.cs`。
- 普通日常交谈和赠礼走世界口上，参考 `scripts/kojo/world_generic.erk`。写个人事件 `world_talk_<id>`、`world_gift_<id>` 后，分别执行对应行动验证。日常交谈成功不能证明专属剧场可达。立绘放 Mod 内的 `portraits/<角色ID>/<标签>.png`，已存档的标签保持兼容。

## 分支、开局与决斗

- `@CHOICE "id" 文案` 使用稳定且不重复的 ID。`[WHEN: 条件]` 为假时隐藏，`[LOCK: 条件, REASON: "原因"]` 为真时锁定。保留可选出口，分支执行完用 `@RETURN true` 表示已处理。首次奖励应由 `World.has_flag` 和 `World.set_flag` 防重复领取，标记和发奖之间避免台词或选择挂起。
- `@DO stage_cast("场景ID")` 仅变更出场阵容。约战用 `@DO Story.trigger_duel("signal_post_yu", "", "friendly")`，第二个参数留空使用角色偏好卡组。只在已解锁、同室的有效目标分支调用，剧情正常结束才进入筹备。
- 重写开局参考 `mods/harbor_opening/`。用 `vn_scene("story.opening")` 同时提供脚本和入口。新故事在 `pending_intro` 调用 `World.complete_duelist_registration()`，签约后自动存档进入 `crisis_active`。接着用 `World.adopt_crisis_starter_deck("")` 保留建档卡组，或传真实预组 ID，空返回值表示失败。保留重选路径。用新档和签约后续档分别验证，避免重复发牌。

## 预组和原创卡

在 `data/cards/` 下按卡组拆分。参考 `data/cards/20_starter/decks/02_starlight_aria.erc` 的完整构筑。新建 `deck("builtin:signal_post_mail")` 时，给出 `set_title`、`set_main([...])`、按需的 `set_extra`、`set_side`，数组存整数卡号，重复卡按张数重复列出。角色 `set_deck` 必须引用相同的预组 ID。自行核对卡号存在、卡位、张数和目标禁限表。误填 ID 时看似能开局也可能是宿主使用了回退卡组，验收需核对实际构筑。

原创卡参考 `data/cards/20_starter/` 下的 `card("c数字")` 和 `set_id(数字)`。怪兽默认 `genderless`。涉及原生决斗效果时读 `OriginalStarlightPack.CreateScriptProvider` 和当前选用核心的接口。效果文件在 Mod 的 `data/cards/scripts/c数字.lua`，由原生决斗核心执行。若新建的是世界交互或决斗口上，使用宿主 `.ers` 和 `.erk`。不要修改现有 CDB。登记预组不会自动新增开局选项，还需接入对应的剧本或界面入口。

## 主题与行动

在 `data/ui/` 为本包派生独立主题。先检查父主题已加载，颜色键以目标项目 `data/ui/themes/` 为准。

```text
ui_theme("signal_post_ink")
    extends("skyline")
    set_name("邮墨青")
    set_order(88)
    set_colors({
        "Accent": "#276270",
        "TextOnAccent": "#FFFFFF"
    })
```

进入设置选色并检查主按钮、焦点、禁用和正文。替换单个导航标签可在同 ID 的 `ui_entry` 只写 `set_label`。新增行动先核对 `data/actions/commands/07_story.erc` 的 `command` 和 `scripts/story/commands.ers` 同名 `export function`，选未使用的指令号，保持参数顺序。伙伴活动另看 `mods/era_training/` 的 `partner_activity` 与 `.activity.ers`。预览、报价和可用性检查可能多次运行，在实际提交时才发奖或扣款。

## 本地化

具名原文用 `data/text/<模块>/*.erc` 的 `ui_text` 与 `set_text`。剧场台词使用模板所示的 `${Story.text("signal_post.question")}`。语言文件放在 `localization/<locale>/`，如[英文示例](../assets/signal_post/localization/en-US/letter.json)。只翻译值，保留原文 `{player}` 等具名占位符和大小写。

| 用途 | 键 |
| --- | --- |
| 剧场选项 | `vn.<实际事件ID>.choice.<选项ID>`，锁定原因再加 `.reason` |
| 角色 | `chara.<角色ID>.name`、`.short_name`、`.title`，简介用 `chara.<角色ID>.bio` |
| 配色和入口 | `ui.theme.<主题ID>.name`、`ui.entry.<入口ID>.label` |

文本目录工具不会自动收齐动态选项键和直写的剧本台词。切换语言重新打开同一分支，核对译文、缺译回退和实际提交 ID。加载器还接受 ParaTranz JSON、PO、CSV、TSV 以及外置 ZIP，详见 `localization/README_LOCALIZATION.md`。
