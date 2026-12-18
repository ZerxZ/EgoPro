# 人物与对白

## 单人日常的最小结构

在独立 Mod 目录下配置[四行清单](../SKILL.md)，按下列示例提供一名住民。也可对照[龙宫青璃](../../../../content/mods/ryugu_sisters/data/residents/01_ryugu_aori.erc)和[她的会话](../../../../content/mods/ryugu_sisters/scripts/scenes/talk_ryugu_aori.erk)。

`data/residents/01_harbour_lan.erc`

```text
resident("harbour_lan")
    set_name("阿岚")
    set_portrait("harbour_lan")
    set_family("旧港商会")
    set_role("引航员")
    set_scene("talk_harbour_lan")
```

`scripts/scenes/talk_harbour_lan.erk`

```text
@TEXT greeting
    早班船到港了。

@EVENT("talk_harbour_lan")
@KOJO harbour_timetable
    harbour_lan.smile: {name}，你看，今天第一班船早到了三分钟。
    harbour_lan.normal: 船长说他第一次见有人拿秒表来接船。你是来找店主的吧？
```

另备 `art/scenes/harbour_lan.webp`。立绘字段省略路径和扩展名。用游戏内可分发的原创或获授权静态 WebP 或 PNG。工作台只检查映射、文件头与尺寸，最终裁切和透明边缘应在目标画面核实。

每种表情使用整张独立透明立绘，放在同包的 `art/actors/harbour_lan/default/smile.webp`。`@LOOK harbour_lan coat` 需要先登场并提供 `art/actors/harbour_lan/coat/normal.webp`。用 `@FACE harbour_lan smile` 时优先查找当前外观的 `smile.webp`，同一语言目录可用同名 PNG，缺少则使用同外观的普通表情。默认外观可继续回退到基础立绘。详见[内容约定](../../../../modules/content/README.md)。

把旧 `set_greeting` 的正文写进会话顶层的 `@TEXT greeting`。有纪念卡时可用 `@TEXT inscription` 写一至两行题词，含换行共不超过 100 个字符，省略时使用问候。见[青璃的会话](../../../../content/mods/ryugu_sisters/scripts/scenes/talk_ryugu_aori.erk)。同名键只在本文件内生效，Mod 不得添加全局 `scripts/text/` 文件。

只有一句问候时可写 `@TEXT greeting: 欢迎回来。`。角色若要原样重复这句问候，在同一文件的发言行写 `{#greeting}`。编译器只认当前文件的键。多行题词继续用缩进正文。

会话与决斗口上中的指令统一用大写。最后一句写完即可，提前结束用 `@RETURN`。会话可用 `[-]` 或 `[PAUSE]` 等玩家确认，`[WAIT 0.3]` 等待固定秒数。正文末尾写 `[>]` 只省略默认确认。活动结算仍需点击。参考[开局剧本](../../../../content/projects/starcity/scripts/scenes/intro.erk)。`@TEXT` 只写静态文案。游戏未安装上游的 `@SHOW`、`@CAPTION` 等舞台组件。


## 决斗口上

同一个事件内，写一次 `ryugu_aone:`，把每句台词放在下一层缩进。每行独立抽取，原有 `ryugu_aone.normal: 台词` 仍然可用。决斗只展示可见正文，不执行停顿和自动续读，直接写完整短句即可。

可给同包住民加 `scripts/duel/<住民 ERC 文件主名>.erk`。参照[青音的口上](../../../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)，用 draw、activate、chain 分别挂抽卡阶段、已确认发动、接续连锁。每句单独抽用，避免依赖上一句或宣告尚未结算的结果。角色事件缺省使用通用口上。不要在事件里读卡库、手牌、选项或 WindBot 聊天。

## 引用规则

- 六个字段全部必填，姓名可以重复，发言人 ID 全包唯一。角色 ID、立绘 ID、会话 ID 使用小写英文字母开头，后续仅小写英文字母、数字和下划线。保留 `self`、`player`、`name`、`deck`。跨目录路径、重复字段和同名覆盖都会导致加载失败。
- 每个 ERC 文件只有一条 `resident`。每个会话文件只有一个具名 `@EVENT`，由 `set_scene` 引用事件 ID。每位住民拥有独立日常，会话内要有该住民的有效台词。其他已登记角色可以参与。切换表情标签不代表游戏已支持替换纹理。
- 多人初遇可另写[同组迎接事件](../../../../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)。用 `welcome_` 开头的独立 ID，让每位参与者至少说一句。[大厅](../../../../modules/lobby/Reception.cs)按实际发言人集合匹配选择，避免多条事件使用相同集合。需要整组插画时提供 `art/scenes/<事件ID>.png`。开局建档前场景由本体 [story_pack](../../../../content/projects/starcity/data/pack.erc) 指定。
- `ryugu_aori,ryugu_aone.smile: 欢迎！ [AS: 两姐妹]` 合说一次，两位都计入初遇名单和工作台检索。合说也能用缩进发言块。`@CALL` 可引用后文无钩子的 `@KOJO` 辅助段。`LOG: false` 让本句从回看列表中隐藏，并阻止从后面的台词回退到本句或更早的位置。决斗短句只由本人发言，不用合说或 `AS`。
- [阅读器](../../../../modules/story/Reading.cs)在显示时替换 `{name}`、`{honorific}`、`{sibling}`。选牌后可用 `{deck}` 和宿敌 ID 对应的牌组占位符。档案建立前优先用姓名和称呼。工作台保留占位符原文。
- [场景编译](../../../../modules/content/Dialogue/SceneCompiler.cs)把事件编译为对白列表。宿主只登记角色和受限脚本环境。不要从剧本读取文件、调用系统命令、使用旧版舞台动作或假定可持久化分支。

随包主题仅支持[追加配色](../../../../modules/content/README.md#界面主题)。名称可本地化，ID、颜色不参与翻译。

[旧的内容接口](../../../../legacy/egopro/.agents/skills/egopro-mod/references/content.md)仅供历史对照。旧的 `chara`、`vn_scene`、`scripts/kojo`、主题与文本覆盖协议不属于当前住民包。

### 别名、参数与语音

用 `@ALIAS 青璃 = ryugu_aori` 在本文件简写角色发言。`@CALL sisters(level: "八")` 对应 `@KOJO sisters(level: string)`，正文写 `{level}`。避免遮蔽宿主的 `{honorific}`。剧情不要使用需要随机模块的 `@RANDOM`。

剧情和大厅可加 `[ID: welcome.chorus]`。也可用 `VOICE` 单独指定配音键。将获授权的 Ogg Vorbis 录音放在同包 `audio/voices/zh/welcome_ryugu/welcome.chorus.ogg`。自定义 Mod 需同步游戏白名单和资源复制规则。没有音频时保留纯文字。决斗口上不播放配音。

别名可以带默认表情，例如 `@ALIAS 青璃 = ryugu_aori.smile`。独立复用的演出段可写成无钩子的 `@FRAGMENT` 并用 `@CALL` 调用。同一会话允许在一句中间插入 `[-][@VOICE clip]`、`[@STOP_VOICE]` 或 `[@CLEAR]`。用 `[@STOP_VOICE & @CLEAR]` 在同一拍停止语音并清屏。语音查找限定在当前剧本所属的包。住民扩展不增加 `scripts/fragments/`，共用段落优先写在会话文件内。其他上游行内演出命令尚未在游戏剧情中接入。

同文件的 `@PRESET` 可组合宿主支持的行内演出指令。用 `@LET` 管理临时变量，`@SET` 只写局部值。可选语言图片位于本包 `art/locales/ja/scenes/` 和 `art/locales/ja/actors/`。保留通用基础图，不能替换其他包的角色和背景。

### 译文

在仓库根执行 `dotnet run --project apps/workbench -- --export-text ryugu_sisters`。自定义扩展时将 `ryugu_sisters` 换为自己的包 ID。把译文放在本包 `localization/ja.json`，按[龙宫示例](../../../../content/mods/ryugu_sisters/localization/ja.json)保留原文与键。每段保留原占位符，不能引用其他包的源码。用 `--locale ja-JP --scene welcome_ryugu --preview` 核对四句台词和合说署名。详见[语言资源](../../../../content/localization/README.md)。

住民的 `name`、`family`、`role` 和合说的 `line.<ID>.speaker` 可单独翻译。卡片键使用包内原始路径，例如 `data/cards/90001001.erc:card.c90001001.effects.3`，不加挂载前缀。使用 `--card 90001001 --locale ja --preview` 复核编号与文本。
