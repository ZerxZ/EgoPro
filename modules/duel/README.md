# 原生 OCGCore 单打、搭档双打与观战

从仓库根执行命令。需要 .NET 10 和同级目录下的 EraScript、YGOProSharp，以及上游提供的本机原生 OCGCore 库。

```powershell
dotnet run --project apps/headless -- --project content/projects/starcity --mode both --rounds 1
dotnet test tests/EgoPro.Duel.Tests/EgoPro.Duel.Tests.csproj -m:1 --logger 'console;verbosity=detailed'
```

`single` 每轮两 AI 单打，`tag` 每轮四 AI 双打，`both` 每轮各一局。`--rounds` 接受 1 至 100，默认 1。按卡组文件的路径顺序轮换，牌序和 AI 行动可能随局变化。星辉城提供三套开局和三套自由预组。各席的牌组和答复相互独立。指定首席与轮换规则见[无头入口](../../apps/headless/README.md)。

## 输入与分层

[命令行](../../apps/headless/Program.cs)通过 [DuelProject](../../apps/headless/DuelProject.cs) 读取项目内的 `data/cards/**/*.erc`、`data/decks/*.erc`、可选的 `data/free_decks/*.erc` 和 `scripts/cards/**/*.lua`。卡组源文件各声明一副预组。卡号与脚本入口按编号对应。脚本第一行可用 `-- @egopro base target` 请求按顺序展开同包 `lib` 里的片段。预检时将全部卡片提交给原生会话注册。这一步只能检出加载和注册错误，具体发动条件与复杂连锁仍需单独验证。

[NativeArena](NativeArena.cs) 使用现有卡片目录和卡组契约，检查 40 至 60 张主卡、0 至 15 张额外卡、分区与同名合计上限。使用 C# 调用时可自行指定每席卡组 ID。双打的 0、1 号席位为 A 队，2、3 号席位为 B 队。原生库接入仅通过 YGOProSharp。入口无需 Godot、世界模型、剧情脚本、用户存档或外部卡库。

[本地构筑](../decks/README.md#本地卡库)通过 [LocalCardCollection](Cards/LocalCardCollection.cs) 按已确认的来源顺序合并卡文与卡图候选位置。[LocalCardDatabase](Cards/LocalCardDatabase.cs) 共用表结构与容量校验，桌面直接只读打开本机文件，Android 由宿主递交授权文档的内存快照。[LocalCardArchive](Cards/LocalCardArchive.cs) 仅索引卡图包中的数字卡号。查卡与试抽均不执行外部脚本。

工坊真人单打和使用已保存角色配方的街区自组挑战可传入玩家本局确认的 [LocalDuelSource](Cards/LocalDuelSource.cs)。从同一桌面客户端复验参战编号、别名、卡片规则，加载效果选项及衍生物数据。由[脚本提供器](Cards/LocalDuelScripts.cs)在开局前冻结客户端脚本，原生回调只查内存。压缩包按库内脚本建表，散文件按本局卡片与可静态识别的依赖读取。运行时计算出的脚本引用仍可能缺失。该真人入口不接受双打或观战请求。

[混编自由对局](NativeArena.cs)使用 `ForFreePlay`。真人单打和搭档双打可混用包内、已启用 Mod 和本地卡，含本地卡的全部席位须共同确认一份覆盖本局外部编号的可信客户端快照。单局不投入副卡。卡组目录按 ID 唯一，席位可重复选择。WindBot 从内存接收配方，公共预组只按文件名匹配已注册的 C# 执行器。此入口拒绝两种纯 AI 观战。真实混编检查见 [LocalTrialPlayTests](../../tests/EgoPro.Duel.Tests/LocalTrialPlayTests.cs)，仅在显式指定 `EGOPRO_TEST_FREE_PLAY` 为 `mdpro`、`ygopro` 或 `ygopro2` 时读取该桌面客户端的公共资源与脚本。

[YGOPro2 观战](Cards/YgoPro2Decks.cs)只读同一安装的 `deck/*.ydk` 与 `WindBot/Decks/*.ydk`。选阵阶段核对主卡和额外的数量、分区、同名与别名，单局不换副。逐局确认后，[ForLocalWatch](NativeArena.cs) 只为本场选中的配方创建原生房间，所有卡号、效果及衍生物均取自同一来源。支持两 AI 单打和四 AI 双打，不接受真人回复。WindBot 通过内存接收原卡组，公共预组按文件名匹配已注册的 C# 执行器，普通卡组或无匹配时使用 Lucky。不会启动客户端自带的可执行文件。

[本地房间](Room/SpectatorRoom.cs)采用大师规则 5，单打初始 8,000 LP，双打每队 16,000 LP。房间只开放内存传输。WindBot 按席位接收已校验的 `DeckData` 内存快照，普通房间使用 Lucky 通用策略。开局无需向安装目录写入 YDK，也不再加载 WindBot 自带的静态牌组和对白。由于上游 WindBot 配置在进程中共享，同一进程的各局按次序执行。

## 如何判断结果

- 每个日志中的 `session` 只对应一局。席位 0 入座后，单独建立观众连接。确认其转为观众后，其余席位按序加入。这样能在满员自动开局前接收首帧。
- [席位计数](Protocol/SeatMeter.cs)只识别协议帧头。每席 `requests` 与 `replies` 必须一致，`pending` 应为 `None`。`actions` 为局内询问次数，`retry` 为核心重试次数。
- [观众连接](Protocol/ObserverTransport.cs)只允许入场握手。[公开事件过滤](Protocol/SpectatorTrace.cs)在观察会话之前拦截询问、录像与无关载荷，检查抽牌和交接，清除隐藏牌号，验证开始、胜负与房间终场。[真人等待](Room/PlayerInput.cs)在连接关闭时停止读票，房间循环继续核对已收终场。分段播放时，断开通知排在已收数据后。即使角色口上切开队列，仍先处理 Win 和 DuelEnd。提前断线不按 LP 推定胜负。`checkedDraws` 为核对的抽牌张数。日志不输出卡号、隐藏选项或手牌。
- `empty` 记录全场没有可观察的召唤、上场、盖放、表示形式变更、连锁或攻击的完整回合。最后一回合不计入分母。单凭观众记录无法区分卡手与主动保留资源。
- [房间进度](Protocol/RoomProgress.cs)按单调时间跟踪公开事件和各席请求、匹配回复。多个待答席取最早一席的时长。等待共享运行时最多 12 秒，单次入座最多 8 秒。房间无有效活动或有席位超过 12 秒未答会中断，AI 观战另有 90 秒总限。真人思考不计入 AI 等待。游戏侧使用[对局时钟](../../apps/game/bridge/MatchClock.cs)扣除系统通知标记的挂起时段，切窗口、放大卡片和手动暂停不影响监测。断线、超时、未完成询问和脚本错误不会转为胜负。命令正常返回 0，失败返回 1，按 Ctrl+C 取消返回 130。

## 游戏内观战

默认阵容与自由决斗共用[牌组目录](../../apps/game/bridge/FreePlaySetup.cs)。含外部卡时使用 [ForMixedWatch](NativeArena.cs)，只允许两席或四席 AI 进入 `WatchAsync` 或明牌 `WatchLocalAsync`。每次开局都要重新核验覆盖全部主卡和额外的同一客户端。切换「仅 YGOPro2」时单独使用 `ForLocalWatch`，退出专属模式恢复混编阵容。验证见[混编观战](../../docs/TESTING.md#混编观战)。

召唤演出提前标示落点，连锁在处理环和受影响环之间显示方向，`MSG_ATTACK`（`attack`）只标出宣言方向并计一次攻击。`MSG_BATTLE`（`strike`）才让卡片冲向当前目标或对方后场中线。目标可在两次消息间变化或翻开。仅当紧邻的下一包为目标方从正 LP 降至零的公开伤害时，交锋附带 `FinalBlow`。等待、反伤、费用和未知 LP 均不触发。传统协议的伤害消息未携带原因，无法额外识别转化为效果伤害的情形。`MSG_DAMAGE` 确认受伤方和数额后才显示伤害并扣 LP，不能仅凭相邻消息判定伤害种类。[过程记录](Protocol/ResolutionTrace.cs)按协议原始侧分别跟踪 LP，从 Start 或 LpUpdate 取得基准值。每次伤害单独冻结 `Depleted`。只有从正值降到零才显示冲击波。支付费用、当前 LP 未知或已经为零均不会触发。胜负仅由房间结算。演出共享播放进度，暂停和单步不改变应答票据。离场演出按公开场格、移动原因和去向播放。按 `ChainId` 和 `Link` 对应发动来源，未公开的卡只显示卡背。

大厅的「AI 观战」按 A1、B1 或 A1、A2、B1、B2 选人选组。同一人物或卡组可重复选，人物仅决定席位展示。先后攻交给本局核心。结算列出每席成员、所用卡组、双方共享 LP 和先攻队，可「原阵容再战」「调整阵容」或返回大厅。

牌桌和真人席位共用场区投影、阶段、底图和卡套。A 队在左下，B 队在右上，黄色标出当前行动席，右下显示独立等待状态。V 循环切换 3D、2D 俯视和 2D 斜视，F 循环切换 1×、2×、4×。K 暂停或继续，N 前进一段。1×、2× 在新怪兽公开登场时留出特写，4× 保留落场反馈。点按表侧卡查看详情，关闭后恢复原播放状态。默认手牌按张数绘制卡背，观众没有回复入口。正常速度用[回合横幅](../../apps/game/features/duel/match/turn_banner.gd)提示交接。加速或减少动态效果时跳过横幅，顶部始终显示当前回合、阶段与行动席。

[NativeArena](NativeArena.cs) 的 `WatchAsync(seats, token, publish, progress)` 可以分别接收[公开帧和进度](SpectatorFrame.cs)，同步回调只应投递消息。[轮换](Protocol/TurnOrder.cs)根据 Start、NewTurn 和 TagSwap 记录每回合持牌席，交接期间不展示未确认的行动者。已归一的队伍、LP 和胜负沿用大厅视角。帧序号只按公开变化递增。抽样可能跨过短暂的原子事件，终场数据以 `DuelReport` 为准。

[公开盘面](Protocol/PublicBoard.cs)只投影可识别的表侧卡。转为里侧后卡号和攻守归零。[后台协调器](../../apps/game/bridge/ArenaFeed.cs)每局创建独立的[播放缓冲](../../apps/game/bridge/ArenaPlayback.cs)，按需分配，最多保留最近 4096 张播放帧。暂停和倍速只作用于播放。进度独立接收，正常结算排在最后，故障优先显示并保留最后公开盘面。观战界面连续 15 秒收不到任何进度或帧时会请求取消，不把失联归咎于上次待答席。切换房间立即停止读取旧队列，后台不访问 Godot 节点、用户档案或剧情。

仅本地 AI 房间可以在开局前选「明牌」。`WatchLocalAsync` 从获准席位各自的收包提取[手牌快照](Protocol/LocalHands.cs)，随播放队列交付。点「看牌」会暂停消费，可查看任意成员的手牌、主卡组余量及按工坊顺序排列的主卡组与额外卡组开局配方。配方不代表剩余牌表，不提供抽取顺序。未持牌席先打开配方，换下席显示上次记录。无法确定余量时不显示数字。故障只保留公开盘面。原阵容再战沿用开关，调整阵容后恢复公开模式。

[真人中断页](../../apps/game/features/duel/match/seat_failure.gd)撤去询问和搭档看牌窗口，己方里侧卡也只显示卡背。再战沿用卡组和搭档模式，新会话拒绝上一局的回复。[断线演练](../../docs/TESTING.md#断线与再战)核对两种入口。

[观战投影](Protocol/WatchProjection.cs)只在公开变化时递增序号。明牌开关开启时，洗手或整手查询可能单独刷新当前帧，`Board.Sequence` 沿用原值且 `Voices`、`Cues` 为空。不能只用公开序号去重明牌帧。重载场面先清掉旧手牌身份，待本人完整手牌到达再显示。交接包损坏且无法确认持牌人时停止该席采集。

[盖牌重排](Protocol/SetCardShuffle.cs)先保留核心明确告知的叠放去向，全零位置只补回剩余占用格。真人和观众共用适配，旧实例绑定失效。[牌堆计数](Protocol/PileKnowledge.cs)在墓地与牌库互换后将可能分流的主卡组与额外张数标为 `-1`，牌桌显示「?」。再次互换会把不确定性传给墓地。交接只重建新持牌人的主卡组与额外。

## 搭档双打

`PlayTagAsync` 固定 A1 为本地玩家，A2 为搭档，B1、B2 为 WindBot。开局时确定 [PartnerMode](LocalMatch.cs)。四席可选重复卡组，每队初始共享 16000 LP。A1 和 A2 的回复使用同一个会话和单调递增的票据，演出仅从 A1 取得。猜拳由两队首席完成，之后以实际持牌席为准。

[换手](../../apps/game/features/duel/match/tag_match.gd)按本地持牌席变更清理上一席的选中、拖动与查卡状态。`NewTurn`、`TagSwap` 与 `NewPhase` 可以分批到达，[阶段跟踪](Protocol/TurnPhase.cs)防止新回合沿用旧阶段。新持牌席已有的手牌整扇换入，后续抽牌才从牌库飞入。交接条显示原席位、接手者与操作状态，非回合方仍可收到询问。[真人席回归](../../tests/EgoPro.Duel.Tests/PlayerHandoffTests.cs)用两轮交接核对共享 LP、独立手牌、退票及过期回复。开局后断开通知排在先前收到的数据之后，避免漏掉最后一次伤害与胜负。

| 模式 | 查看搭档手牌与配方 | A2 谁来操作 |
| --- | --- | --- |
| 独立行动 | 关闭 | WindBot |
| 共享视野 | 开启 | WindBot |
| 接管搭档 | 开启 | 玩家通过 A2 的独立真人连接操作整场 |
| 智能保护（默认） | 开启 | WindBot 提议，可能消耗我方场上卡或共享 LP 时交给玩家确认 |

[搭档保护](Protocol/PartnerGuard.cs)在 WindBot 提交前拦下可能消耗场上卡的发动、解放、素材或选取我方场上卡等操作。[提议还原](Protocol/PartnerSelection.cs)按候选序号和场格保留同名卡顺序。选卡、解放、数值素材只对位置明确的我方场上卡提供整组同意，锁定素材占位不会重选。未知卡、位置重复、跨双方的选卡或不完整回应直接交给玩家手选。确认窗按序浏览，全部看过后才允许整组同意。点「查看场面」只读高亮位置，返回时默认聚焦「我来选」。改选后继续由玩家处理后续询问，直到连锁结束或阶段切换，避免沿用旧目标。退票只返回给原答复者。手动连锁时点不会跳过交给玩家的询问。

[场格跟踪](Protocol/PartnerField.cs)只保存己方 7 个怪兽区和 8 个魔陷区的占用位，换持牌席不换边。更新截断时保守处理。主动命令和战斗候选读取原生控制者，效果号只认能匹配对应卡号的描述。

[放行规则](Protocol/PartnerPolicy.cs)允许低星通常召唤和低风险盖放。经 Lua 核对、不消耗我方场上卡的主包怪兽效果和通常魔法可用 ERC `set_keeps_field(true)` 声明。通常魔法仅从手牌发动时放行，已盖放的同名卡仍需确认。该声明不授权使用这张卡作素材或解放，不适用于住民扩展。修改这些效果时须复核声明。保护无法预判任意 Lua 的后续结算，也不能取消核心要求的必发效果。想逐步决定 A2 的所有可选操作，可在备战页选「接管搭档」。

空场也复核可选发动。单效果非灵摆卡可用 ERC `set_activation_lp_cost(600)` 声明固定原始费用，或用 `set_activation_lp_half(true)` 声明支付当前共享 LP 的一半，向下取整。两者互斥，默认未声明。即使有 `set_keeps_field(true)` 也要复核费用。只有本次发动提议可带 `PlayerFrame.SharedCost`。确认窗按本次询问显示支付前、预计支付和余额，余额不高于 4000 时加强提示。实际支付以 Lua 和核心为准，减免和其他公式不做预测。

搭档宣言数字或选择效果分支时，玩家直接作答至该连锁结束或阶段切换。数字按原值显示，提交候选序号。数字不一定是 LP。询问发生在已确认的环结算时，中央短列表可以点卡查看该环效果。支付时尚未确认发动则不显示该卡。验证见[固定费用与分支](../../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)和[三次搭档换手](../../tests/EgoPro.Duel.Tests/NativeGuardTests.cs)。

## 自由决斗

大厅进入[备战](../../apps/game/features/duel/prep/)，选择双方的自由牌组后开始单打。`NativeArena.PlayAsync` 将[真人席位](Room/PlayerSeat.cs)与 WindBot 放进同一局。席位仅处理当前会话、当前票据的回复，重选时换票。[单打队列](../../apps/game/bridge/PlayerFeed.cs)与公开观战队列独立。[牌桌](../../apps/game/features/duel/match/)可点手牌、选场位、拖动攻击或用操作列表。悬停手牌显示[快捷图标](../../apps/game/features/duel/match/card_action.gd)，点牌固定菜单，点另一张可操作手牌直接切换。拖牌时按 Shift、空格、右键或第二指切换盖放，Esc 取消拖动。独立点击右键时优先收起菜单或处理当前合法选择。

也可在[工坊](../decks/README.md)点「开局」带草稿试战。横屏默认展开左侧查卡，右侧[即时战报](../../apps/game/features/duel/match/live_history.gd)展示最近 36 条已播放事件，点卡查看当时的效果，向上滚动暂停跟随，点下箭头回到最新。详细行动列表展开时暂时替换战报。V 切换默认 3D 和两种 2D 视角，O 打开总览。视角共享同一张询问票据与勾选顺序。斜视下双方主卡与额外[牌堆](../../apps/game/features/duel/match/deck_stack.gd)朝向桌心，厚度随余量变化。设置可切换卡套。普通阶段保留卡面动作和阶段按钮。

[开局猜拳](../../apps/game/features/duel/match/opening_prompt.gd)只显示服务器已共同揭示的手势，按本席在前的顺序读取。平局再猜，只有收到先后攻询问时才可选。发牌和[明牌怪兽亮相](../../apps/game/features/duel/match/entrance.gd)期间先保留同帧询问，演出结束再显示。点大卡、场地或按空格可收束亮相。减少动态效果会跳过飞牌和亮相，保留猜拳结果。

大厅设置可选「决斗动画」标准 1× 或快速 2×，默认标准。真人局中点左上倍率或按 F 即时切换，最后设置会保存。开启「减少动效」时暂停使用倍率并保留偏好。[演出时钟](../../apps/game/features/duel/match/duel_tempo.gd)同步改变猜拳、发牌、回合交接、选牌和亮相的节奏。玩家的选择、连锁策略、提示阅读时长和后台计时不变。AI 观战沿用自己的播放速度。

[单一场上目标](../../apps/game/features/duel/match/field_prompt.gd)或落点明确时，点高亮格子即可。手牌、牌堆、重叠目标和复选用底部[选卡窗](../../apps/game/features/duel/match/card_choice.gd)。点卡暂选，确认后发送。点卡名查阅卡文，收起窗口可看牌桌。已识别的选卡提示说明加入手牌、特殊召唤或选素材等目的。未识别时保留通用标题，隐藏目标只给卡背和允许的位置。[表示形式和效果确认](../../apps/game/features/duel/match/center_prompt.gd)居中显示。攻守用竖牌和横牌，里侧用卡套。数字键按显示顺序选择，回复保留原始选项 ID。可点效果缩图查阅完整卡文。右键可拒绝可选效果，强制姿态询问必须选定后才能继续。

- P 打开可用阶段，L 或 I 查看战报，Tab 查卡，E、G、B 分别看我方额外、墓地、除外。Backspace 撤回一步。在选卡窗内用 Tab 切换焦点，Enter 执行当前按钮。
- 真人单打在备战页换人或关闭对手台词。查卡侧栏横屏默认展开，手动收起后切换镜头仍保持收起。对手抽卡阶段与发动时播放[角色特写](../../apps/game/features/duel/speech/)，战报可回看。减少动效时省去特写。抽卡阶段不等于已抽到牌。
- 观战只投影发言席号、回合和事件。使用 `NewPhase(Draw)`、`Chaining` 中的发动侧和对应的 `Chained`，由 Start 和 TagSwap 确认该侧持牌席。发言不受当前回合方限制。[观众传输](Protocol/ObserverTransport.cs)按阶段、召唤、确认发言与公开事件切帧。`OpenChainId` 跨帧保留同链来源。单环在桌面提示处理，多环依真实处理顺序展开。跳过、暂停、查卡或变速只影响播放。WindBot 的聊天在 AI 作决定时就可能出现，房间继续关闭 Chat，不转发卡名或聊天内容。
- [时点](../../apps/game/features/duel/match/timing_switch.gd)有智能、全开和关闭三档。智能按传统核心 `SelectChain` 的 `speCount` 过滤自由时点。只提交明确提供的 `pass_chain`。缺少可靠标记或退票重选时保留人工询问。上游已自动确认单项必发。C 循环切换，按住 A 全开，按住 S 或空闲右键关闭，松开或失焦恢复。
- [发动记录](Protocol/ActivationLedger.cs)先核对描述号，再由对应的 Chained 确认。按[可追踪的卡片](Protocol/ActivationPositions.cs)和效果编号标记，回合变化时清空。卡片转移后核对可见性、协议位置与卡号。失去定位依据后只保留战报。显示约定见[卡面与检视](../../docs/CARD_FRAMES.md)。
- [真人连接](Protocol/PlayerConnection.cs)在阶段切换、召唤、确认连锁和 LP 变化等位置取快照。[过程记录](Protocol/ResolutionTrace.cs)将公开的取对象、攻击、破坏、移动、无效与 LP 变动依次交给[真人演出](../../apps/game/features/duel/match/resolution.gd)。场上取对象不推断成功。只有 Move 的破坏原因位成立才显示破坏。同一条链按局内 `ChainId` 关联各帧的 `Link`，费用不提前揭示发动者。`DestinationSide` 决定离场归属。通常魔陷按规则清理不另播送墓，效果送墓保留。攻击和取对象按[事件发生时的场格](Protocol/PublicFieldFaces.cs)识别卡片，里侧只显示位置。
- [攻击目标](Protocol/PromptLocations.cs)要求战斗阶段、本席提示 549 和可定位的单选怪兽区候选。拖动仅向同局、同席、同回合的下一张匹配票据传递目标格，选择提交原始候选号。重试、效果选择或直攻确认后必须重新选择。系统询问 30、31 分别处理战斗卷回与是否直攻。
- [播放控制](../../apps/game/features/duel/match/cue_strip.gd)可点来源卡或当前附近最多五个环号查当次效果。K 暂停或继续，N 前进一段并停留，遇到玩家可操作询问时恢复。按住场地暂留，轻点或按空格跳过。战报同回合的重复发动逐次保留，演出中查询只包含已播部分。
- [特殊询问](Protocol/PlayerQuestions.cs)处理卡片与连锁排序、逐卡指示物和祭品、素材的数值提示。客户端只提交当前候选编号。[原生 Lua 回归](../../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)用同名三选二、指示物 1＋2 分摊及三张牌重新排序验证实际后果。[对方破坏回归](../../tests/EgoPro.Duel.Tests/NativeResolutionTests.cs)检查末帧伤害与终场。[五环原生回归](../../tests/EgoPro.Duel.Tests/NativeChainTests.cs)用同卡多个必发效果确认逐项选择、逆序处理和两种无效。传统核心使用多次 SelectChain 选择顺序，独立 SortChain 仅完成包级验证。已明确无效的环不会再次播放普通处理提示。
- [控制权转移](../../apps/game/features/duel/match/control_shift.gd)只响应同区跨队的 Move 或 Swap。根据原格与落格移动，按目标朝向落场，不重复播放召唤。换边中的公开卡可点开查阅。任一端里侧或卡号未知时只展示卡背和位置。战报不通过同名卡反查身份。[原生演练](../../tests/EgoPro.Duel.Tests/NativeControlTests.cs)用同名攻击和守备怪兽核对移入和归还，明暗交换另经[协议回归](../../tests/EgoPro.Duel.Tests/NativeResolutionTests.cs)验证。
- [连锁演出](../../apps/game/features/duel/match/chain_stage.gd)按确认事件展示至多五环。长链在可用范围内同时保留处理者和被无效的环。金色指示 `ResolvingLink`，发动无效和效果无效分别在 `Link` 上标红叉和紫色斜线。打勾只依据已确认的 `FinishedLinks`。点击中央卡面或侧栏序号查看对应效果，查卡不推进下一环。

### 素材选择

从额外卡组发令时，[预览窗](../../apps/game/features/duel/match/extra_gallery.gd)按当前询问逐项列出卡片。同名副本保留各自的选择编号。收起预览保留原询问，确认后再由核心发出素材要求。[连锁回应栏](../../apps/game/features/duel/match/response_bar.gd)只读取本次询问附带的已公开来源与对象。

[星钢同调](../../content/projects/starcity/scripts/cards/lib/synchro.lua)选择机械族调整后锁定其同调等级，额外选择一张非调整，按具体同调怪兽的等级验证。合法性预检与选定共用 Card.GetSynchroLevel 和核心求和。融合、超量与连接保留各自的配对限制。

[素材求和](Protocol/MaterialSums.cs)从当前真人询问的必选与候选数值计算可达合计。精确模式做离散求和，至少模式同时检查上界和去掉最小值后的下界。已选项可撤回。候选搜索超出预算时保留未排除项，确认键与实际回复均按完整组合判定。计数和必选占位一并计入 64 字节限制。EgoPro 当前合计预览仍按双值格式计算，遇到最高位标记的 31 位单值时中止询问，避免错误显示成两个等级。

当前支持传统原生 OCGCore 的 2D 自由单打及一名玩家参与的搭档双打。未接入多人联机双打、换副、EDO/KCG 核心和通用录像。自由对战不记故事奖励。

## 练习桌公开回放

街区借组和自组用同一真人单打入口，额外订阅房间的观察投影。[记录器](PublicRecording.cs)只保留公开盘面变化，重排帧号并抹去双方盖卡编号、攻防和口上。超过 2048 帧时对旧帧抽样，保留开头和当前进度。这里不能重建私人选项、连锁细节或逐次输入。

故事结算写入成功后，[桥接](../../apps/game/bridge/BackendBridge.Replay.cs)才把本场公开帧交给[回放存储](../profiles/Storage/ReplayStore.cs)。每个角色只保留最近一场，单文件上限 4 MiB。打开时校验角色、路线、会话与回合。回放缺失或无效时隐藏入口，不改变已经提交的战果。
