# 开局宿敌与 NAI V5 立绘

## 三副牌，三位决斗者

[默认序章](../scripts/kojo/tushan_onboarding.erk)有两种起步方式。选择「签约，选择一套新卡组」可从[三套预组](../data/cards/10_triad/decks/)中选一套，再决定和谁切磋。选择「快速启程」会沿用建档卡组，成功时直接结束序章。两条路线都由后端在确认卡组时分配宿敌，重访不会覆盖之后编辑的卡组。

| 决斗者选牌 | 林飒 | 白栞 |
| --- | --- | --- |
| 星钢机神 | 星咏契约 | 宙隙时龙 |
| 星咏契约 | 宙隙时龙 | 星钢机神 |
| 宙隙时龙 | 星钢机神 | 星咏契约 |

沿用这三套预组时按来源 ID 轮选。沿用其他预组或自建卡组时，两人分别使用星钢机神、星咏契约。两人会在星辉决斗大厅停留 240 个游戏分钟。后续可以通过地图找人，选中一人，从「行动总览」进入「分支对话」，选择切磋、赴约或离开。

两人新档好感均为 25。角色表的 `set_favor(5)` 在入场时按五倍换算。好感达到 30 可以赴约，完成各自的约会选项后一次性增加 12 点。达到 42 后表白分支可选，已留下约会信物才会出现确认选项，否则会收到赴约提示。可以选择交往，也可以继续做对手。选「改天」不会锁死后续剧情。

| 角色 | 首次约会 | 持久化标记 |
| --- | --- | --- |
| [林飒](../data/characters/25_rivals/rival_hayate.erc)，23 岁 | 河堤夜跑，留最后一段给散步 | `rival_hayate.run` 与 `rival_hayate.dating` |
| [白栞](../data/characters/25_rivals/rival_shiori.erc)，24 岁 | 棋谱馆值班，留下书签 | `rival_shiori.book` 与 `rival_shiori.dating` |

- [轮选规则](../scripts/story/rivals.ers) 定义两席角色、集合地点、停留时间与卡组。缺任一席、地点或所需预组时保留角色原配置。
- [剧场入口](../data/story/rivals.erc) 管理双人站位和个人事件。[序章](../scripts/kojo/tushan_onboarding.erk) 通过 `@DO stage_cast("starter_rivals")` 借用站位，不切换事件。个人选项分别在[林飒脚本](../scripts/kojo/rivals/hayate.erk)与[白栞脚本](../scripts/kojo/rivals/shiori.erk)。
- `<角色 ID>.result` 为决斗者视角的 `win`、`lose` 或 `draw`，`<角色 ID>.matches` 为累计交手场次。未交手时为空。试手、观战、取消和以队友身份参赛均不计入两人的对手战绩。

## 修改与回归

- 在 `world_intro_rival` 调整人物和房间，在 `world_intro_rival_deck` 根据来源 ID 返回有效的预组 ID。新增或替换角色后同步修改 `starter_rivals` 站位及开局约战脚本。单改选牌函数不会改写剧本中的发言人与约战对象。
- [轮选和战绩测试](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.cs)涵盖三套预组、快速启程、Mod 覆盖、无效配置和重读。[个人路线测试](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.Relationships.cs)检查好感、信物与奖励只发一次。

## NAI V5 生成记录

以下是两张立绘的历史制作参数。共同画风见[龙宫三姐妹美术档案](../mods/ryugu_sisters/ART_PROMPTS.md)。运行时直接读取角色 ID 对应的 PNG，无需图像生成服务。

模型 `nai-diffusion-5-full`，832 × 1216，单张，28 步，CFG 7，采样器 `k_euler_ancestral`，`straight_alpha=true`。每张使用一个居中的角色提示框 `(0.5, 0.5)`。以下保留发送的字段，重绘时分别填入主提示词、通用负面词、角色正向和角色负向。模型或客户端默认值改变可能影响结果。

### 两人共用的负面词

    nsfw, lowres, artistic error, film grain, scan artifacts, worst quality, bad quality, jpeg artifacts, chromatic aberration, dithering, halftone, screentone, multiple views, logo, watermarks, negative space, blank page, bad anatomy, bad hands, text, error, missing fingers, extra digit, fewer digits, head out of frame, cropped head, signature, watermark, username, blurry, drop shadow, complex background, background scenery, border, frame, 3d, realistic, multiple girls, 2girls, chibi, school uniform, child, cleavage, bare midriff

### 林飒

[游戏中的透明 PNG](../assets/portraits/npc/rival_hayate/默认.png) · Seed `264791237`

**主提示词**

    1girl, solo, cowboy shot, looking at viewer, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, 0.62::artist:mika pikazo ::, visual novel sprite, anime coloring, cel shading, sharp lineart, crisp shadows, luminous eyes, clean silhouette, centered, simple background, transparent background, has alpha, year 2025, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text

**角色正向**

    1girl, solo, 23 year old adult woman, athletic, confident open-mouthed smile, amber eyes, long copper orange hair, high ponytail, dark navy hair ribbon, side bangs, dynamic hair, orange and navy sporty bomber jacket, diagonal white racing stripes, open jacket, black high neck shirt, black high waist shorts, opaque black tights, small orange deck holder at waist, one hand on hip, holding one single orange playing card up near shoulder in other hand, three-quarter view, facing right, ready to compete

**角色负向**

    glasses, hat, notebook, blue hair, blue eyes, twin tails

### 白栞

[游戏中的透明 PNG](../assets/portraits/npc/rival_shiori/默认.png) · Seed `264791238`

**主提示词**

    1girl, solo, cowboy shot, looking at viewer, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, 0.62::artist:fuzichoco ::, visual novel sprite, anime coloring, cel shading, sharp lineart, crisp shadows, luminous eyes, clean silhouette, centered, simple background, transparent background, has alpha, year 2025, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text

**角色正向**

    1girl, solo, 24 year old adult woman, clever gentle closed mouth smile, elegant, teal eyes, thin silver oval glasses, very long straight navy blue hair, teal inner hair, side swept bangs, two silver hairclips, silver bookmark, deep teal capelet with silver piping, long navy coat, modest ivory high collar blouse, narrow dark ribbon tie, high waist long pleated dark blue skirt, hugging a closed dark blue notebook to chest, three-quarter view, facing left, quietly confident strategist

**角色负向**

    orange hair, ponytail, hat, jacket over shoulder, open book, playing cards
