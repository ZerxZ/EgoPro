# 新版独立对局定位

先读 [OCGCore 观战](../../../../modules/duel/README.md) 和[回归测试](../../../../tests/EgoPro.Duel.Tests/)。从仓库根用同一星辉城包复现。记录模式、轮次、会话 ID、各席卡组、首个异常回合和最后的协议统计。

```powershell
dotnet run --project apps/headless -- --project content/projects/starcity --mode both --rounds 1
dotnet run --project apps/headless -- --seats astral_mecha,vanguard_leon,starlight_aria,astral_mecha
dotnet test tests/EgoPro.Duel.Tests/EgoPro.Duel.Tests.csproj -m:1
```

1. **加载**。核对 [DuelProject](../../../../apps/headless/DuelProject.cs)、[CardBook](../../../../modules/cards/CardBook.cs) 和 [NativeArena](../../../../modules/duel/NativeArena.cs)。卡片 ERC、卡图和 OCG Lua 必须同号。原生注册成功只说明可加载。测试发动、目标选择与结算需要命中具体效果。
2. **人数和视角**。[房间](../../../../modules/duel/Room/SpectatorRoom.cs) 连接传统 OCGCore 和 WindBot。单打两席，双打四席，双打 0、1 号属于 A 队，2、3 号属于 B 队。旁观者独立接收公开帧。上游共享状态要求同一进程内按序开局。 对照 [TurnOrder](../../../../modules/duel/Protocol/TurnOrder.cs) 和 `first`、`actors`，只将核心原始侧号映射到大厅席位。上游已换边的队伍、LP、胜负无需再转换。
3. **停顿**。查 [SeatMeter](../../../../modules/duel/Protocol/SeatMeter.cs) 的每席 `requests`、`replies`、`pending`、`retry`。核对 [SpectatorTrace](../../../../modules/duel/Protocol/SpectatorTrace.cs) 的开始、公开抽卡、胜负与房间终场。空回合只是观察指标，不能单独判定卡手。超时、断线和取消都不能生成假胜负或代替合法应答。 检查 [RoomProgress](../../../../modules/duel/Protocol/RoomProgress.cs) 的待答席和最长等待。私有回复也能推进房间，禁止用公开帧序号推断 AI 卡死。
4. **画面**。若无头流程成功，再查 [ArenaFeed](../../../../apps/game/bridge/ArenaFeed.cs) 的本局取消和队列、[ArenaPresenter](../../../../apps/game/bridge/ArenaPresenter.cs) 的遮蔽及主线程消费。观众端不能获取隐藏卡号、私有手牌和询问候选。回归覆盖离场、再次进入、同一回合多帧和旧会话消息。 区分[缓冲](../../../../apps/game/bridge/ArenaPlayback.cs)积压、主动暂停和房间失联。用 `tools/verify.ps1 -Godot <编辑器路径> -WatchAi` 验证暂停离场、单打、重复卡组双打、原阵容再战与返回。
5. **边界**。游戏只经同级 YGOProSharp 公开 API 接入，不直接调用 native 或修改上游。记录实际使用的引擎。旧工程的 EDO、KCG、EgoOCG 或交互模式不能据此推定为新版已支持。

真人单打另查 [PlayerSeat](../../../../modules/duel/Room/PlayerSeat.cs) 的会话、票据及重选，再看 [PlayerFeed](../../../../apps/game/bridge/PlayerFeed.cs) 是否丢失当前询问。画面问题对照[卡面约定](../../../../docs/CARD_FRAMES.md)，复验默认全身图、工坊试手换框返回、底印、牌堆朝向、放大和返回焦点。只读公开战报不能代替真人席位操作检查。

用 `-PlayDuel` 检查工坊试战、存盘、重载到真人询问，用 `-WatchAi` 检查独立观战。两者共用场区投影。切换视角前后保持相同票据，确认观众只读公开卡片，隐藏卡的卡号、攻守和私有提示均不得传入界面。特殊询问先对照[本地投影](../../../../modules/duel/Protocol/PlayerQuestions.cs)，再在真实脚本中复验。

[旧的对局定位](../../../../legacy/egopro/.agents/skills/egopro-dev/references/duels.md)和[伙伴玩法研究](../../../../legacy/egopro/docs/TAG_FORCE_DESIGN.md)仅供历史对照。旧版房间、桥接、日志和测试脚本不得混入新版。
