# EgoPro 总体愿景与系统架构蓝图

> **目标**：基于 **Godot 4.7.2（GDScript 前端渲染）+ .NET 10 / C# 14（纯托管后端）**，深度整合 **`YGOProSharp`**（真实 OCG 决斗引擎 + WindBot AI）与独立上游库 **`EraScript`**（现代 `.ers` 静态检查脚本语言与零 Lua 标准库沙箱），打造 **eraOCG2 × YGOPro** 融合体。

---

## 1. 产品定位：为什么是 `eraOCG2 + YGOPro`？

传统 `eraOCG2`（基于 Emuera）与传统 `YGOPro` 各有明显短板，也恰好高度互补：

| 维度 | 传统 eraOCG2（Emuera） | 传统 YGOPro | **EgoPro 融合目标** |
| :--- | :--- | :--- | :--- |
| **打牌规则** | 简化/魔改文字规则，难以完整承载现代 OCG 连锁与时点 | 完整 `ocgcore` 真规则、全卡池、1v1 / 2v2 Tag Duel | **真 `ocgcore` 规则打牌**，同时通过 `DiyPackageManager` 支持 Era 原创卡与特攻效果 |
| **日常与养成** | 极深的角色数值、日常探索、同居、剧情与“卡牌意境联动” | 几乎没有 RPG/SLG/剧情养成，纯开房打牌 | **完整 Era 世界观循环**：时间推进、地图探索、卡店抽包、角色数值与口上剧情 |
| **脚本与二创** | `.ERB` 语法古老、无 IDE 补全、难以维护 | 仅卡片 `.lua`，无剧情/角色系统 | **`EraScript v1.0`（`.ers`/`.erc`/`.erk`）替代 `.ERB` 与 `*.csv`**：现代 C#/TS + Jai 语法 + 渐进类型推导（`ERA223` 禁泛型体操保可读性）+ 零标准库沙箱 + LSP/DAP/Studio 工具链 |
| **前端表现** | 纯文字行刷新 + 静态小图，表现力受限 | 偏工具化的 3D 棋盘，无 AVG/养成演出 | **Godot 4.7 Forward+ `HD-2D + Voxel` 融合表现**：体素 3D 箱庭世界与立体决斗场 + HD-2D 纸片人/怪兽投影 + 移轴景深光影 + 高清 2D 差分立绘舞台无缝切换 |

### 核心双循环玩法

```mermaid
flowchart LR
    subgraph EraLoop["日常 / 养成循环 (Era Core + EraScript)"]
        A["时间推进 & 世界地图"] --> B["日常互动 / 卡店抽包 / 构筑卡组"]
        B --> C["角色口上 & 支线/主线事件"]
        C --> D["发起决斗 / Tag Force 组队"]
    end

    subgraph DuelLoop["真规则决斗循环 (YGOProSharp + WindBot)"]
        D --> E["注入 Era 卡组 / DIY 卡 / 搭档 AI"]
        E --> F["OCGCore 真实 1v1 / 2v2 决斗"]
        F --> G["实时 OCG 事件 -> EraDuelBridge"]
        G --> H["触发 .ers 意境钩子: 台词 / 差分 / 数值变动"]
        H --> F
    end

    F -->|"战后结算: 胜负 / 奖励 / 捕获 / 好感变化"| A
```

---

## 2. 四层分离总体架构

为了避免 Godot 场景逻辑、OCG 原生内核与 Era 剧本系统互相缠死，EgoPro 采用**严格单向依赖的四层架构**：

```mermaid
graph TB
    subgraph L1["Layer 1: GDScript 前端表现层 (res://frontend/)"]
        UI_ERA["Era 界面<br/>立绘舞台 / 富文本流 / 指令栏 / 属性面板"]
        UI_DUEL["YGO 决斗界面<br/>2D/3D 棋盘 / 手牌 / 连锁 / 决策弹窗"]
        UI_DECK["卡组构筑 & 商店 & 地图 UI"]
        ANIM["Presentation Queue<br/>演出动画队列与背压确认"]
    end

    subgraph L2["Layer 2: Godot C# 桥接层 (EgoPro.GodotBridge)"]
        BRIDGE["BackendBridge (Autoload Node)<br/>主线程事件派发 / GDScript 命令路由"]
    end

    subgraph L3["Layer 3: 纯 C# 14 / .NET 10 后端 (无 Godot 依赖)"]
        APP["EgoPro.Application<br/>用例编排 / 状态切换 / 主循环"]
        ERA["EgoPro.Era<br/>角色数值 / 时间 / 地图 / 经济 / SQLite 存档"]
        SCRIPT["EgoPro.Scripting (封装独立库 EraScript)<br/>C#/TS + Jai 编译器 (Pidgin) + 裸 Lua 沙箱<br/>Roslyn 源生成器 + 多格式本地化"]
        DUEL["EgoPro.Duel<br/>YGOProSharp Server + Core + NativeApi<br/>InMemoryNetworkTransport + WindBot"]
        FUSION["EgoPro.EraDuelBridge<br/>MSG_* 语义翻译 <-> EventBus <-> DIY 卡池注入"]
    end

    subgraph L4["Layer 4: 内容与 Mod 资产层 (content/ & mods/)"]
        OCG_DATA["cards.cdb (只读) + script/ + lflist.conf"]
        DIY_DATA["diy/ (Era 原创卡 .cdb + .lua)"]
        ERS_DATA["config/ & scripts/**/*.ers + ParaTranz JSON"]
        ART_DATA["立绘差分 / 卡图 / 音频 / 主题"]
    end

    L1 <-->|"Signals + Commands (轻 DTO/Dict)"| L2
    L2 <-->|"强类型 C# 接口 + 线程安全队列"| APP
    APP --> ERA
    APP --> SCRIPT
    APP --> DUEL
    APP --> FUSION
    FUSION <--> DUEL
    FUSION <--> SCRIPT
    FUSION <--> ERA
    DUEL --> OCG_DATA
    DUEL --> DIY_DATA
    SCRIPT --> ERS_DATA
    L1 --> ART_DATA
```

---

## 3. 核心模块职责划分

### 3.1 `EgoPro.Era`（Era 仿真与数据后端）
替代传统 Emuera 的全局数组（`FLAG`/`CFLAG`/`ABL`/`TALENT`/`BASE`/`EXP`），但使用**强类型 + 可扩展键值槽位**的现代 C# 领域模型：
- **实体与状态系统**：
  - `CharacterState`：基础体能（体力/精力/精神）、关系维度（好感/信赖/顺从/堕落）、细分状态与素質（Traits/Tags）、装备与持有卡组引用。
  - 保留开放的 `ExtensionValues`（类型化键值表），让 `.ers` 脚本和第三方 Mod 可以自由新增自定义状态，而无需改 C# 源码。
- **时间与世界调度**：`WorldClock`（天数、时段：清晨/上午/午后/傍晚/深夜、星期）、地点节点图、NPC 日程表与偶遇判定。
- **收藏与经济系统**：玩家持有卡库（Card Inventory）、卡组槽位（与 `YGOProSharp.Core.Deck` / `.ydk` 互通）、DP/金钱、卡店抽包池与概率表。
- **三态隔离持久化（SQLite WAL，借鉴 Naninovel 状态分层）**：
  - 严格与只读 `cards.cdb` 物理隔离，并拆分为三个独立状态域：
    1. **`SettingsState`**：音量、语言 `Locale`、字速、决斗倍速、跳过模式；
    2. **`GlobalState`（跨存档永久）**：CG/卡图图鉴解锁（`Unlockables`）、二周目标志、**区间压缩已读记录（`PlayedScriptRegister`）**（支撑“仅快进已读口上，遇未读新差分自动刹停”）；
    3. **`GameState`（单存档槽位）**：天数、角色数值/素質、持有卡库、卡组、世界 Flag，搭配**节点级定容 `StateRollbackStack`**（在每个日常指令/选项/决斗入口自动压入快照，支持安全悔步而不触碰 Lua 协程栈）。
  - 支持多存档槽位、自动存档、版本号与 Schema 迁移。

### 3.2 `EgoPro.Scripting`（接入独立上游库 `EraScript v1.0`，详见 [ERASCRIPT_SPEC.md](ERASCRIPT_SPEC.md)）
用独立上游库 **`EraScript`（`.ers` / `.erc` / `.erk`，现代 C#/TS + Jai + 渐进推导 → 零标准库 Lua 沙箱）** 全面替代 `.ERB` 与 `*.csv`：
- **纯 C# 14 全链路零原生 DLL（多后端可插拔）**：前端采用两段式 `Lexer (ReadOnlySpan<char>)` → `Pidgin`（v3.5.1，双层错误恢复）解析，后端默认采用纯 C# 托管 Lua VM（`LuaCSharp`），亦支持无缝切换 `NuLuaBackend`（原生 Lua 5.4 / Luau 零标准库沙箱），全部标准库与领域 API 由 C# 按 Opt-In 提供。
- **零反射单点真源与协程调度**：通过 `EraScript.Generators`（`[EraModule]`/`[EraGlobal]`/`[EraHostType]`/`[EraSerializable]`）自动转 `snake_case`、剥离 `Async` 并生成 AOT 序列化器；结合 `EraCoroutineScheduler` / `EraFlowController` 实现零 `await` 线性演出。
- **可读性优先与完整创作者工具链**：通过 `@Talk` / `@Duel` 装饰器与 `.erk` 点号表情直呼（`aria.smile: ...`）注册至 `EraHookRegistry`；`ERA223` 禁止自定义 `<T>` 泛型与底层元表体操；内置 `EraVirtualFileSystem`、`EraModLoadOrderResolver`、`EraHotReloadManager`、`EraBundle`、`EraDebugger`+`EraDapSession`，配套 `ers` CLI、`EraScript.Lsp` 与 `EraScript.Studio` 可视化工作台。

### 3.3 `EgoPro.Duel`（基于 `YGOProSharp` 的真实决斗后端）
**不重写 OCG 规则，直接嵌入式复用 `YGOProSharp`**：
- **零端口进程内通信与战争迷雾会话**：使用 `YGOProSharpServerHost.ConnectLocalClient()`（底层 `InMemoryNetworkTransport.CreatePair()` + `YGOClient`）与 **`YGOProSharp.AgentBridge.AgentDuelSession`** 将本地玩家客户端、内置 `YGOProSharp.Server`（房间状态机 + `ocgcore` + `IGame.OnPublicDuelEvent` 公开动作流/LP 曲线）和 `YGOProSharp.WindBot`（5 语种本地化 + 2v2 Tag Force 6 种搭档战术方针）连接在同一进程内：
  - 无需监听本地 TCP 端口，无防火墙弹窗，零网络延迟。
  - 因为底层仍是标准 `CTOS / STOC` 协议流，未来若想加局域网/联机对战，只需把 `InMemoryNetworkTransport` 切换为 Socket/WebSocket 即可，**前端与决斗协议层零重写**。
- **原生 1v1 与 2v2 Tag Force 模式**：直接复用 `YGOProSharp.Server` 的 1v1 / Match / 2v2 Tag Duel 房间模型与 `AgentDuelSession.SyncPartnerTactic`；在 2v2 中，玩家的 Era 好感搭档由独立的 `WindBot` 实例驱动（支持 `balanced`/`aggressive`/`all_in_otk`/`control`/`setup_partner`/`defensive` 战术方针切换与搭档台词）。
- **DIY / `.ypk` 安全审计导入与无锁热重载**：复用 `YGOProSharp.Core.DiyPackageManager`（支持 `.ypk`/`.zip` 安全审计、预览、原子导入导出与 `CardSandboxRunner` 沙盒试跑）以及 `ReloadableCardRepository` / `ReloadableScriptProvider`（`CoreServer.ReloadAssets()`），并与 BYOD 外部数据目录（如本机 `MDPro3`）只读叠加加载。

### 3.4 `EgoPro.EraDuelBridge`（eraOCG2 灵魂融合层）
这是将两个原本独立的引擎变成“结合体”的关键中枢，负责 **决斗前注入 → 决斗中联动 → 决斗后回写** 三段闭环：

1. **决斗前（Pre-Duel Setup）**：
   - 从 `EgoPro.Era` 读取对手/搭档的角色信息、卡组、好感度、当前状态修正（如疲惫导致初始 LP 变化、特定剧情强制起手/场地或特殊规则）。
   - 生成 `DuelLaunchContext`，启动 `YGOProSharp` 本地局并挂载对应 `WindBot` AI 与 `DIY` 卡包。
2. **决斗中（In-Duel Semantic Bridge）**：
   - 订阅本地玩家视角合法可见的 `STOC` / `OCGCore MSG_*` 事件流（通过语义解析器 `DuelSemanticExtractor`），将其翻译为高层 Era 领域事件：
     - 怪兽召唤/特召（`duel.summon`）：匹配卡号 → 实体化怪兽角色登场台词与立绘。
     - 控制权转移（`duel.control_changed`，如控制权夺取类效果）：触发被夺取怪兽/原主人的意境判定，实时派发 Era 数值变动与特写对话。
     - 装备/封锁/破坏/LP 归零等关键节点：按卡号或标签路由到 `EventBus`，执行对应 `.ers` 钩子。
   - **关键设计约束**：
     - 默认保持 `ocgcore` 的规则完整性，不随意篡改内核私有内存；需要改变规则本身的 Era 效果，通过 **DIY 卡的合法 Lua 脚本（`ocgcore` 脚本侧）** 实现；需要触发数值/剧情/立绘演出的，通过 **`EraDuelBridge` → `EventBus`** 实现。
3. **决斗后（Post-Duel Settlement）**：
   - 汇总整场决斗统计（胜负、剩余 LP、回合数、触发过的 Era 事件清单、特定怪兽出场/被控次数）。
   - 回写 `EgoPro.Era`（奖励 DP、解锁新卡/卡包、推进剧情 Flag、更新角色好感/数值、生成回放元数据），触发战后 `.ers` 结算剧情，然后通知前端切回 Era 界面。

### 3.5 GDScript 前端表现层（`res://frontend/` — **HD-2D + Voxel**，详见 [ART_STYLE_HD2D_VOXEL.md](ART_STYLE_HD2D_VOXEL.md)）
前端坚持 **“哑视图 + 强演出”（Dumb View, Rich Presentation）** 原则，整体美术与渲染风格锁定为 **HD-2D + Voxel**（Godot 4.7 Forward+ 实时光影、移轴景深 DoF、辉光、`PhantomCamera3D` 运镜）：
- **三大场景态（共享同一套 HD-2D + Voxel 渲染管线）**：
  1. `EraWorldStage` / `EraDialogueStage`（体素箱庭探索 & 口上剧情态）：Voxel 3D 街道/卡店/房间箱庭 + 2D 像素 `Sprite3D` 纸片角色（带真实阴影与昼夜光影）；进入口上对话时镜头平滑推近并景深虚化实景背景，叠加高清 2D 差分立绘舞台、富文本文字流与指令选项。
  2. `DuelStage`（HD-2D + Voxel 立体决斗态）：3D 体素决斗场台座 + 格位上方 HD-2D 怪兽立体纸片/卡图投影 + 扇形手牌/连锁提示/卡片详情面板，外加 **Era 联动浮窗**（决斗中怪兽/对手差分立绘冒泡台词与状态条实时跳动）。
  3. `DeckAndShopStage`（卡组构筑与卡店态）：在体素卡店实景背景下叠加卡片检索/筛选、拖拽组卡、`.ydk` 导入导出与立体开包演出。
- **双模式兼容**：
  - 决斗动画支持「标准演出 / 快速跳过」，Era 剧情支持「自动阅读 / 快进 / 日志回看」。

---

## 4. 关键架构决策（ADR 摘要）

| 编号 | 决策主题 | 选定方案 | 核心理由 |
| :--- | :--- | :--- | :--- |
| **ADR-01** | 前端与后端语言边界 | **GDScript 负责全部 UI/渲染，C# 负责全部业务/规则/脚本/存储** | 发挥 GDScript 在 Godot 场景树、Tween、Shader、热重载 UI 上的极高迭代效率，同时让 C# 后端彻底解耦 Godot，直接复用 `YGOProSharp` 与 `EraScript` 并支持纯 `dotnet test` |
| **ADR-02** | 单机决斗通信方式 | **`InMemoryNetworkTransport` 进程内通信** | 零端口占用、零网络延迟，且完整保留 `CTOS/STOC` 协议边界，天然兼容 `WindBot` 与未来联机扩展 |
| **ADR-03** | Era 内容与配置脚本语言 | **独立上游库 `EraScript`（`.ers`，现代 C#/TS + Jai + 渐进推导/泛型 → 零标准库 Lua，纯 C# 14 实现）** | 语法现代易写、免 Node.js 与 C++ 编译器 DLL，基于纯 C# `LuaCSharp` 裸机实现零 `await` 线性演出，并借助自有 AST 与 Roslyn 源生成器原生驱动编译期校验、工作台构建与多格式本地化（详见 [ERASCRIPT_SPEC.md](ERASCRIPT_SPEC.md)） |
| **ADR-04** | Era 效果实现分层 | **规则改写走 DIY 卡 Lua；数值/口上/剧情联动走 `EraDuelBridge` + `.ers`** | 绝不魔改 `ocgcore` C++ 内核源码，保持与上游 YGOPro 卡池和脚本生态长期兼容 |
| **ADR-05** | 数据持久化隔离 | **`cards.cdb` 只读 + 玩家存档独立 SQLite WAL** | 防止卡库更新覆盖玩家存档，同时遵守 `YGOProSharp` 的双库隔离架构铁律 |
| **ADR-06** | 美术风格与渲染管线 | **HD-2D + Voxel（Godot 4.7 Forward+ + `PhantomCamera3D` + Jolt）** | 体素 3D 箱庭/决斗场配合 2D 纸片人/立绘与现代实时光影、移轴景深，兼具高辨识度美学、三态无缝统一与极低的社区 Mod 资产制作门槛（详见 [ART_STYLE_HD2D_VOXEL.md](ART_STYLE_HD2D_VOXEL.md)） |
| **ADR-07** | Mod 与外部脚本加载架构 | **逻辑 Key + VFS 覆盖层 + 运行时外部直读（`.glb`/`.png`/`.ogg`）+ `EraScript` 零内置库沙箱** | 从 M0 起消除 `res://` 硬编码与 `.pck` 门槛，外部 `.erc`/`.erk`/`.ers`/DIY 卡包与体素/立绘资产即插即用，配合 `EraSandboxLimits` 与单 Mod 故障隔离保障安全与不坏档（详见 [MOD_AND_EXTERNAL_SCRIPTS.md](MOD_AND_EXTERNAL_SCRIPTS.md)） |
| **ADR-08** | 版权与法律合规边界 | **零科乐美（Konami）素材 + 100% 原创演示内容 + BYOD 外部数据包** | 仓库与发行包不内置任何受版权保护的官方 `cards.cdb`、卡图、卡片脚本、角色名或商标，彻底规避律师函/DMCA 风险；内置演示仅使用原创角色与原创卡号段（`90000001+`） |
