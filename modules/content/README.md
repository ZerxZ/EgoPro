# 星辉城内容读取

[PackReader.Load](PackReader.cs) 接收区分大小写的包内相对路径和 UTF-8 源码。Godot 的资源读取、独立的卡片目录和档案写入各由对应项目处理。加载器按路径序号组装一份 [StoryPack](../contracts/StoryPack.cs)。同一类声明的 ID 必须唯一，重读时从完整的新输入构建，失败不会修改旧快照。

## 修改「潮汐来信」

- [开局配置](../../content/projects/starcity/data/pack.erc) 规定包 ID 和初始 DP，可用 `set_welcome("welcome_tushan")` 指定建档前的独立场景。省略它时直接进入登记。名称、界面提示和占位文本见 [data/text](../../content/projects/starcity/data/text/)。
- [三副预组](../../content/projects/starcity/data/decks/)和[两位宿敌](../../content/projects/starcity/data/rivals/)各占一个文件，数字前缀决定顺序。每副主卡 40 张，额外最多 15 张。封面必须在牌组内。卡号、同名与分区还需通过 [CardBook](../cards/CardBook.cs) 检查。
- [额外自由预组](../../content/projects/starcity/data/free_decks/)也使用 `deck` 声明。该目录可省略，卡组 ID 不能与故事初始重复。`StoryPack.Decks` 始终只含三套初始，`FreeDecks` 只含自由追加，`PlayDecks` 合并当前两者并保留故事初始在前。星辉城的三套追加预组均为 40 张主卡。自我共鸣构筑另有 1 张连接怪兽，另外两套无额外卡。详情见[独立对局](../../apps/headless/README.md)。
- [发牌规则](../../content/projects/starcity/scripts/deal.ers) 的 `rival_index(selected, seat)` 接收决斗者所选牌组序号和宿敌座次，两者皆从 0 开始。读取时实际运行六次，任何重复分配、非整数或越界值都会阻止载入。
- [活动声明](../../content/projects/starcity/data/activities/)用 `set_scene` 指向剧情事件，`set_dp_change` 为本次活动结算的增减值。保留至少一项正收益活动，避免新档没钱时只能结束当天。
- [回信](../../content/projects/starcity/data/replies/)为可选声明。每份 `reply` 用 `set_title` 定义按钮文字，并用 `set_scene` 指向独立结局。结局之间以及结局与开场、日常场景均不能复用事件 ID。序章的 `wait` 和 `sail` 在收齐三项活动的线索后出现，选择与进度由外层流程管理。
- [剧情](../../content/projects/starcity/scripts/scenes/)每个文件一个 `@EVENT`，`intro` 与 `arrival` 分别在选牌前后出现。台词前的说话人 ID 来自宿敌或住民声明。编译后独立保留显示名和稳定 ID，即使重名也可以正确匹配立绘。姓名用 `{name}`，选牌后可用 `{deck}`、`{hayate}` 和 `{shiori}` 指代各自的卡组名称。

这版宿主在加载时把直线剧情编译并执行为对白列表。实例的姓名和卡组由阅读界面打开时替换。动态分支和活动结算由外层流程管理。脚本没有系统库、文件系统或档案访问权限，各文件使用独立的虚拟机和执行配额。静态配置由 EraScript 编译器、生成的声明绑定与卡号数组读取器共同校验。

## 住民与内置 Mod

[涂山三姐妹](../../content/projects/starcity/data/residents/)属于本体。[龙宫三姐妹](../../content/mods/ryugu_sisters/)展示了如何发布可独立关闭的一组住民。每个 `data/residents/*.erc` 文件声明一人，六项字段均需填写。

```text
resident("lan")
    set_name("阿岚")
    set_portrait("guest_lan")
    set_family("旧港商会")
    set_role("引航员")
    set_scene("port_chat")
    set_greeting("早班船到港了。")
```

- 住民与宿敌共用发言人 ID。住民数量不改变发牌座次。角色、立绘与住民会话 ID 以小写英文字母开头，后续可用小写英文字母、数字和下划线。保留 `player`、`self`、`name` 和 `deck`。
- 立绘放在 `art/scenes/guest_lan.png`。绑定扩展怪兽的住民可用 `set_full_portrait("guest_lan_full")` 指定同包全身图，需提供 `set_monster`。参见[制图规则](../../tools/nai/README.md)。会话放在 `scripts/scenes/port_chat.erk`，声明 `@EVENT("port_chat")`，至少让 `lan` 说一句话。允许其他人参与，每位住民须有独立会话。多人初遇可另写 `welcome_` 开头的事件，同名 PNG 可作背景。
- [ContentAddons](ContentAddons.cs) 读取 [mod.ers](../../content/mods/ryugu_sisters/mod.ers) 的四行字面量。目录名须匹配 `mod`，`set_enabled` 和 `set_bundle` 同为 `true` 时才合并。接纳 `data/residents/*.erc`、`scripts/scenes/*.erk` 和 `data/free_decks/*.erc`。`data/cards/<八位原创卡号>.erc` 按 Mod ID 分区，由 [CardBook](../cards/CardBook.cs) 检查重复卡号、搭档、模板和投入上限。纪念卡配置见 [KeepsakeCatalog](Dialogue/KeepsakeCatalog.cs)。合并前检查所有路径冲突，随后由 `PackReader` 统一校验声明、说话人及事件引用。
- [作者工作台](../../apps/workbench/README.md) 可用 `--resident ryugu_aori --preview` 检阅所有青璃发言的场景。

## 测试

在仓库根执行以下命令，检查随附剧情、换词换卡、规则更改、坏数据诊断和沙箱中止。

```powershell
dotnet test tests/EgoPro.Content.Tests/EgoPro.Content.Tests.csproj -m:1
```
