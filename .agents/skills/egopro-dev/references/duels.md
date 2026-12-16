# 新版独立对局定位

横屏默认查卡，备战页的对手身份与牌组独立。口上只跟随抽卡阶段和确认发动，双打验证非回合方连锁。使用 `-Shots 25-dialog,21-line` 留下真人片段和观战发言画面。角色 ERK 见[读取约定](../../../../modules/content/README.md)。

先读 [OCGCore 观战](../../../../modules/duel/README.md) 和[回归测试](../../../../tests/EgoPro.Duel.Tests/)。从仓库根用同一星辉城包复现。先按本次变更指定用例或场景。以下命令按需选用，记录模式、轮次、会话 ID、各席卡组、首个异常回合和最后的协议统计。

```powershell
dotnet run --project apps/headless -- --project content/projects/starcity --mode both --rounds 1
dotnet run --project apps/headless -- --seats astral_mecha,vanguard_leon,starlight_aria,astral_mecha
dotnet test tests/EgoPro.Duel.Tests -m:1 --filter "FullyQualifiedName~NativeShuffleTests"
```

1. **加载**。核对 [DuelProject](../../../../apps/headless/DuelProject.cs)、[CardBook](../../../../modules/cards/CardBook.cs) 和 [NativeArena](../../../../modules/duel/NativeArena.cs)。卡片 ERC、卡图和 OCG Lua 必须同号。原生注册成功只说明可加载。测试发动、目标选择与结算需要命中具体效果。用 `-PlayDuel -Shots 25-synchro,25-synchro-field` 核对正式预组同调。固定素材由核心持有，撤回只改可选项。只按当前会话与票据预览合计，提交时再校验。同卡多效果核对具体段号和被无效的环，区分连续 SelectChain 与独立 SortChain。
2. **人数和视角**。[房间](../../../../modules/duel/Room/SpectatorRoom.cs) 连接传统 OCGCore 和 WindBot。单打两席，双打四席，双打 0、1 号属于 A 队，2、3 号属于 B 队。旁观者独立接收公开帧。上游共享状态要求同一进程内按序开局。 对照 [TurnOrder](../../../../modules/duel/Protocol/TurnOrder.cs) 和 `first`、`actors`，只将核心原始侧号映射到大厅席位。上游已换边的队伍、LP、胜负无需再转换。
3. **停顿**。查 [SeatMeter](../../../../modules/duel/Protocol/SeatMeter.cs) 的每席 `requests`、`replies`、`pending`、`retry`。核对 [SpectatorTrace](../../../../modules/duel/Protocol/SpectatorTrace.cs) 的开始、公开抽卡、胜负与房间终场。空回合只是观察指标，不能单独判定卡手。超时、断线和取消都不能生成假胜负或代替合法应答。 检查 [RoomProgress](../../../../modules/duel/Protocol/RoomProgress.cs) 的待答席和最长等待。私有回复也能推进房间，禁止用公开帧序号推断 AI 卡死。检查系统挂起时区分[对局时钟](../../../../apps/game/bridge/MatchClock.cs)与播放暂停。
4. **画面**。若无头流程成功，再查 [ArenaFeed](../../../../apps/game/bridge/ArenaFeed.cs) 的本局取消和队列、[ArenaPresenter](../../../../apps/game/bridge/ArenaPresenter.cs) 的遮蔽及主线程消费。公开观众不能获取隐藏卡号、私有手牌和询问候选。本地明牌仅在开局选择后随播放帧提供获准席位的手牌，不提供牌序或私有询问。回归覆盖离场、再次进入、同一回合多帧和旧会话消息。 区分[缓冲](../../../../apps/game/bridge/ArenaPlayback.cs)积压、主动暂停和房间失联。用 `tools/verify.ps1 -Godot <编辑器路径> -WatchAi` 验证暂停离场、单打、重复卡组双打、原阵容再战与返回。复查[换牌演练](../../../../tests/EgoPro.Duel.Tests/NativeShuffleTests.cs)时，单独洗手允许明牌沿用上一公开序号，不能重播上一条口上。复核中断用 `-PlayDuel -WatchAi -Shots 26-interrupt,21-interrupt` 替换常规实机流程，见[断线演练](../../../../docs/TESTING.md#断线与再战)。
5. **边界**。会启动原生运行时的测试类加入 `[Collection(nameof(NativeArena))]`，防止同时排队耗尽房间的超时预算。游戏只经同级 YGOProSharp 公开 API 接入，不直接调用 native 或修改上游。记录实际使用的引擎。旧工程的 EDO、KCG、EgoOCG 或交互模式不能据此推定为新版已支持。

真人单打另查 [PlayerSeat](../../../../modules/duel/Room/PlayerSeat.cs) 的会话、票据及重选，再看 [PlayerFeed](../../../../apps/game/bridge/PlayerFeed.cs) 是否丢失当前询问。画面问题对照[卡面约定](../../../../docs/CARD_FRAMES.md)，复验默认全身图、工坊试手换框返回、底印、牌堆朝向、放大和返回焦点。只读公开战报不能代替真人席位操作检查。

攻击宣言 `attack` 只指引方向。`strike` 由 `MSG_BATTLE` 确认后才移动卡片和镜头。`damage` 的 `Depleted` 由协议侧逐条冻结，未知时保留普通受伤表现。用 `-PlayDuel -Shots 37-aim,37-strike,37-alert,37-charge,37-direct` 检查取消、仅末次交锋的两次视觉警示、蓄力和归位，核对发声帧、末击只播一次 LP 归零和结算淡出用 `-PlayDuel -Shots 37-motion`。复核[实机演练](../../../../apps/game/checks/battle_check.gd)时区分暂停、跳过及连续录制。

定位「怪兽突然消失」先核对 [ResolutionTrace](../../../../modules/duel/Protocol/ResolutionTrace.cs) 的场格、`ChainId`、`Link`、`DestinationSide` 和 Move 原因，再核对[逐段播放](../../../../apps/game/features/duel/match/resolution.gd)是否晚于新盘面。跳过演出不能替下一条询问回答。用 `-PlayDuel -Shots 25-step,25-destroy,25-report` 检查来源、暂停查卡和已播战报。另用 `-PlayDuel -Shots 25-chain,25-negated,25-disabled,25-solve` 单独跑编辑器五环演练。比对 `ResolvingLink`、`Link` 和 `FinishedLinks`，切勿用环号大小判断是否生效。另用 `-PlayDuel -Shots 25-control,25-taken,25-give-back` 独立检查同名场怪换边、归还、查卡和守备朝向。混合明暗交换需分别核对两个原位置，不可互借朝向或卡号。身份按事件当时的 [PublicFieldFaces](../../../../modules/duel/Protocol/PublicFieldFaces.cs) 读取，不能用下一帧反查。接管交接用 `-PlayDuel -Shots 26-handoff,26-control,26-return` 实测 A1 → A2 → A1。核对 [PlayerConnection](../../../../modules/duel/Protocol/PlayerConnection.cs) 中末次扣血、胜负与断开通知的先后次序。观战终场前断开时核对 [ObserverTransport](../../../../modules/duel/Protocol/ObserverTransport.cs) 的队列顺序，口上截断本批后仍须先交付已收终场。时点以 `SelectChain` 的 `speCount` 及可用 `pass_chain` 为准，未知格式保留询问。只读公开发动与对应描述号，同名卡不能按卡号批量点亮。

用 `-PlayDuel` 检查工坊试战、存盘、重载到真人询问，用 `-WatchAi -Shots 32-watch` 检查公开观战的查卡、单步和终场。两者共用场区投影和公开演出。检查 [3D 镜头](../../../../apps/game/features/duel/spatial/)时用 `-PlayDuel -Shots 33-3d,25-flat`，从 Camera3D 投影检查全部场区。右侧战报只接受已播放事件，`32-watch,32-enter` 另验公开缩图查阅和暂停切视角。排查观战时对照 `SpectatorFrame.Cues`、`OpenChainId` 和[待提交盘面](../../../../apps/game/features/duel/arena/watch_sequence.gd)，单步落地时不能顺便拿走下一帧。切换视角前后保持相同票据，确认默认观众只读公开卡片，隐藏场牌的卡号、攻守和私有提示均不得传入界面。特殊询问先对照[本地投影](../../../../modules/duel/Protocol/PlayerQuestions.cs)，再在真实脚本中复验。用 `-PlayDuel -Shots 25-rps,25-reveal,25-menu,25-place,25-summon,25-candidates,25-position` 核对亮拳、贴牌操作、落点、亮相和候选确认。猜拳只读服务端双方已揭示的结果。横向选卡窗按动作编号区分同名卡。随机起手未见 `CANDIDATES OK` 或 `POSITION OK` 时，相应交互仍需另验。

[旧的对局定位](../../../../legacy/egopro/.agents/skills/egopro-dev/references/duels.md)和[伙伴玩法研究](../../../../legacy/egopro/docs/TAG_FORCE_DESIGN.md)仅供历史对照。旧版房间、桥接、日志和测试脚本不得混入新版。

本地双打用 `-PlayDuel -Shots 26-tag,26-control` 验 A2 接管，另用 `-PlayDuel -Shots 26-guard,26-guard-board` 验智能保护。先查 [PartnerGuard](../../../../modules/duel/Protocol/PartnerGuard.cs) 如何分流本次提议、改选后的后续询问与退票，再看 [PartnerPolicy](../../../../modules/duel/Protocol/PartnerPolicy.cs)。不要让自动时点跳过玩家复核。改动主包怪兽效果或通常魔法时复核 ERC 的 `set_keeps_field(true)` 声明。该声明只限已核对 Lua 的发动，不能覆盖盖卡发动、选卡、解放或素材授权。单效果非灵摆卡固定费用用 `set_activation_lp_cost(...)`，一半费用用 `set_activation_lp_half(true)`，与 Lua 取整保持一致，空场也须复验。用 `-PlayDuel -Shots 26-cost,26-number,26-cost-low` 单独核对跨回合拒绝和实扣。`SelectOption` 与 `AnnounceNumber` 单独给玩家答复，数字用同一候选的原值，答复传索引。多选按 `PlayerFrame.Proposal` 原顺序保留所有候选，查看场面后断言同一张票、没有提交且焦点回到「我来选」。
