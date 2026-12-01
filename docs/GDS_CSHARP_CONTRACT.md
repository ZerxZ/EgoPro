# GDScript 前端 ↔ C# 后端通信契约与边界规范

本文档定义 EgoPro 中 **GDScript（表现层）** 与 **C#（业务后端）** 之间的唯一通信协议、线程安全模型、演出队列背压机制以及数据结构约定。

---

## 1. 职责边界矩阵（一目了然）

| 功能点 | 归属层 | 说明 |
| :--- | :--- | :--- |
| 场景切换动画、UI 排版、主题换肤、字体与缩放 | **GDScript** | 纯视觉与交互，可随时在 Godot 编辑器热调 |
| 决斗盘布局、卡图异步加载与缓存、出牌/连锁/攻击 Tween 动画 | **GDScript** | 仅消费后端下发的演出指令，不计算攻防或连锁合法性 |
| 角色立绘差分切换、口上打字机效果、BGM/SE 播放 | **GDScript** | 按后端给出的 `portrait_id / expression / text / choice_list` 渲染 |
| Era 角色数值计算、时间流逝、事件条件判定、好感/状态公式 | **C# 后端** | 权威状态源（Single Source of Truth） |
| `.ers` 脚本编译、沙箱执行、热重载与 `EraHookRegistry` 派发 | **C# 后端** | 由 `EgoPro.Scripting` 封装独立上游库 `EraScript` |
| OCG 决斗状态机、合法操作计算、`ocgcore` 与 `WindBot` 驱动 | **C# 后端** | 由 `EgoPro.Duel` 封装 `YGOProSharp` |
| 存档读写（SQLite）、卡库查询（`cards.cdb`）、卡组 `.ydk` 校验 | **C# 后端** | 前端仅通过查询命令拿到只读分页结果 DTO |

---

## 2. 桥接入口设计：`BackendBridge`（Godot C# Autoload）

项目中只暴露**一个**全局 Autoload 单例 `BackendBridge`（位于 `res://bridge/BackendBridge.cs`），作为 GDScript 访问 C# 后端的唯一出入口。

### 2.1 线程安全模型（强制规范）

`YGOProSharp.Server`、`InMemoryNetworkTransport` 与 `WindBot` 运行在 .NET 后台线程池，而 Godot 场景树只能由主线程访问。

```mermaid
sequenceDiagram
    participant BG as C# 后台线程 (Duel / Era / WindBot)
    participant Q as ConcurrentQueue (线程安全事件队列)
    participant Bridge as BackendBridge (_Process 主线程)
    participant GDS as GDScript 前端 (UI / 演出队列)

    BG->>Q: Enqueue(UiEvent)
    Note over Bridge: 每帧 _Process 按预算出队
    Bridge->>Q: TryDequeue()
    Bridge->>GDS: EmitSignal(EventType, payloadDict)
    GDS->>GDS: 加入 PresentationQueue 播放动画/文字
    GDS->>Bridge: dispatch_command(cmdType, payloadDict)
    Bridge->>BG: 投递到后端 Command Channel (异步处理)
```

**铁律**：
1. 后台线程**严禁**直接调用任何 Godot `Node` API 或直接 `EmitSignal`。
2. `BackendBridge._Process` 在主线程中消费 `ConcurrentQueue`，统一 `EmitSignal` 给 GDScript。
3. GDScript 调用 C# 命令方法后**立即返回**（非阻塞），结果通过后续信号异步回推，避免卡死渲染帧。

---

## 3. 下行事件通道（C# → GDScript）

所有下行事件统一分为 **4 条主信号**（避免信号爆炸，同时保持职责清晰）：

### 3.1 `era_view_updated(event_type: String, payload: Dictionary)`
用于驱动 Era 日常/养成/剧情界面：
- `text_block`：追加一段富文本（支持 BBCode 风格语义标记、发言者、颜色、是否清屏）。
- `choices_presented`：下发当前可点击指令/选项列表（`[{id, label, category, enabled, disabled_reason, badge}]`）。
- `stage_updated`：更新背景图、立绘槽位与表情差分（`{bg, portraits: [{slot, chara_id, pose, expr, highlight}]}`）。
- `hud_updated`：刷新顶部时间/金钱/地点与侧边角色核心状态条（体力、精力、好感等快照）。
- `era_effect_toast`：在任意界面（含决斗中！）弹出 Era 数值变动气泡（例如：`艾莉娅 好感 +3 / 信赖 +1`）。

### 3.2 `duel_presentation_emitted(seq_id: int, event_type: String, payload: Dictionary)`
用于驱动决斗盘原子演出（后端已把底层二进制 `MSG_*` 翻译为前端可直接演出的语义事件）：
- `duel_started`：双方基本信息、初始 LP、卡组数量、是否 2v2 Tag Duel。
- `phase_changed` / `turn_changed`：回合与阶段切换横幅。
- `card_moved`：卡片从某区域移动到某区域（抽卡、召唤、送墓、除外、**控制权转移**），含卡号、位置、表里表示。
- `chain_solving` / `chain_added`：连锁动画与效果发动高亮。
- `lp_changed` / `battle_attack`：伤害/回复数值飘字与攻击连线动画。
- `era_duel_cutin`：**Era 融合专属演出**——决斗中触发 `.ers` 钩子时插入的立绘特写 + 台词 + 状态反馈，按 `seq_id` 顺序与打牌动画自然衔接！
- `duel_ended`：胜负结果与战后结算摘要。

### 3.3 `duel_prompt_requested(prompt_id: int, prompt_type: String, payload: Dictionary)`
当 `ocgcore` 等待玩家做决策时下发（前端弹出对应交互，玩家选择后通过上行命令回传）：
- `select_idle_cmd`（主要阶段操作：召唤/盖放/发动/进战阶/结束）
- `select_battle_cmd`（战斗阶段：宣言攻击/发动/进 M2）
- `select_card` / `select_tribute` / `select_place` / `select_position`
- `select_chain` / `select_effect_yn` / `select_yesno` / `select_option`
- `select_rps` / `select_tp`（猜拳与先后攻）

### 3.4 `system_event_emitted(event_type: String, payload: Dictionary)`
- `scene_transition`：请求前端在 `EraStage` / `DuelStage` / `DeckAndShopStage` / `TitleStage` 之间切换。
- `card_query_result`：卡库搜索/卡组校验结果回传。
- `save_list_result`：存档槽位列表与读档状态。
- `script_error`：`EraScript` 编译或运行期报错（含 `.ers` 文件名与精确行号，用于前端调试浮窗展示）。

---

## 4. 上行命令通道（GDScript → C#）

GDScript 仅通过极少量统一命令入口通知后端：

| 方法签名（Godot C# 暴露给 GDS） | 用途 | 示例 Payload |
| :--- | :--- | :--- |
| `dispatch_era_command(cmd_id: String, args: Dictionary)` | 点击 Era 指令按钮、选择剧情分支、移动地图、推进时段 | `{"choice_id": "talk_01", "target_chara": 2001}` |
| `submit_duel_response(prompt_id: int, response: Dictionary)` | 回传玩家对 `duel_prompt_requested` 的操作选择 | `{"action": "summon", "index": 2}` |
| `ack_duel_presentation(seq_id: int)` | **演出队列背压确认**（告知后端或本地缓冲：该演出帧已播完） | `seq_id` |
| `dispatch_deck_shop_command(action: String, args: Dictionary)` | 查卡、保存/校验卡组、导入导出 `.ydk`、抽卡包 | `{"keyword": "闪刀", "page": 1}` |
| `dispatch_system_command(action: String, args: Dictionary)` | 新游戏、存/读档、启动测试决斗、热重载 `.ers` 脚本 | `{"slot": 1}` |

---

## 5. 演出队列、并行轨道与背压控制（解决“打牌动画糊成一团”）

**痛点**：`ocgcore` 配合 `InMemoryNetworkTransport` 跑一连串连锁和抽卡只需要几毫秒，如果前端收到信号立刻改画面，玩家什么都看不清，而且决斗中的 Era 台词弹窗会瞬间被后续消息冲掉；同时在 Era 剧情里，立绘淡入/震屏与打字机又常需要并行播放。

**解决方案（Frontend Presentation Queue + 借鉴 Naninovel `ScriptTrack` 机制）**：
1. 后端持续产出带递增 `seq_id` 的原子演出事件，推送给前端的 `PresentationQueue`。
2. **并行与同步（`wait: false` + `sync`）**：
   - 演出事件可携带 `wait: false`（如立绘移动、震屏、BGM 渐变），前端启动后不阻塞后续出字；
   - 遇到 `sync` 事件或 `duel_prompt_requested` 时，等待前置未完成动画全部收口再弹出玩家决策。
3. **连点即完成（`CompleteOnContinue`）**：
   - 玩家在打字机或立绘过渡动画播放中途点击鼠标时，当前动画立刻跳到终态（不吞点击、不卡输入），再点一次才进入下一句/下一帧。
4. **原子转场（`trans`）与归一化站位**：
   - 换场指令（清场 + 切背景 + 切天气）由前端在离屏状态合批后通过一次 Shader 转场完成，避免多指令逐帧闪烁；
   - 立绘站位统一使用语义槽位或百分比 `0..100` + `look: "left"|"right"`，严禁跨层传递硬编码像素坐标。
5. **句内节奏标签解析**：
   - 前端文本演出器原生解析 `[-]`（句中停顿）、`[>]`（句末不停顿无缝接选项）、`[shake]`、`[se <name>]`、`[speed <mul>]`，确保剧情节奏与多语言本地化完美兼容。
6. 提供前端倍速/已读快进开关（`1x / 2x / Instant` + 基于 `PlayedScriptRegister` 的**仅跳过已读口上**），且 `era_duel_cutin` 可配置为「自动淡出」或「关键剧情需点击继续」。

---

## 6. 跨语言数据约定与性能守则

1. **禁止跨边界传递复杂 C# 领域对象**：所有跨 GDScript/C# 边界的数据均使用扁平 `Godot.Collections.Dictionary` / `Godot.Collections.Array` 或只读 JSON 字符串（大数据查询如全量卡表分页时优先单次序列化）。
2. **卡图与立绘按 ID 惰性加载**：后端只传 `card_code: int` 或 `portrait_key: String`，绝不把图片字节数组经信号来回拷贝；GDScript 侧维护 LRU 纹理缓存。
3. **版本化契约**：每条事件与命令的字段名统一使用 `snake_case`，与 `EraScript` 导出风格和 GDScript 习惯保持 100% 一致，减少心智切换成本。
