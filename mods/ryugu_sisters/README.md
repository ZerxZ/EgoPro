# 龙宫三姐妹

[清单](mod.json)的 `id` 为 `ryugu_sisters`，`load_order` 为 110，默认启用，随 Godot 内置 Mod 导出。工坊记录的本地启停和顺序优先。在隔离故事档进入 `city_hall`，可从地图确认三人的当前位置，在剧场选择互动对象。

## 角色与立绘

三姐妹是生活在星辉城的太古苍穹银龙。她们会为牌组与邀约争执，也习惯照顾彼此。龙威和「绝对神抽」属于剧情设定。实际对战读取各自 `set_deck` 指向的[项目预组](../../data/cards/20_starter/decks/)，`set_deck_name` 用于显示。

| 档案 | 人设与视觉特征 | 对战使用的预组 | 立绘入口 |
| --- | --- | --- | --- |
| [龙宫青璃](data/characters/01_ryugu_aori.erc) · Ryūgū Aori | 商社负责人，低盘发、银丝眼镜与左眼下泪痣。习惯把卡手称为「战略性留白」 | `builtin:vanguard_leon` | [ryugu_aori](portraits/ryugu_aori/) |
| [龙宫青音](data/characters/02_ryugu_aone.erc) · Ryūgū Aone | 学院优等生，波浪卷发、右颊美人痣。待客温柔，总想让客人多留一杯茶 | `builtin:ego_resonance` | [ryugu_aone](portraits/ryugu_aone/) |
| [龙宫青夜](data/characters/03_ryugu_aoya.erc) · Ryūgū Aoya | 图书馆常客兼虚拟主播，嘴角美人痣。日常长直发，直播时换成高马尾 | `builtin:starlight_aria` | [ryugu_aoya](portraits/ryugu_aoya/) |

每人 7 张换装立绘，另有 1 张合照和 4 张宽屏事件插画。服装标签、制作参数与历史提示词见[美术档案](ART_PROMPTS.md)。

## 对决斗者的称呼

[称呼规则](../../backend/EgoPro.Backend/EraGender.cs)通过[脚本注册器](../../backend/EgoPro.Backend/Scripting/EraScriptCatalogRegistrar.cs)向世界与剧场注入以下变量。台词还可在 `@IF` 中读取 `player_gender`。

| 玩家性别 (`player_gender`) | `{player_honorific}`（礼貌敬称） | `{player_close_title}`（熟络称呼） | `{player_sibling_title}`（幺妹简称） | `{player_duelist_sibling}`（幺妹爱称） | `{player_tease_title}`（青夜毒舌调侃） | `{player_pronoun}` |
| --- | --- | --- | --- | --- | --- | --- |
| `male`（男性） | 决斗者先生 | 决斗者君 | 哥哥 | 决斗者哥哥 | 杂鱼哥哥 | 他 |
| `female`（女性） | 决斗者小姐 | 决斗者桑 | 姐姐 | 决斗者姐姐 | 杂鱼姐姐 | 她 |
| `futanari`（扶她） | 决斗者小姐 | 决斗者君 | 姐姐 | 决斗者姐姐 | 杂鱼姐姐 | 她 |
| `genderless`（无性别） | 决斗者阁下 | 决斗者 | 前辈 | 决斗者前辈 | 杂鱼前辈 | Ta |

## 互动与分支

三位角色的 `set_kojo` 指向[同一份脚本](scripts/kojo/ryugu_sisters.erk)。默认新档中青璃、青音、青夜的好感分别为 110、100、105。脚本的四段台词按低于 120、120–359、360–539、至少 540 分组。

| 入口 | 条件和行为 |
| --- | --- |
| `world_talk_<角色 ID>` | `talk_stage` 为偶数时播放日常，为奇数时调用 `Story.show_cg` 展示个人插画 |
| `vn_theater_<角色 ID>` | 个人插画分支增加 30 好感，构筑话题增加 18，也可进入两条多人分支或离开 |
| `vn_theater_ryugu_trinity` | 合集事件。默认项目的[站位表](../../data/story/dialogue.erc)从左至右安排青音、青璃、青夜 |
| `kojo_ryugu_sweet_rivalry` | 选择一人时该角色增加 22 好感，另两人各加 12。选择共同赴约时各加 18 |
| `kojo_ryugu_trinity_route` | 三人好感都达到 360 才能选择。展示合影，每人增加 25 好感 |

## 图鉴与维护

[家庭图鉴](data/cg/01_family.erc)默认收录 `cg_ryugu_family_hall` 与 `cg_ryugu_family_portrait`。个人图鉴由脚本展示解锁，分别见[青璃](data/cg/02_ryugu_aori.erc)、[青音](data/cg/03_ryugu_aone.erc)、[青夜](data/cg/04_ryugu_aoya.erc)。

1. 新立绘放入 `portraits/<角色 ID>/<标签>.png`。保持文件名稳定，以便存档继续匹配。仅替换图片不会触发脚本监听，请手动重载、重开面板并检查预览。
2. 新插画放在 `cg/` 下，在 `data/cg/` 声明独立 ID。`set_image` 使用 Mod 内的相对路径，`set_mod_id` 对应清单 ID。使用 `Story.show_cg` 时传入图鉴 ID。
3. 改名时检查角色配置里的 `mods/ryugu_sisters/scripts/kojo/ryugu_sisters.erk` 路径和站位表。在升级前先读完当前对话并另存，避免旧检查点找不到来源。参见[剧场指南](../../docs/STORY_RUNTIME.md)和[翻译指南](../../localization/README_LOCALIZATION.md)。

[回归用例](../../backend/EgoPro.Backend.Tests/CgSystemAndRyuguModTests.cs)涵盖清单与图片、四档好感、四种称呼、多人分支锁定、图鉴收藏和旧档迁移。
