# 原生 OCGCore 单打与观战

从仓库根执行命令。需要 .NET 10 和同级目录下的 EraScript、YGOProSharp，以及上游提供的本机原生 OCGCore 库。

```powershell
dotnet run --project apps/headless -- --project content/projects/starcity --mode both --rounds 1
dotnet test tests/EgoPro.Duel.Tests/EgoPro.Duel.Tests.csproj -m:1 --logger 'console;verbosity=detailed'
```

`single` 每轮两 AI 单打，`tag` 每轮四 AI 双打，`both` 每轮各一局。`--rounds` 接受 1 至 100，默认 1。按卡组文件的路径顺序轮换，牌序和 AI 行动可能随局变化。星辉城提供三套开局和三套自由预组。各席的牌组和答复相互独立。指定首席与轮换规则见[无头入口](../../apps/headless/README.md)。

## 输入与分层

[命令行](../../apps/headless/Program.cs)通过 [DuelProject](../../apps/headless/DuelProject.cs) 读取项目内的 `data/cards/**/*.erc`、`data/decks/*.erc`、可选的 `data/free_decks/*.erc` 和 `scripts/cards/**/*.lua`。卡组源文件各声明一副预组。卡号与脚本入口按编号对应。脚本第一行可用 `-- @egopro base target` 请求按顺序展开同包 `lib` 里的片段。预检时将全部卡片提交给原生会话注册。这一步只能检出加载和注册错误，具体发动条件与复杂连锁仍需单独验证。

[NativeArena](NativeArena.cs) 使用现有卡片目录和卡组契约，检查 40 张主卡、0 至 15 张额外卡、分区与同名合计上限。使用 C# 调用时可自行指定每席卡组 ID。双打的 0、1 号席位为 A 队，2、3 号席位为 B 队。原生库接入仅通过 YGOProSharp。入口无需 Godot、世界模型、剧情脚本、用户存档或外部卡库。

[本地房间](Room/SpectatorRoom.cs)采用大师规则 5，单打初始 8,000 LP，双打每队 16,000 LP。房间只开放内存传输。WindBot 使用 Lucky 通用策略，从本局临时 YDK 读取已经校验的卡组。运行目录须可写，结束或取消时回收临时文件。由于上游 WindBot 配置在进程中共享，同一进程的各局按次序执行。

## 如何判断结果

- 每个日志中的 `session` 只对应一局。席位 0 入座后，单独建立观众连接。确认其转为观众后，其余席位按序加入。这样能在满员自动开局前接收首帧。
- [席位计数](Protocol/SeatMeter.cs)只识别协议帧头。每席 `requests` 与 `replies` 必须一致，`pending` 应为 `None`。`actions` 为局内询问次数，`retry` 为核心重试次数。
- [观众连接](Protocol/ObserverTransport.cs)只允许入场握手。[公开事件过滤](Protocol/SpectatorTrace.cs)在观察会话之前拦截询问、录像与无关载荷，检查抽牌和交接，清除隐藏牌号，验证开始、胜负与房间终场。`checkedDraws` 为核对的抽牌张数。日志不输出卡号、隐藏选项或手牌。
- `empty` 记录全场没有可观察的召唤、上场、盖放、表示形式变更、连锁或攻击的完整回合。最后一回合不计入分母。单凭观众记录无法区分卡手与主动保留资源。
- [房间进度](Protocol/RoomProgress.cs)按单调时间跟踪公开事件和各席请求、匹配回复。多个待答席取最早一席的时长。等待共享运行时最多 12 秒，单次入座最多 8 秒。房间无有效活动或有席位超过 12 秒未答会中断，AI 观战另有 90 秒总限。真人思考不计入 AI 等待。断线、超时、未完成询问和脚本错误不会转为胜负。命令正常返回 0，失败返回 1，按 Ctrl+C 取消返回 130。

## 游戏内观战

大厅的「AI 观战」按 A1、B1 或 A1、A2、B1、B2 选人选组。同一人物或卡组可重复选，人物仅决定席位展示。先后攻交给本局核心。结算列出每席成员、所用卡组、双方共享 LP 和先攻队，可「原阵容再战」「调整阵容」或返回大厅。

牌桌和真人席位共用场区投影、阶段、底图和卡套。A 队在左下，B 队在右上，黄色标出当前行动席，右下显示独立等待状态。V 切斜视或俯视，F 切换播放速度。点按表侧卡查看详情，关闭后恢复原播放状态。手牌仅按张数绘制卡背，观众没有回复入口。 正常速度用[回合横幅](../../apps/game/features/duel/match/turn_banner.gd)提示交接。加速或减少动态效果时跳过横幅，顶部始终显示当前回合、阶段与行动席。

[NativeArena](NativeArena.cs) 的 `WatchAsync(seats, token, publish, progress)` 可以分别接收[公开帧和进度](SpectatorFrame.cs)，同步回调只应投递消息。[轮换](Protocol/TurnOrder.cs)根据 Start、NewTurn 和 TagSwap 记录每回合持牌席，交接期间不展示未确认的行动者。已归一的队伍、LP 和胜负沿用大厅视角。帧序号只按公开变化递增。抽样可能跨过短暂的原子事件，终场数据以 `DuelReport` 为准。

[公开盘面](Protocol/PublicBoard.cs)只投影可识别的表侧卡。转为里侧后卡号和攻守归零。[后台协调器](../../apps/game/bridge/ArenaFeed.cs)每局创建独立的[播放缓冲](../../apps/game/bridge/ArenaPlayback.cs)，最多保留最近 512 张公开帧。暂停和倍速只作用于播放。进度独立接收，正常结算排在最后，故障优先显示并保留最后公开盘面。观战界面连续 15 秒收不到任何进度或帧时会请求取消，不把失联归咎于上次待答席。切换房间立即停止读取旧队列，后台不访问 Godot 节点、用户档案或剧情。

## 自由决斗

大厅进入[备战](../../apps/game/features/duel/prep/)，选择双方的自由牌组后开始单打。`NativeArena.PlayAsync` 将[真人席位](Room/PlayerSeat.cs)与 WindBot 放进同一局。席位仅处理当前会话、当前票据的回复，重选时换票。[单打队列](../../apps/game/bridge/PlayerFeed.cs)与公开观战队列独立。[牌桌](../../apps/game/features/duel/match/)可点手牌、选场位、拖动攻击或用操作列表。悬停手牌可显示快捷操作。拖牌时按 Shift、空格、右键或第二指切换盖放，Esc 取消拖动。独立点击右键时优先收起菜单或处理当前合法选择。

也可在[工坊](../decks/README.md)点「开局」带草稿试战。横屏默认收起检视与行动栏。V 切换斜视或俯视，O 打开总览。两个视角都用 2D，沿用同一张询问票据与勾选顺序。斜视下双方主卡与额外[牌堆](../../apps/game/features/duel/match/deck_stack.gd)朝向桌心，厚度随余量变化。设置可切换卡套。普通阶段保留卡面动作和阶段按钮，特殊询问直接显示待选内容。

- P 打开可用阶段，L 或 I 查看战报，Tab 查卡，E、G、B 分别看我方额外、墓地、除外。Backspace 撤销多选，Enter 提交。
- C 切换连锁策略。按住 A 全部询问，按住 S 跳过可选连锁。自动模式只跳过没有其他选项的可选询问。强制选择仍须处理。
- [发动记录](Protocol/ActivationLedger.cs)由本席公开连锁包确认。按队伍、卡号和效果编号记录，回合变化时清空。尚未细分同名卡实例。显示和数据字段见[卡面与检视](../../docs/CARD_FRAMES.md)。
- [特殊询问](Protocol/PlayerQuestions.cs)处理卡片与连锁排序、逐卡指示物和祭品、素材的数值提示。客户端只提交当前候选编号。协议测试覆盖排序映射、重试、过期票据与隐藏目标，真实对局还需逐种触发。

当前为传统原生 OCGCore 的 2D 自由单打。未接入真人双打、换副、EDO/KCG 核心、逐事件演出确认与剧情结算。自由对战不记故事奖励。
