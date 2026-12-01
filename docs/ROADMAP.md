# EgoPro 分阶段开发路线图（M0 → M6）

本路线图坚持 **“先跑通垂直切片，再横向扩内容”** 原则：每个里程碑都有清晰的端到端可验收产物，避免陷入“写了几个月框架却打不了一局牌、跑不了一段剧情”的泥潭。

---

## 总览时间线

```mermaid
flowchart LR
    M0["M0: 地基与跨库冒烟<br/>(Runtime + Bridge)"] --> M1["M1: 最小可玩决斗切片<br/>(YGOPro 1v1 + WindBot)"]
    M1 --> M2["M2: Era 核心与 EraScript<br/>(养成循环 + .ers 沙箱剧本)"]
    M2 --> M3["M3: 灵魂融合切片<br/>(EraDuelBridge + DIY 卡)"]
    M3 --> M4["M4: 完整游戏循环<br/>(卡店 / 构筑 / 地图 / 2v2)"]
    M4 --> M5["M5: Mod 生态与工具链<br/>(EraScript LSP + 热重载 + 规范)"]
    M5 --> M6["M6: 演出打磨与发布<br/>(3D/特效/打包/4.8 评估)"]
```

> **独立上游库状态**：`EraScript`（`v1.0.0`：`.ers`/`.erc`/`.erk` 三态编译器、Roslyn 源生成器、`LuaCSharp`/`NuLua` 多后端、`EraWorkspace`、`EraVirtualFileSystem`、`EraModLoadOrderResolver`、`EraHotReloadManager`、`EraBundle`、`EraDebugger`+`EraDapSession`、`ers` CLI、`EraScript.Lsp` 与 `EraScript.Studio`）已在独立仓库就绪。EgoPro 仅单向引用其核心库，不向 `EraScript` 渗入游戏业务。

---

## M0：工程地基与跨库共存验证（风险清零期）

**目标**：在不写任何复杂业务的前提下，提前消灭所有环境、运行时和原生库隐患。

- **核心任务**：
  1. 建立 `backend/` 纯 C# 解决方案结构，单向引用独立上游库 **`EraScript`**（`EraScript` + `EraScript.Generators` + `EraScript.Runtime`，`v1.0.0` 已就绪）与 **`YGOProSharp`** 所需子项目（含 `AgentBridge`）。
  2. 验证 **Godot 4.7.2 + .NET 10** 实机 F5 运行兼容性（若 4.7.2 编辑器宿主的 `.NET 8` 出现加载冲突，立即按 [INTEGRATION_GUIDE.md](INTEGRATION_GUIDE.md) 锁定落地方案）。
  3. 验证 `ocgcore.dll` 与纯托管 Lua 沙箱在同一 Godot 进程中并发加载与释放无崩溃、零原生符号冲突。
  4. 搭建极简 `BackendBridge`（C# Autoload）+ GDScript 测试场景，跑通「GDS 发命令 → 后台线程处理 → 主线程队列回调信号」闭环；同步落地最小 **`ModManager` + `AssetOverlayRegistry`（VFS 逻辑 Key 覆盖层）** 骨架，从第一天起支持外部 `mods/` 目录发现、外部脚本加载与运行时直读 `.glb`/`.png`（详见 [MOD_AND_EXTERNAL_SCRIPTS.md](MOD_AND_EXTERNAL_SCRIPTS.md)）。
  5. 接通 `AppLog` 到 Godot 输出面板与本地日志文件。
- **验收标准（DoD）**：
  - 在 Godot 4.7.2 点击运行，界面按钮能同时触发「查询 `cards.cdb` 一张卡信息」与「在裸 Lua 沙箱中执行一段最小 `EraScript` 表达式并回显结果」，退出时零内存/句柄报错。

---

## M1：最小可玩决斗切片（YGOPro 垂直闭环）

**目标**：在 Godot GDScript 前端里，和 `WindBot` 打完一局**完整且符合真实 OCG 规则**的 1v1 决斗。

- **核心任务**：
  1. 在 `EgoPro.Duel` 中通过 `YGOProSharpServerHost.ConnectLocalClient()`（底层 `InMemoryNetworkTransport.CreatePair()` + `YGOClient`）启动进程内 `YGOProSharp.Server` + 玩家 `AgentDuelSession` + `WindBot` 对手，并支持 BYOD 外部数据目录（如本机 `MDPro3`）自动只读挂载与原创卡组兜底。
  2. 实现 `DuelSemanticExtractor`，把核心 `MSG_*`（开局、抽卡、阶段、召唤/移动、攻宣、LP 变化、连锁、常见 `SELECT_*` 决策）翻译为契约定义的原子事件。
  3. GDScript 实现**白盒 HD-2D + Voxel 立体决斗盘**（体素格位台座 + `Sprite3D` 卡面/怪兽立绘投影 + `PhantomCamera3D` 斜俯视镜头）：双方 LP、手牌区、怪兽/魔陷区、墓地/除外计数、卡片详情侧栏、通用决策弹窗（召唤/发动/选卡/选格子/选表示形式）。
  4. 落地前端 `PresentationQueue`（基础顺序播放与倍速控制）。
- **验收标准（DoD）**：
  - 使用两套标准 `.ydk` 卡组，从猜拳、先后攻选择、主阶展开、连锁处理、战斗伤害直到一方 LP 归零结算，全程零死锁、零卡提示。
  - 纯 C# 后端无头测试（`EgoPro.Backend.Tests`）可自动跑完一局 `WindBot vs WindBot` 回归测试。

---

## M2：Era 核心仿真与 `EraScript` 剧本引擎闭环

**目标**：建立现代化的 Emuera 替代体验，跑通完整的「日常养成 + `.ers` 剧本驱动 + 三态存读档」循环。

- **核心任务**：
  1. 构建 `EgoPro.Era` 领域模型：世界时钟（日/时段）、角色数值与素質/扩展槽位、行动点、地点与事件状态。
  2. 建立独立 SQLite WAL 存档库（严格与 `cards.cdb` 物理隔离），落地 **三态分层（`SettingsState` / `GlobalState` 含区间已读记录 `PlayedScriptRegister` / `GameState` 含节点级 `StateRollbackStack`）** 与多槽位存/读档。
  3. 接入并扩展独立上游库 **`EraScript`（`.ers`）**（语言规范见 [ERASCRIPT_SPEC.md](ERASCRIPT_SPEC.md)，上游库演进见 [`EraScript/docs/ROADMAP.md`](../../EraScript/docs/ROADMAP.md)）：
     - 复用 `EraScript v1.0.0` 的两段式 `Lexer → Pidgin Parser`、渐进类型推导（`ERA223` 可读性守卫）、`EraWorkspace`、Roslyn `[EraModule]`/`[EraHostType]`/`[EraSerializable]` 零反射绑定与零 Lua 标准库 `LuaCSharp` 沙箱；
     - 在 `EgoPro.Era` 侧通过 `[EraModule]` / `[EraHostType]` 注入游戏专属宿主 API：线性直写演出原语（`aria.smile("...")` 表情直呼、`[-]`/`[>]`/`[shake]` 句内标签、`trans` 原子转场、`ask`（`when`/`lock`）与 `start_duel`）与分层口上优先级回退；
     - 落地统一配置加载器与 `ConfigValidator`（全面取代全部 Era CSV，支持 8 项零样板自动绑定）以及 `I18nService`（复用 `EraScript` 的 `LocalizationCodec` 原生直读 **ParaTranz JSON / `.po` / `.csv` / `.tsv` / Godot `.csv`**，存档只存语言无关 Key）。
  4. GDScript 实现 `EraWorldStage` + `EraDialogueStage`（白盒 Voxel 3D 房间/卡店箱庭 + 2D 像素 `Sprite3D` 角色 + `PhantomCamera3D` 推近景深虚化 + 高清 2D 差分立绘舞台、富文本文字流、分页指令按钮栏、角色状态面板、存档弹窗）。
- **验收标准（DoD）**：
  - 用 `.ers` 编写 1 个示例角色（含立绘差分、日常互动指令、好感突破事件），玩家可在界面完成「互动 → 数值变化 → 触发口上剧情 → 推进时段/日期 → 存档 → 重启读档完全恢复」。
  - 故意在 `.ers` 里写语法/类型/运行错误时，前端能弹出精确到 `.ers` 行号的错误提示且游戏不崩溃。

---

## M3：灵魂融合——`EraDuelBridge` 双向联动切片（核心里程碑）

**目标**：真正实现 **eraOCG2 + YGOPro 结合体** 的核心卖点：打真规则的牌，同时实时触发 Era 意境、台词与数值结算！

- **核心任务**：
  1. 落地 `EgoPro.EraDuelBridge`：
     - **战前**：由 Era 场景（如日常对话中“发起决斗”）传入对手角色、卡组、好感与状态参数，无缝切入 `DuelStage`。
     - **战中**：当 `ocgcore` 触发特定事件（例如召唤指定关联角色卡、发动控制权转移效果、装备特定魔法、怪兽被破坏或直接攻击）时，路由到 `EraHookRegistry` / `EraEventBus`。
     - **战后**：收集整局统计与触发记录，自动切回 `EraStage` 并运行战后 `.ers` 结算剧情与数值/奖励回写。
  2. GDScript 在 `DuelStage` 叠加 **Era 联动浮窗**（`era_duel_cutin`：立绘特写 + 台词 + `era_effect_toast` 数值变动气泡），接入 `PresentationQueue` 保证演出顺滑不重叠。
  3. 通过 `YGOProSharp.Core.DiyPackageManager` 制作并热加载第一批 **Era 原创示例卡**（`.cdb` + 合法 `ocgcore` `.lua` + 联动 `.ers` 钩子）。
- **验收标准（DoD）**：
  - 完整演示一段招牌链路：日常触发决斗 → 召唤看板娘怪兽触发登场口上 → 发动控制权夺取/Era 原创卡触发实时差分立绘与好感/状态结算 → 决斗结束回写角色状态与奖励并解锁新剧情。

---

## M4：完整游戏循环——构筑、卡店、地图与 2v2 Tag Force

**目标**：从“核心玩法原型”升级为“可长期游玩的游戏框架”。

- **核心任务**：
  1. **卡组构筑器 & 卡库系统**：对接 `SqliteCardDatabaseManager` 实现多条件检索（字段、星级、属性、种族、DIY 标签）、只允许使用玩家已收集卡片（可切换全卡自由模式）、`.ydk` 导入导出。
  2. **卡店与经济循环**：DP 货币、分系列主题卡包（用 `.ers` 配置卡包池与保底规则）、开包演出。
  3. **世界地图与 NPC 日程**：多地点移动、不同时段刷新不同决斗者与随机事件。
  4. **2v2 Tag Force 模式**：复用 `YGOProSharp.Server` 原生 2v2 房间，允许携带好感达标的 Era 角色作为搭档（由独立 `WindBot` 驱动 + 搭档专属配合口上）。
- **验收标准（DoD）**：
  - 玩家可体验「打工/探索赚 DP → 抽卡包 → 改卡组 → 邀搭档打 2v2 比赛 → 提升好感解锁新剧情与新卡包」完整长循环。

---

## M5：内容生态、Mod 体系与创作者工具链

**目标**：让后续填充大量角色/剧情/卡池（以及社区 Mod 二创）像写现代脚本一样丝滑。

- **核心任务**：
  1. 标准化 `mods/<mod_id>/` 清单规范（支持纯口上 Mod、新角色 Mod、差分图包 Mod、DIY 卡包 Mod 与 **独立翻译语言包 Mod (`language_pack`，支持直接放入 ParaTranz 导出包与自定义字体)**，按依赖顺序加载与冲突提示）。
  2. 开发期 **`.ers`、ParaTranz JSON 词条与 DIY 卡包一键热重载**，并提供 `i18n check`（缺词/占位符/标签完整性校验）与 `i18n extract --format paratranz|po`（直接遍历 `EraScript` AST 一键吐出 ParaTranz 项目脚手架与 Fuzzy Match 增量合并）。
  3. 集成上游已就绪的 **`EraScript.Lsp`**（LSP 3.17 + `vscode-erascript` 扩展，提供实时诊断、悬停推导、自动补全与定义跳转）、**`EraScript.Studio`**（可视化 `.erk`/`.erc` 工作台）与 **`EraScript.Debugging`**（`EraDebugger` + `EraDapSession`，支持本地 TCP 对 `.ers`/`.erk` 打断点与单步调试）。
  4. 启用上游 `EraScript` 的 `EraModLoadOrderResolver`（Kahn 拓扑排序与 `ERA230`–`ERA235` 诊断）、`EraHotReloadManager`（DAG 增量热重载）与沙箱执行配额（`EraSandboxLimits`），按需支持切换 `LuaCSharp` / `NuLua`（Lua 5.4 & Luau）/ `NLua` / `MoonSharp` 后端。
- **验收标准（DoD）**：
  - 无需修改任何 C# 或 GDScript 源码，仅在 `mods/` 下放入一个独立文件夹即可新增 1 名完整角色 + 3 张 DIY 卡 + 1 条支线剧情，重启或热重载后即可游玩。

---

## M6：视觉打磨、性能调优与发布打包

**目标**：提升整体观感与跨平台交付质量。

- **核心任务**：
  1. HD-2D + Voxel 视觉与演出打磨（昼夜色温与体积雾、移轴景深 DoF 参数精调、王牌怪兽 HD-2D 实体化召唤 Cut-in 与运镜、卡片闪膜/碎裂 Shader 特效、BGM 动态切换）。
  2. 性能剖析：卡图异步解码与显存 LRU 管理、高频决斗事件 GC 优化、大存档读写基准测试。
  3. 导出打包验证（Windows x64 首发）：确保 `ocgcore.dll`、纯托管 `EraScript` 预编译产物与只读/用户数据目录分离正确。
  4. **Godot 4.8 评估窗口**：随着 Godot 4.8 正式版落地，将编辑器与运行环境统一至原生 `.NET 10`（消除 4.7 编辑器 `.NET 8` 宿主差异）。

---

## 推荐启动顺序与协作方式

- **不要一次铺开写全系统**：严格按 `M0 → M1 → M2 → M3` 顺序推进，每个里程碑先写小设计确认单，再分段编码与验收。
- **后端先行 + 无头测试**：`M1`、`M2`、`M3` 的逻辑核心都在 `backend/` 中先通过 `dotnet test` 跑通，再用 GDScript 快速把界面与演出接上，能把联调成本压到最低。
