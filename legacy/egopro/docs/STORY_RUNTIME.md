# EraScript 剧场、选项与读档

剧场从当前项目及已启用 Mod 的脚本目录读取内容。EraScript 定义事件、台词、分支和奖励条件。C# 负责编译与沙箱执行、校验选项、修改世界和保存进度。桥接把对话、选项和演出事件交给视图，玩家输入只提交推进意图或选项 ID。

## 替换开局和月度事件

[场景路由](../backend/EgoPro.Backend/World/EraRpgWorldService.Onboarding.cs)先找已合并的 `vn_scene`，缺少整个入口时才使用 [opening.ers](../scripts/story/opening.ers) 的 `world_intro_value`。默认场景和站位见 [opening.erc](../data/story/opening.erc)。

| 用途 | Mod 可提供的场景 ID | 默认事件 ID |
| --- | --- | --- |
| 故事登记与选牌 | `story.opening` | `tushan_newgame_onboarding` |
| 月账事件 | `story.monthly` | `tushan_monthly_collection` |

只声明了站位的同名入口也会被选中。替换剧情时请同时提供可读的 `set_script` 和正确的 `set_entry`。新故事与签约后的自动存档都会经过开局流程，已有对话挂起点优先按原来源恢复。自由模式无需登记。

[清晨渡口示例](../mods/harbor_opening/README.md) 展示了只用声明和剧本替换序章的做法。保留分支 ID 有助于记录重访。修改脚本内容会使原剧本摘要失效，更新前建议在一场对话结束后另存。

## 从剧情进入决斗

在 `.erk` 内使用 `@DO Story.trigger_duel("tushan_feiying", "", "friendly")` 可请求与已解锁的涂山绯樱切磋。空卡组 ID 使用该角色的偏好卡组。建议每个分支只请求一次。剧场正常结束后再打开筹备面板，玩家可以取消或编辑故事卡组。中断和脚本报错均不启动决斗。存读档回放不会重复发起邀约。

### 在同一场对话里切换站位

在选项前使用 `@CAST "starter_rivals"`，取 [rivals.erc](../data/story/rivals.erc) 对应 `vn_scene` 的角色列表。原有 `@DO stage_cast("starter_rivals")` 同样有效。不会跳转脚本、改变互动目标或清空选项。需要恢复时，再传入原场景 ID。读档恢复最近一次站位，略过已经播放的瞬时提示。示例见[开局选牌](../scripts/kojo/tushan_onboarding.erk)与[个人路线](RIVAL_ART_AND_STORY.md)。

### 剧场指令与资源条件

以下扩展由 EgoPro 的 [EraTheaterCommands](../backend/EgoPro.Backend/Scripting/EraTheaterCommands.cs) 注册，供 `EraVnTheaterEngine` 播放。使用独立编译器或其他宿主时需要安装对应指令库。已有剧本可保持原写法，修改文件内容会改变挂起点摘要。

| 剧场写法 | 行为 |
|---|---|
| `@CAST "starter_rivals"` | 按场景 ID 切换站位。恢复时只发布最后一次站位。 |
| `@SHOW_CG "station"`、`@HIDE_CG` | 请求展示已配置的 CG 或收起它。可给展示指令追加字幕参数，翻译文本可用 `Story.text("键")`。 |
| `@WAIT 0.25` | 等待演出，单位秒，最长 30 秒。取消会话终止等待，恢复时不重等。世界时间不变。 |
| `@CUE "bell"` | 向当前会话发送命名演出标记，回放旧步骤时不重发。标记本身不发奖。 |
| `[MIN_DP: 200, MIN_STAMINA: 10]` | 在选项标题后展示本地化条件。余额和体力都达到要求才可选。支持非负整数表达式，零表示不设该门槛。 |

`WHEN` 决定可见性。如果同时有 `LOCK`，显式锁定仍然生效。`REASON` 可解释限制。点击时重新检查两项资源，余额变化导致不足时保留原选择页。门槛不预扣也不代替交易。实际付款仍须检查 `World.try_spend_dp` 或对应业务方法的返回值。始终给出可用的退出或延期选项。参见[校外约练示例](GAL_SLG.md)与[读档和限值测试](../backend/EgoPro.Backend.Tests/VnCheckpointTests.TheaterCommands.cs)。

### 约战返回与角色进度

从邀约点「调整卡组」后，单人约战保存原对手和所选赌约。返回时核对角色、房间和解锁状态。即使剧场焦点仍在引导员身上，挑战对象也不会切换。更换存档、对手离开或邀请已经使用时须重新约战。

任务、关卡和领奖状态随角色写入第 3 版存档。旧版全局进度文件只由首次明确读入的旧角色继承，保留原文件和归属记录。新建角色从独立进度开始，浏览档位不会触发迁移。未结算的挑战不随存档恢复。

## 新建一场对话

在项目的 `data/story/` 或 Mod 的 `data/` 下声明场景，在对应的 `scripts/kojo/` 中编写剧本。下例假定项目已经声明 `guide` 和 `clerk` 两个角色。示例使用项目相对路径。若文件属于 Mod，将两处 `set_script` 改成 `mods/<目录名>/scripts/kojo/platform.erk`，使存档能定位到同一份来源。

```ers
vn_scene("npc.guide")
    set_script("scripts/kojo/platform.erk")
    set_entry("platform_visit")
    set_cast("guide,clerk")

vn_scene("platform_visit")
    set_script("scripts/kojo/platform.erk")
    set_entry("platform_visit")
    set_cast("guide,clerk")
```

`npc.<角色 ID>` 用于从角色进入剧场。以实际事件 ID 注册入口，读档时即可恢复相同的预设站位。`set_cast` 按从左到右排列。项目入口可参考 [dialogue.erc](../data/story/dialogue.erc)。运行时优先使用角色专属场景，再查角色配置中的 `set_kojo`、通用世界口上与默认剧场。

```ers
@EVENT("platform_visit", PRIORITY: 100)
@KOJO platform_visit
    @IF World.has_flag("platform_map_taken")
        guide.smile: 地图拿好了吗？末班车快到了。
    @ELSE
        guide.normal: 需要一份换乘图吗？
    @CHOICE "map" 领取换乘图 [WHEN: !World.has_flag("platform_map_taken")]
        @DO World.set_flag("platform_map_taken", "1")
        clerk.happy: 图上的虚线表示可以步行换乘。
    @CHOICE "express" 询问特快班次 [LOCK: rep < 20, REASON: "需要 20 点口碑"]
        clerk.normal: 下一班车从二号站台发车。
    @CHOICE "leave" 先去候车
        guide.smile: 祝你一路顺利。
    @RETURN true
```

- `@EVENT` 是入口，`@KOJO` 定义可执行段落。`@JUMP` 可转入同一份剧本的其他段落。候选事件用 `|` 分隔，优先使用按顺序命中的事件。存档和翻译使用实际命中的名字。
- `WHEN` 为假时该项隐藏。`LOCK` 为真时仍可展示，并通过 `REASON` 给出原因。每组选择至少保留一个可选出口，避免所有选项都锁定。后端会拒绝隐藏、锁定、空白和不属于当前提示的 ID。
- 选项 ID 在同一组内必须唯一，在同一事件的不同段落内也建议保持唯一。重访记录以剧本、事件和选项 ID 区分。只有成功提交的选项才设置 `WasSelected`。显示已选标记不会限制再次进入，限领规则由脚本通过 `World.has_flag` 与 `World.set_flag` 明确声明。
- 一次性奖励请把标志和发放操作放在同一段连续指令中，中间不要插入台词或选择。可参考 [剧场示例](../scripts/kojo/starlight_vn_theater.erk) 的两条重访路线。

## 通用口上

个人交谈按 `world_talk_<角色 ID>`、`world_talk_arch_<性格>`、`world_talk_default` 顺序查找。赠礼使用同样的顺序，前缀为 `world_gift`。关闭「通用口上」时只查个人事件，缺少台词时使用中立叙述。角色名来自当前互动对象。

[通用口上脚本](../scripts/kojo/world_generic.erk) 提供六种性格与默认分支。Mod 可用更高的 `PRIORITY` 覆盖同名事件。返回 `true` 后本次处理结束。新增性格时可以只编写常用动作，其余动作由默认事件接手。

计划扩展到日程、值班和学院活动的候选顺序与例句见[泛用口上提案](NPC_KOJO_DESIGN.md)。这些场景尚未注册为新的事件入口。

## 翻译与决斗者身份

常用词条可以在 `data/text/world/*.erc` 中用 `ui_text` 声明。口上和事件可调用 `Story.text("world.companion.reply")`，先按当前语言查找，再用当前项目原文补齐。命名变量包含 `{player}`、`{target_name}` 等。世界开局与同行事件可参考 [world_journey.erk](../scripts/kojo/world_journey.erk)。

| 翻译键 | 使用位置 |
| --- | --- |
| `vn.platform_visit.choice.express` | 选项文字 |
| `vn.platform_visit.choice.express.reason` | 锁定原因 |
| `chara.guide.name`、`chara.guide.short_name`、`chara.guide.title` | 角色名称、简称、头衔 |
| `room.<id>.name`、`room.<id>.description` | 场所名称与说明 |
| `command.<id>.label`、`command.<id>.subtitle` | 行动名称与说明 |
| `cg.<id>.title`、`cg.<id>.subtitle`、`cg.<id>.description` | 插画标题、副标题、说明 |
| `cg.<id>.character_label`、`cg.<id>.unlock_hint` | 图鉴中的角色标签和解锁条件 |
| `gallery.category.<分类 ID>` | 图鉴分类页签 |

选择标签和锁定原因缺少翻译时保留剧本原文。语言包放置和文件格式见 [本地化指南](../localization/README_LOCALIZATION.md)。语言切换只刷新当前展示数据，保留玩家改名和已经写入历史的文本。

`player` 和 `self` 都代表玩家，`target` 指当前互动目标。角色表不能占用这三个名字。仅在剧情中发言的角色可用 `set_script_only(true)`，不会进入建筑名册或占用地图位置。居住地、首次出现地点和新游戏引导顺序分别由 `set_home_room`、`set_spawn_room` 和 `set_opening_rank` 控制。

## 舞台背景、音乐与插画

可在 `.erk` 的事件块中组合使用下列指令。示例中的 `station` 需要在项目的 `data/` 内用 `cg("station")` 定义。

```ers
    @BG "dist_commercial"
    @BGM "menu"
    @CAMERA_ZOOM 1.08
    guide.smile: 就在前面，看到那块站牌了吗？
    @DO Story.show_cg("station")
    clerk.normal: 请在这边换票。
    @DO Story.hide_cg()
    @CAMERA_ZOOM 1.0
    @BG "default"
    @BGM "default"
```

- `@BG` 可传房间 ID、街区 ID、地图背景资源键或项目 `backgrounds/` 中的图片文件名（去掉扩展名）。支持 JPG、JPEG、PNG 与 WebP。找不到图片或传入 `default` 时恢复房间背景。
- `@BGM` 使用项目 `audio_bgm` 已配置的音乐分类。`none` 和 `stop` 停止音乐，`default` 恢复探索音乐。
- `@CAMERA_ZOOM` 在 1.0 到 1.65 之间缩放背景和事件 CG，保持对白、立绘和操作区域的位置。退出剧场时清空演出覆盖。
- `Story.show_cg` 在首次显示时解锁插画。第二个参数可传字幕，留空时按当前语言读取插画副标题或说明。图鉴收藏和解锁在同一项目中共享，存档槽只记录当时显示的插画 ID 与显式字幕。读入旧存档或缺失 Mod 的存档时会清除无法恢复的画面，锁定的插画仍保持锁定。

## 用创作工作台编辑

工作台预览使用内存中的草稿。实机试运行读取已保存的项目，若有未保存的剧本或角色，先在相应页面保存。Godot 编辑器中的示例文档没有写入路径。切换剧本的源码与分块视图时，未修改的指令会保留原始参数。

角色编辑器优先显示当前编辑目录中同 ID 的角色。其他项目或 Mod 的只读条目可复制为新角色。修改多人共用的 `.erc` 时，保存操作只替换目标角色的已改字段，保留其余角色和配置。若某个字段由继承或复杂多行表达式生成，工作台无法确认改动时会拒绝写入。请直接编辑外部项目中的源码。

## 保存和恢复

剧场顶部的「快存」和 F5 保存自动槽，「存读档」和 F9 打开槽位列表。打开该列表或回顾时，自动推进暂停。返回键先关闭列表，再退出剧场。重访时，已经选过的选项带有勾选标记。

剧场每次停在台词或选择时，把 `EraVnCheckpoint` 放入当前世界的内存状态。手动存档和自动存档会一起复制它。已选过的分支也跟随该槽位，共享语言设置和其他存档不会被更改。

1. 读档前由 `Stop(keepCheckpoint: true)` 中止旧协程。场景恢复时，桥接根据 `SavedCheckpoint.ScriptKey` 到当前项目或已启用的 Mod 中取回相同来源。
2. `ResumeAsync` 核对源码摘要，再按原始随机种子、已选 ID、世界变量和宿主返回值重建执行位置。此前已经完成的发卡、奖励、好感、移动、标志与 CG 解锁不会再次执行。
3. 到达相同挂起点时校验说话人、可见选项和调用顺序。只发布恢复位置的台词或选择，跳过旧提示、音效和等待。引擎向舞台重发背景、音乐和镜头的最后状态，世界存档恢复当时的事件 CG。
4. 玩家继续后才恢复实时世界读写。明确退出剧场或正常结束会清除待恢复位置，保留已选分支。重新进入使用 `StartEventAsync`，从入口重新判断当前世界条件。

旧存档没有检查点时沿用原有入口。缺少原 Mod、来源不符或记录不一致时中止恢复，保留原存档供重新装载旧版本。

项目自带的开局脚本更新后，若当前角色正停在登记或选牌阶段，游戏在核对项目、角色槽位、来源和开局事件后从该阶段重新开始。旧格式没有项目 ID，会结合当前工作区与加载的角色槽位核对。恢复时不覆盖原始磁盘档。其他剧情、Mod 接管的开局和已完成的序章仍按严格校验处理。

不要通过编辑存档绕过脚本来源和摘要校验。内联剧本可由工作台显式传回同一份源码恢复，游戏入口使用已挂载的 `.erk` 文件。

一次会话最多为 2,048 个台词或选择挂起点、8,192 个调用记录以及合计 1,000,000 个编码结果字符生成检查点。超限后可继续阅读，后续保存仍记录世界状态，但不再生成这一场的续读点。长篇故事建议分章。脚本正在执行、等待演出或处理刚提交的选项时，尚未产生下一处稳定的续读点。

## 回归测试

[开局流程测试](../backend/EgoPro.Backend.Tests/OnboardingFlowTests.cs)和[开局恢复测试](../backend/EgoPro.Backend.Tests/OpeningCheckpointRecoveryTests.cs)验证签约、发牌、Mod 替换和入口变更。[剧场续读测试](../backend/EgoPro.Backend.Tests/VnCheckpointTests.cs) 覆盖手动与自动槽位、重复奖励、重访、条件与锁定、不同版本剧本、事件候选和舞台信号。[世界与本地化测试](../backend/EgoPro.Backend.Tests/WorldDialogueContentTests.cs) 覆盖语言切换、角色配置、玩家身份、选项翻译及 Mod 覆盖。[工作台往返测试](../backend/EgoPro.Backend.Tests/StudioRoundTripTests.cs) 覆盖预览隔离、共享文件编辑、角色复制及 Mod 扩展字段。测试使用临时目录中的独立存档。

```powershell
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter "FullyQualifiedName~OnboardingFlowTests|FullyQualifiedName~OpeningCheckpointRecoveryTests|FullyQualifiedName~VnCheckpointTests|FullyQualifiedName~WorldDialogueContentTests|FullyQualifiedName~StudioRoundTripTests"
```

## 设计参考

分支跳转与可见锁定选项参考 Naninovel 的 [Choices](https://naninovel.com/guide/choices)。区分存档进度与用户设置、保存剧本位置和持续场景信息参考 [State Management](https://naninovel.com/guide/state-management)。本项目使用自己的 EraScript 沙箱、宿主记录和世界存档实现这些机制。
