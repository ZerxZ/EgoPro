# 双打与 AI 观战停顿定位

当画面停在电脑回合时，先确认哪位决斗者收到了询问，再检查该席位是否把回复送进房间，最后核对前端演出。连锁可以询问非回合方，猜拳可以同时等待两人。回合归属不能单独用来判断等待对象。

只检查 YGOPro 原生核心时，使用[原创预组的单打和四 AI 双打回归](ORIGINAL_DECKS.md#卡手与停顿)。用 `EGOPRO_AI_SAMPLES` 控制同一组对阵的次数。本文后面的 `EGOPRO_DUEL_CYCLES` 控制跨核心双打回归，两者互相独立。

## 在游戏中查看

Godot 主线程约每秒检查一次当前对局。查看 Godot 输出或运行日志，搜索以下标记。

| 标记 | 含义 | 下一步 |
|---|---|---|
| `[duel.progress]` | 某个自动席位、询问派发、断线或房间等待已持续 12 秒 | 找 `wait` 和对应的 `#席位`，对照最近一次回复 |
| `[duel.playback]` | 演出已有 12 秒未推进确认序号 | 先检查是否主动暂停、检视卡牌、进入剧情或打开了卡组编辑器 |

同一局同一种持续等待仅提示一次。恢复后再次停顿会重新提示。计时采用单调时钟。阈值只用于诊断，不会替决斗者作答、切换核心、断开连接、补发命令或决定胜负。演出延迟只输出信息，房间停顿才发出警告。

在 GDScript 调试代码中可调用 `BackendBridge.get_duel_diagnostics()` 获取单行记录，无当前会话时返回空字符串。在纯 C# 测试中调用 `service.GetDuelProgress()` 获取同一次取样的各席位快照，停止会话后返回 `null`。读取快照不需要取得房间锁。

以下为简化示例。

```text
engine=edo spectator=True state=InDuel turn=8 wait=windbot age=12300ms
prompt=0 after=0 ack=71/71 playbackIdle=0ms lastReply=#0@12500ms stale=0
seats[req/res/retry] #0/windbot=None@0ms(10/10/0) #1/windbot=None@0ms(8/8/0) #2/windbot=Action@12300ms(9/8/0) #3/windbot=None@0ms(7/7/0)
```

这里第 2 号席位已收到第 9 次询问，只交付过 8 次对应回复。演出已确认到最新序号。优先排查该席位的 WindBot 决策与传输。

## 读懂同一局里的进度

- `session` 是本局随机 ID。只在同一 ID 内比较两次取样。`engine` 是实际启动的核心。`state` 与 `turn` 来自本地客户端最近一次观察。
- `#0` 到 `#3` 按入座顺序固定。双打时前两位同队，后两位同队。猜先换边与搭档轮换均不会改变该编号。观众不占席位，四人观战中的 `#0` 也由 WindBot 控制。
- 每席记录角色、未完成询问及等待毫秒数、询问次数、匹配回复次数和重试次数。`Hand` 为猜拳，`TurnOrder` 为选先后攻，`SideDeck` 为换备，局内各种选择统一显示 `Action`。`None` 表示没有已识别的待答询问。
- `lastReply` 是最近一次匹配回复抵达房间端时的席位及距今毫秒数。`#-1` 表示尚无匹配回复。抵达传输端之后仍可能被规则核心驳回。观察 `retry` 计数可发现重复尝试。
- `prompt` 是发给本地决斗者的询问编号，零表示没有已派发的本地询问。`stale` 记录本局提交或自动操作入口拒绝的过期会话和询问。旧局点击不得改变新局的询问。
- `ack` 为当前局已确认的演出序号与最后入队的演出序号，二者都是宿主序号，不能当作动画帧数。`after` 是本地询问入队前的演出序号。`playbackIdle` 只在存在未确认演出时计时。旧局、重复、倒退及超前的确认均不推进本局演出进度。

| `wait` | 诊断方向 |
|---|---|
| `windbot` 或 `dummy` | 自动席位已收到询问，仍在等待相应类型的回复。多席同时等待时取最久的一席，各席明细独立保留 |
| `dispatch` | 本地席位已收包，尚未向界面派发询问或自动回复。检查 AgentBridge、自动连锁及监控循环 |
| `presentation` | 已派发本地询问，确认序号尚未达到 `after`。检查演出队列、暂停与剧情状态 |
| `local` 或 `side_deck` | 正常等待手动操作或换备，不按房间超时报警 |
| `room` | 未见正在等待的已识别询问。若最近已有回复，检查房间处理、规则核心和下一条消息派发 |
| `disconnected` | 客户端或某席已断开。结合结束事件与胜负原因排查 |
| `ended` | 本地观察到对局已结束。演出仍可能未追上。正常收尾时各席出现 `[closed]` 属于预期 |

开始建房尚未完成时没有已发布的会话，检查 `duel_start_failed`。若 Godot 主线程本身停止运行，定时日志也会停止。未识别的新协议询问可能暂时显示为 `room`。这些记录用于缩小排查范围，无法单独证明哪段逻辑发生死锁。

## 隔离复测

在仓库根目录使用 PowerShell。四核心依赖见[核心适配](OCG_CORES.md)。下列命令在项目内保留一个独立临时工程，结束后恢复原有环境变量。

```powershell
$previousProject = $env:EGOPRO_PROJECT_DIR
$previousCycles = $env:EGOPRO_DUEL_CYCLES
$work = New-Item -ItemType Directory -Path (Join-Path '.external' ('duel-lab-' + [Guid]::NewGuid().ToString('N')))
try {
    foreach ($item in @('egopro.project.json', 'data', 'scripts', 'localization')) {
        Copy-Item -LiteralPath $item -Recurse -Destination $work.FullName
    }
    $env:EGOPRO_PROJECT_DIR = $work.FullName
    $env:EGOPRO_DUEL_CYCLES = '3'
    dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj -m:1 --filter 'FullyQualifiedName~DuelProgress|FullyQualifiedName~DuelPromptRecovery|FullyQualifiedName~LocalDuelWire' --logger 'console;verbosity=detailed'
}
finally {
    $env:EGOPRO_PROJECT_DIR = $previousProject
    $env:EGOPRO_DUEL_CYCLES = $previousCycles
}
```

[连续观战测试](../backend/EgoPro.Backend.Tests/DuelProgressSpectatorTests.cs)用同一宿主依次启动 `native`、`ego_ocg`、`edo`、`kcg`。默认一轮，允许 1 到 20 轮。三轮共 12 局。每局使用内置原创卡组，实际运行四个 WindBot，检查每个席位都有匹配回复、观众不收到操作询问、确认顺序单调、重开后拒绝旧确认，以及正常终局。每局最多等待 60 秒，遇到 12 秒无进展会带上诊断快照失败。

[可控时钟测试](../backend/EgoPro.Backend.Tests/DuelProgressTests.cs)单独模拟缺失回复、并发猜拳、心跳、主动等待、重试、过期确认和观战演出落后。完整单打与人类搭档双打另见[对局测试](../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs)。纯后端测试主动确认已消费的事件。

## 在 Godot 里重开并暂停观战

[观战场景测试](../tools/duel_diagnostics_smoke.gd)通过正式路由启动双打。第一局收到演出后立即中断，按观战重开入口开始新局。新局主动暂停 14 秒，随后恢复、加速、关闭翻牌提示，等待真实演出队列与终局确认。此时出现一次 `[duel.playback]` 属于预期。测试不伪造回复和演出确认。它验证场景和 HUD 操作，不覆盖触控坐标。

先构建 `dotnet build EgoPro.csproj`，然后沿用上一段创建的 `$work`。下例假设 `godot` 指向项目指定的 Godot .NET 版本。

```powershell
$previousProject = $env:EGOPRO_PROJECT_DIR
try {
    $env:EGOPRO_PROJECT_DIR = $work.FullName
    New-Item -ItemType File -Path (Join-Path $work.FullName '.duel-lab') -Force | Out-Null
    godot --path . --max-fps 40 --audio-driver Dummy --resolution 1600x900 --quit-after 4400 -s res://tools/duel_diagnostics_smoke.gd
}
finally {
    $env:EGOPRO_PROJECT_DIR = $previousProject
}
```

输出必须含 `Duel diagnostics UI smoke OK`，且终局的 `ack` 两个序号相等。将 `-- mixed` 追加到命令末尾可以把第二局改为本地决斗者和搭档对战两名 AI，跳过暂停步骤，由正式 HUD 的单步代打逐次提交本地询问，输出的 `actions` 必须大于零。

使用 `--headless` 可检查无窗口流程。需要检查实际画面时，在带渲染的测试进程中设置环境变量 `EGOPRO_CAPTURE_TAG=1`，最多保存 12 张 `tag-*.png` 到该临时工程。

## 数据边界

[传输观测](../backend/EgoPro.Backend/Duel/Diagnostics/DuelSeatTransport.cs)保留原生内存传输类型，仅识别当前局两端的协议头。[计数器](../backend/EgoPro.Backend/Duel/Diagnostics/DuelProgressTracker.cs)只维护固定数量席位的状态和时间，不缓存原包、候选、手牌、卡号、卡组、姓名、文件路径或聊天文本。排查时分享对应的诊断行即可，无须上传存档或完整日志。
