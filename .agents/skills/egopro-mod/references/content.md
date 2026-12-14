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
    set_greeting("早班船到港了。")
```

`scripts/scenes/talk_harbour_lan.erk`

```text
@EVENT("talk_harbour_lan")
@KOJO harbour_timetable
    harbour_lan.smile: {name}，你看，今天第一班船早到了三分钟。
    harbour_lan.normal: 船长说他第一次见有人拿秒表来接船。你是来找店主的吧？
    @RETURN true
```

另备 `art/scenes/harbour_lan.png`。立绘字段省略路径和扩展名。用游戏内可分发的原创或获授权 PNG。工作台只检查映射、文件头与尺寸，最终裁切和透明边缘应在目标画面核实。

## 引用规则

- 六个字段全部必填，姓名可以重复，发言人 ID 全包唯一。角色 ID、立绘 ID、会话 ID 使用小写英文字母开头，后续仅小写英文字母、数字和下划线。保留 `self`、`player`、`name`、`deck`。跨目录路径、重复字段和同名覆盖都会导致加载失败。
- 每个 ERC 文件只有一条 `resident`。每个会话文件只有一个具名 `@EVENT`，由 `set_scene` 引用事件 ID。每位住民拥有独立日常，会话内要有该住民的有效台词。其他已登记角色可以参与。切换表情标签不代表游戏已支持替换纹理。
- 多人初遇可另写[同组迎接事件](../../../../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)。用 `welcome_` 开头的独立 ID，让每位参与者至少说一句。[大厅](../../../../modules/lobby/Reception.cs)按实际发言人集合匹配选择，避免多条事件使用相同集合。需要整组插画时提供 `art/scenes/<事件ID>.png`。开局建档前场景由本体 [story_pack](../../../../content/projects/starcity/data/pack.erc) 指定。
- [阅读器](../../../../modules/story/Reading.cs)在显示时替换 `{name}`、`{honorific}`、`{sibling}`。选牌后可用 `{deck}` 和宿敌 ID 对应的牌组占位符。档案建立前优先用姓名和称呼。工作台保留占位符原文。
- [场景编译](../../../../modules/content/Dialogue/SceneCompiler.cs)把事件编译为对白列表。宿主只登记角色和受限脚本环境。不要从剧本读取文件、调用系统命令、使用旧版舞台动作或假定可持久化分支。

[旧的内容接口](../../../../legacy/egopro/.agents/skills/egopro-mod/references/content.md)仅供历史对照。旧的 `chara`、`vn_scene`、`scripts/kojo`、主题与文本覆盖协议不属于当前住民包。
