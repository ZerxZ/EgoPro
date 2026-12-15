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

另备 `art/scenes/harbour_lan.png`。立绘字段省略路径和扩展名。用游戏内可分发的原创或获授权 PNG。工作台只检查映射、文件头与尺寸，最终裁切和透明边缘应在目标画面核实。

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
- `ryugu_aori,ryugu_aone.smile: 欢迎！ [AS: 两姐妹]` 合说一次，两位都计入初遇名单和工作台检索。合说也能用缩进发言块。`@CALL` 可引用后文无钩子的 `@KOJO` 辅助段。`LOG: false` 只略过玩家回看。决斗短句只由本人发言，不用合说或 `AS`。
- [阅读器](../../../../modules/story/Reading.cs)在显示时替换 `{name}`、`{honorific}`、`{sibling}`。选牌后可用 `{deck}` 和宿敌 ID 对应的牌组占位符。档案建立前优先用姓名和称呼。工作台保留占位符原文。
- [场景编译](../../../../modules/content/Dialogue/SceneCompiler.cs)把事件编译为对白列表。宿主只登记角色和受限脚本环境。不要从剧本读取文件、调用系统命令、使用旧版舞台动作或假定可持久化分支。

[旧的内容接口](../../../../legacy/egopro/.agents/skills/egopro-mod/references/content.md)仅供历史对照。旧的 `chara`、`vn_scene`、`scripts/kojo`、主题与文本覆盖协议不属于当前住民包。
