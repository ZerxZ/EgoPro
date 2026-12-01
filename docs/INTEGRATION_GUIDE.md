# `EraScript` 与 `YGOProSharp` 接入与技术风险指南

本文档针对本地独立上游仓库 `C:/RiderProject/EraScript`（`v1.0.0`）与 `C:/RiderProject/YGOProSharp` 的最新演进，明确 EgoPro 如何单向引用、如何挂载外部 BYOD 数据包（如本机 `MDPro3` 目录），以及在 **Godot 4.7.2 + .NET 10** 环境下的关键避坑方案。

---

## 1. 上游子项目裁剪清单（只取所需，拒绝臃肿）

### 1.1 `YGOProSharp` 引入边界与最新能力

| 子项目 | 是否引入 EgoPro | 用途与最新上游能力 |
| :--- | :---: | :--- |
| `YGOProSharp.Abstractions` | **必须** | OCG 契约（`IOcgRuntime` / `IDuelFactory` / `IDuelSession`）、Provider 接口、`GameMessage`、`AppLog` |
| `YGOProSharp.Generators` | **必须（Analyzer）** | Roslyn 源生成器（供 `WindBot` 自动生成卡组执行器注册表与 Lua 绑定） |
| `YGOProSharp.Core` | **必须** | `Card` / `NamedCard`、`SqliteCardDatabaseManager`、`CompositeCardRepository`、`ReloadableCardRepository`、`ZipArchiveScriptProvider(copyToMemory: true)`、`ReloadableScriptProvider`、**`DiyPackageManager`（完整 `.ypk`/`.zip` 安全审计、预览、原子导入导出与单卡 CRUD）**、`DeckStaticProfileBuilder`（6 维卡组静态画像） |
| `YGOProSharp.Protocol` | **必须** | `CTOS/STOC` 协议、`PacketReader`、`YGOClient`、**`InMemoryNetworkTransport`**（单机零端口进程内传输） |
| `YGOProSharp.NativeApi` | **必须** | `NativeOcgRuntime`（带进程级 `NativeCallGate` 托管安全封装，业务层不直接碰 `ocgapi.h`） |
| `YGOProSharp.Native` | **必须** | 6 平台预编译 `ocgcore` 原生库（`win-x64` 等，`ReferenceOutputAssembly="false"` 自动拷贝） |
| `YGOProSharp.Server` | **必须** | `YGOProSharpServerHost`（`ConnectLocalClient()` / `CreateLocalTransport()`）、1v1 / Match / 2v2 Tag Duel 房间状态机、`IGame.OnPublicDuelEvent`（零泄密公开动作流与实时 LP 曲线）、`CoreServer.ReloadAssets()` 无锁热重载、`CardSandboxRunner` 线程隔离沙盒试跑、`Replay` |
| `YGOProSharp.WindBot` | **必须** | 独立协议 AI（`WindBotService` / `WindBotDirectClient`、5 语种 `zh-CN`/`zh-TW`/`ja-JP`/`en-US`/`ko-KR` 卡名与台词本地化、C# + Lua + Polyglot JSON-RPC 混合执行器） |
| `YGOProSharp.AgentBridge` | **推荐引入** | **纯协议零 Web/零 DB 依赖**（仅依赖 `Abstractions` + `Core` + `Protocol`）：`AgentDuelSession` 内置完整 1v1/2v2 战争迷雾盘面追踪、全量 `MSG_SELECT_*` 合法候选项解码、`CTOS_RESPONSE` 编码、`MSG_RETRY` 无损恢复，以及 **2v2 Tag Force 6 种搭档战术方针**（`balanced` / `aggressive` / `all_in_otk` / `control` / `setup_partner` / `defensive`） |
| `YGOProSharp.Persistence` | **不引入** | 面向联机大服的 PostgreSQL/Redis 运营库，客户端单机不需要 |
| `YGOProSharp.Web` / `Cli` / `Mcp` | **不引入** | 避免将 ASP.NET Core Web 服务与命令行入口拖入 Godot 游戏客户端 |

### 1.2 `EraScript`（`v1.0.0`）引入边界与最新能力

EgoPro 通过独立仓库 `C:/RiderProject/EraScript` 引入现代 `.ers` / `.erc` / `.erk` 三态编译器与零 Lua 标准库沙箱运行时（完整规范见 [ERASCRIPT_SPEC.md](ERASCRIPT_SPEC.md)）：

| 子项目 / 工具 | 是否引入 EgoPro | 用途与最新上游能力 |
| :--- | :---: | :--- |
| `EraScript` (`v1.0.0`) | **必须** | `.ers`/`.erc`/`.erk` 编译器（双层错误恢复、`partial` 跨文件合并、`ERA223` 可读性守卫、Lua 兼容语法 `ERA401` 可选静默）、6 Lua 目标发射、`EraWorkspace`、`EraVirtualFileSystem`、`EraModLoadOrderResolver`（Kahn 拓扑与 `ERA230`–`ERA235`）、`EraHotReloadManager`（DAG 增量热重载 + SHA-256 磁盘缓存）、`EraBundle`（零 IO 预编译包）、`EraFormatter`、`EraDebugger` + `EraDapSession`、`EraCoroutineScheduler` + `EraFlowController`、多格式本地化与 EmmyLua/LuaLS/`.luarc.json` 双向互操作 |
| `EraScript.Generators` | **必须（Analyzer）** | Roslyn 零反射增量源生成器：`EraBindingGenerator`（`[EraModule]` / `[EraGlobal]` / `[EraHostType]`，生成跨后端 `InstallToBackend` / `ToBackendTable`）与 **`EraSerializerGenerator`（`[EraSerializable]` 零反射 AOT `IEraFormatter<T>`）** |
| `EraScript.Runtime` | **必须（默认后端）** | 纯 C# `LuaCSharp` 裸机沙箱（零原生 DLL、原生支持 `.ers` 零 `await` 异步挂起）、纯 C# `CoreStd`（`Math`/`Str`/`Rng`）、`EraWorkspaceModule` 与 Xmake 风格 `build.ers` DSL |
| `EraScript.Runtime.NuLua` | **可选（推荐备选）** | 基于 `NuLua 0.2.0` 的统一原生 **Lua 5.4 & Luau** 零内置库沙箱（支持零 `await` 异步宿主调用，原生库隔离至 `runtimes/<rid>/native/nulua/`，与 `NLua` / `ocgcore` 零冲突共存） |
| `EraScript.Runtime.NLua` / `MoonSharp` | 可选（按需） | 基准对比或特殊平台备选（`NLua` 原生库已隔离至 `runtimes/<rid>/native/keralua/`） |
| `EraScript.Cli` (`ers`) / `EraScript.Lsp` / `EraScript.Studio` | **开发期工具（不打入客户端）** | 独立 `ers` CLI（`check`/`build`/`fmt`/`pack`/`run`/`i18n`/`dap`/`studio`）、LSP 3.17 语言服务器（含单点真源 TextMate/CodeMirror 6/highlight.js 语法生成）、React 19 可视化工作台与 `vscode-erascript` 扩展 |

---

## 2. BYOD 外部数据包挂载规范（兼容本机 `MDPro3` 目录 + 纯原创离线兜底）

遵循 [AGENTS.md](../AGENTS.md) 第 3 节零科乐美素材铁律，EgoPro 仓库内仅包含 **100% 原创演示卡包（`90000101+`）与程序化/原创占位纹理**，同时在 `EgoPro.Duel` 中内置 **`ExternalDataMount`** 自动探测用户本机外部数据目录（环境变量 `EGOPRO_EXTERNAL_DATA`、`user://external_paths.json`、`external_data/` 或本机 `C:/Game/MDPro3`）：

| 外部资产项 | `MDPro3` 目录映射规则 | 运行时加载方式（零拷贝入仓） | 无外部包时的原创兜底 |
| :--- | :--- | :--- | :--- |
| **主卡库与字段文本** | `Data/locales/<locale>/cards.cdb` + `strings.conf` | `SqliteCardDatabaseManager.LoadNamedCards`（只读叠加） | 自动生成内存/临时目录原创演示 `cards.cdb`（`90000101+`） |
| **卡片 Lua 脚本** | `Data/script.zip` + `script/` | `ZipArchiveScriptProvider(path, copyToMemory: true)` + `CompositeScriptProvider` | 内置原创演示卡纯文本 Lua 脚本（`InMemoryScriptProvider`） |
| **扩展包 `.ypk`** | `Expansions/*.ypk` + `mods/*/diy/` | `ZipArchiveScriptProvider` / `DiyPackageManager` 安全审计挂载 | 仅加载原创演示卡与玩家 DIY Mod |
| **禁限卡表与卡组** | `Data/lflist.conf`、`Deck/*.ydk`、`Data/Windbot/Decks/*.ydk` | `BanlistManager` + `YdkSerializer.LoadFile` | 内置原创星光演示卡组（`Starlight Starter` vs `Rival Vanguard`） |
| **卡图与立体立绘投影** | `Picture/Art/<code>.jpg`（方图卡面）+ `Picture/Closeup/<code>.png`（透明立绘投影） | GDScript `Image.load_from_file` → `ImageTexture` LRU 缓存 + HD-2D `Sprite3D` 立体全息投影 | 按种族/属性/星级程序化绘制高辨识度几何像素卡面与投影 |

---

## 3. 核心技术风险与规避方案

### 3.1 Godot 4.7.2 + `.NET 10` 与 `ocgcore.dll` 原生库解析
- `EgoPro.csproj`、`EraScript` 与 `YGOProSharp` 均统一使用 `<TargetFramework>net10.0</TargetFramework>`（本机已安装 `.NET SDK 10.0.203`）。
- **关键原生库拷贝保障**：Godot C# 构建输出位于 `.godot/mono/temp/bin/<Configuration>/`。除引用 `YGOProSharp.Native` 外，`EgoPro.Duel` 在初始化 `NativeOcgRuntime` 前自动注册 `NativeLibrary.SetDllImportResolver`（按运行目录、`runtimes/<rid>/native/` 及上游 `YGOProSharp.Native/lib/<rid>/` 定位 `ocgcore`），确保 Godot 编辑器 F5、`dotnet test` 与导出包均 100% 稳定加载。

### 3.2 同一进程内多套 Lua 运行时零符号冲突
- `ocgcore.dll` 内部自带卡片脚本专用 Lua，而 `EraScript` 默认采用 100% 纯 C# 托管 `LuaCSharp`（即使选用 `NuLuaBackend` 原生 Lua 5.4 / Luau，其动态库也通过独立子目录 `runtimes/<rid>/native/nulua/` + `SetDllImportResolver` 隔离），彻底杜绝多套原生 `liblua` 符号冲突。

### 3.3 协议客户端选型与主线程安全
- 进程内单机决斗统一通过 `YGOProSharpServerHost.ConnectLocalClient()` 获取 **`YGOClient`**（底层基于 `InMemoryNetworkTransport.CreatePair()`，注意不要误用仅支持 TCP `NetworkClient` 的 `AsyncYGOClient`），并交由 **`AgentDuelSession`** 托管房间握手、盘面迷雾状态、合法操作枚举与响应编码。
- 后台决斗与 AI 线程严禁直接触碰任何 Godot `Node`；所有状态快照、公开动作事件与待决询问统一压入 `BackendBridge` 的 `ConcurrentQueue`，在主线程 `_Process(double delta)` 中按帧派发 Godot `[Signal]`。

---

## 4. 工程目录结构

```text
EgoPro/
├── project.godot                    # Godot 4.7 Forward+ (D3D12 + Jolt + BackendBridge Autoload)
├── EgoPro.sln                       # 统一包含 EgoPro + backend/* 纯 C# 项目与测试
├── EgoPro.csproj                    # Godot C# 宿主工程（仅含 bridge/ 极薄适配层）
├── AGENTS.md                        # 协作铁律与零科乐美合规红线
├── .external/                       # 本地参考仓库（Slay the Spire 2 / YGOPro3 / YGOProUnity_V2，不入库）
├── docs/                            # 架构、契约、EraScript 规范、接入指南与路线图
├── bridge/                          # Layer 2: BackendBridge.cs (Godot Autoload 单例)
├── frontend/                        # Layer 1: GDScript HD-2D + Voxel 场景、决斗盘、手牌弧线与 UI
│   └── duel/                        # 可玩 HD-2D + Voxel 立体决斗模式（3D 棋盘 + 2D HUD/手牌/连锁弹窗）
└── backend/                         # Layer 3: 纯 C# 14 / .NET 10 后端（零 Godot.* 依赖）
    ├── EgoPro.Backend/              # ExternalDataMount + EmbeddedDuelCoordinator + EraScript 沙箱宿主
    └── EgoPro.Backend.Tests/        # xUnit 无头端到端决斗与 EraScript 联动回归测试
```
