# 星辉城内容读取

[PackReader.Load](PackReader.cs) 接收区分大小写的包内相对路径和 UTF-8 源码。Godot 的资源读取、独立的卡片目录和档案写入各由对应项目处理。加载器按路径序号组装一份 [StoryPack](../contracts/StoryPack.cs)。同一类声明的 ID 必须唯一，重读时从完整的新输入构建，失败不会修改旧快照。

## 修改「潮汐来信」

- [开局配置](../../content/projects/starcity/data/pack.erc) 规定包 ID 和初始 DP，可用 `set_welcome("welcome_tushan")` 指定建档前的独立场景。省略它时直接进入登记。名称、界面提示和占位文本见 [data/text](../../content/projects/starcity/data/text/)。
- [跨场景台词](../../content/projects/starcity/scripts/text/)只允许 `@TEXT`。标题引子、登记问候、章节回顾和信件沿用原有 `StoryPack.Texts` 键。加载时只编译，不执行。键不能与其他文件或 `ui_text` 重复，住民 Mod 不能写入这个目录。
- 多个短键可以共用一个 `@TEXT`，在下方同级缩进写 `键: 正文`。见[大厅文案](../../content/projects/starcity/scripts/text/lobby.erk)。多行题词仍用 `@TEXT inscription` 后换行缩进。
- [三副预组](../../content/projects/starcity/data/decks/)和[两位宿敌](../../content/projects/starcity/data/rivals/)各占一个文件，数字前缀决定顺序。每副主卡 40 张，额外最多 15 张。封面必须在牌组内。卡号、同名与分区还需通过 [CardBook](../cards/CardBook.cs) 检查。
- [额外自由预组](../../content/projects/starcity/data/free_decks/)也使用 `deck` 声明。该目录可省略，卡组 ID 不能与故事初始重复。`StoryPack.Decks` 始终只含三套初始，`FreeDecks` 只含自由追加，`PlayDecks` 合并当前两者并保留故事初始在前。星辉城的三套追加预组均为 40 张主卡。自我共鸣构筑另有 1 张连接怪兽，另外两套无额外卡。详情见[独立对局](../../apps/headless/README.md)。
- [发牌规则](../../content/projects/starcity/scripts/deal.ers) 的 `rival_index(selected, seat)` 接收决斗者所选牌组序号和宿敌座次，两者皆从 0 开始。读取时实际运行六次，任何重复分配、非整数或越界值都会阻止载入。
- [活动声明](../../content/projects/starcity/data/activities/)用 `set_scene` 指向剧情事件，`set_dp_change` 为本次活动结算的增减值。保留至少一项正收益活动，避免新档没钱时只能结束当天。
- [回信](../../content/projects/starcity/data/replies/)为可选声明。每份 `reply` 用 `set_scene` 指向独立结局。玩家写下的末句放在该结局的 `@TEXT reply` 中，见[等候](../../content/projects/starcity/scripts/scenes/reply_wait.erk)。结局之间以及结局与开场、日常场景均不能复用事件 ID。序章的 `wait` 和 `sail` 在收齐三项活动的线索后出现，选择与进度由外层流程管理。
- [接船结局](../../content/projects/starcity/scripts/scenes/reply_sail.erk)用 `@TEXT reply: 搭船去接你` 定义末句。台词里的 `「{#reply}」` 在编译时引用它。不同结局可以各用一个 `reply`。改稿后重新载入内容，按钮和对白随同更新。`{name}` 等玩家占位符仍在打开对话时替换。
- [剧情](../../content/projects/starcity/scripts/scenes/)每个文件一个 `@EVENT`，`intro` 与 `arrival` 分别在选牌前后出现。台词前的说话人 ID 来自宿敌或住民声明。编译后独立保留显示名和稳定 ID，即使重名也可以正确匹配立绘。姓名用 `{name}`，选牌后可用 `{deck}`、`{hayate}` 和 `{shiori}` 指代各自的卡组名称。
- [决斗口上](../../content/projects/starcity/scripts/duel/)与直线剧情分开编译。角色 ERK 与对应宿敌或住民 ERC 的文件名相同，扩展名不同。可分别写 `@EVENT("draw")`、`@EVENT("activate")` 和 `@EVENT("chain")`，每种事件至多一次。每条对白是独立候选，单个事件须有本人 1 至 16 条短句，每句至多 48 字符。缺少的事件按种类回退到 [default.erk](../../content/projects/starcity/scripts/duel/default.erk) 的 `duelist`。没有通用台词时保持安静。
- 同一角色连续发言只写一次角色名和冒号，下面每行缩进一级。`ryugu_aone:` 使用默认表情 `normal`，见[青音口上](../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)。每句独立进入对应事件的句池。多人场景换人时退回上一层。决斗短句和工作台预览只取可见文字，不播放节奏标签。
- [龙宫初遇](../../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)用 `@CALL sisters` 调用后文的无钩子段落。`ryugu_aori,ryugu_aone,ryugu_aoya.smile: 欢迎！ [AS: 龙宫三姐妹]` 合说一行，只占一个剧情序号。每位参与者都要登记，工作台和大厅按全部 ID 匹配，单人立绘取第一位。决斗口上限本人发言，不能合说或使用 `AS`。
- 大厅和剧情中的「台词回看」只显示本场景已读完的台词。` [LOG: false]` 让提示语照常播放并从回看中略过。回看时暂停演出，返回后继续原句，不结算活动。
- ERK 纯对白可自然结束。剧情和决斗口上都以成功执行且取得有效台词为准，最后一句后无需写返回指令。需要提前结束时单写 `@RETURN`。`@RETURN false` 也会结束当前段落，游戏按已收集的台词生成快照。目前未接入配音和通用舞台命令。工作台用 `--resident ryugu_aone --preview` 检查句池。
- [开局场景](../../content/projects/starcity/scripts/scenes/intro.erk)演示了句中确认和定时等待。剧情与大厅的对白共用[播放器](../../apps/game/features/story/dialogue/playback.gd)。`[-]` 或 `[PAUSE]` 等待点击，`[WAIT 0.3]` 等 0.3 秒。正文末尾的 `[>]` 或行末参数 `[AUTO: true]` 只跳过默认句尾确认。例句 `等我[-]一下。[>]` 在「等我」之后停一次，全句只占一个剧情序号。自动续读的末段按每秒 30 字乘 `SPEED` 逐字显示，活动结算前仍需玩家确认。
- 迁移旧稿时先把原来的 `[-]` 换成 `[WAIT 0.25]`，再把原来的 `[>]` 换成 `[-]`。`@TEXT` 的界面文案保留字面内容。

这版宿主在加载时把直线剧情编译并执行为对白列表。实例的姓名和卡组由阅读界面打开时替换。动态分支和活动结算由外层流程管理。脚本没有系统库、文件系统或档案访问权限，各文件使用独立的虚拟机和执行配额。静态配置由 EraScript 编译器、生成的声明绑定与卡号数组读取器共同校验。

## 住民与内置 Mod

[涂山三姐妹](../../content/projects/starcity/data/residents/)属于本体。[龙宫三姐妹](../../content/mods/ryugu_sisters/)展示了如何发布可独立关闭的一组住民。每个 `data/residents/*.erc` 文件声明一人，下列五个字段均需填写。

```text
resident("lan")
    set_name("阿岚")
    set_portrait("guest_lan")
    set_family("旧港商会")
    set_role("引航员")
    set_scene("port_chat")
```

在 `scripts/scenes/port_chat.erk` 中提供问候与个人对话。

```erk
@TEXT greeting
    早班船到港了。

@EVENT("port_chat")
@KOJO port_chat
    lan.smile: 要搭船吗？
```

每位住民必须在自己的会话文件写 `@TEXT greeting`，有纪念卡时可加 `@TEXT inscription`，最多两行、总长不超过 100 个字符。省略题词时卡面沿用问候。场景键仅在本文件内有效，拼错或没有对应用途会在加载时失败。可在台词中写 `{#greeting}` 复用问候。静态声明不算一次演出，`@KOJO` 中仍需至少一句本人对白。

旧包请把 `set_greeting`、`set_inscription` 和回信的 `set_title` 分别迁移为上述 `greeting`、`inscription` 和 `reply` 段。直接换行写正文，不加引号。

- 住民与宿敌共用发言人 ID。住民数量不改变发牌座次。角色、立绘与住民会话 ID 以小写英文字母开头，后续可用小写英文字母、数字和下划线。保留 `player`、`self`、`name` 和 `deck`。
- 立绘放在 `art/scenes/guest_lan.png`。绑定扩展怪兽的住民可用 `set_full_portrait("guest_lan_full")` 指定同包全身图，需提供 `set_monster`。参见[制图规则](../../tools/nai/README.md)。会话放在 `scripts/scenes/port_chat.erk`，声明 `@EVENT("port_chat")`，至少让 `lan` 说一句话。允许其他人参与，每位住民须有独立会话。多人初遇可另写 `welcome_` 开头的事件，同名 PNG 可作背景。
- [ContentAddons](ContentAddons.cs) 读取 [mod.ers](../../content/mods/ryugu_sisters/mod.ers) 的四行字面量。目录名须匹配 `mod`，`set_enabled` 和 `set_bundle` 同为 `true` 时才合并。接纳 `data/residents/*.erc`、`scripts/scenes/*.erk` 和 `data/free_decks/*.erc`。`data/cards/<八位原创卡号>.erc` 按 Mod ID 分区，由 [CardBook](../cards/CardBook.cs) 检查重复卡号、搭档、模板和投入上限。纪念卡配置见 [KeepsakeCatalog](Dialogue/KeepsakeCatalog.cs)。合并前检查所有路径冲突，随后由 `PackReader` 统一校验声明、说话人及事件引用。
- [作者工作台](../../apps/workbench/README.md) 可用 `--resident ryugu_aori --preview` 检阅所有青璃发言的场景。

## 测试

在仓库根执行以下命令，检查随附剧情、换词换卡、规则更改、坏数据诊断和沙箱中止。

```powershell
dotnet test tests/EgoPro.Content.Tests/EgoPro.Content.Tests.csproj -m:1
```
