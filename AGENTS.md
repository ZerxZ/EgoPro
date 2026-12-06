# EgoPro — Godot 4.7.2 + GDScript 前端 + C# (.NET 10) 后端协作规范

本文件是 **EgoPro（eraOCG2 + YGOPro 融合体）** 的仓库级 AI / 开发者协作铁律。

---

## 1. 核心架构分工（铁律）

EgoPro 严格采用 **前后端分离架构**，职责边界不可越界：

| 层级 | 技术栈 | 负责范围 | 严禁事项 |
| :--- | :--- | :--- | :--- |
| **前端表现层** | **GDScript (Godot 4.7.2 Forward+，美术风格：HD-2D + Voxel)** | Voxel 3D 箱庭与立体决斗场渲染、HD-2D `Sprite3D` 角色/怪兽投影、`PhantomCamera3D` 移轴景深运镜、高清 2D 差分立绘舞台、富文本文字流、动画队列、Shader、音效与输入采集 | **严禁**编写 OCG 规则判定、Era 数值公式、SQLite 访问、直接 P/Invoke 或持有权威游戏状态 |
| **桥接适配层** | **Godot C# (`EgoPro.GodotBridge`)** | 轻量 Autoload 单例，将后台线程的事件队列通过主线程安全派发为 Godot `[Signal]`，将 GDScript 指令转发给纯 C# 后端 | **严禁**在桥接节点中堆砌业务逻辑或复杂状态机 |
| **后端核心层** | **纯 C# 14 / .NET 10 (`EgoPro.Backend.*`，单向引用独立仓库 `EraScript` 与 `YGOProSharp`)** | Era 数值与世界仿真、三态存档持久化、接入独立 `EraScript`（`.ers`）编译器/工作台/零内置库 Lua 运行时、`YGOProSharp` 决斗核心与 WindBot AI、Era↔Duel 联动桥 | **严禁**引用 `Godot.*` 命名空间，保持可独立 `dotnet test` 无头测试 |
| **内容与 Mod 层** | **外置 5 目录规范：`scripts/` + `data/` + `localization/`（含 `.zip`）+ `package/`（`.pck`）+ `mods/<id>/`** | EraScript 剧本与逻辑（`scripts/` `.ers`/`.erk`）、游戏静态数据与怪兽性别表（`data/` `.erc`/`.json`）、多语种本地化散文件与 `.zip` 语言包（`localization/`，支持中/英/日 ParaTranz JSON/`.po`/`.csv`/`.tsv`）、可选资源包（`package/*.pck`）与开放模组（`mods/<id>/`），全目录支持热重载 | **严禁**硬编码 `res://` 路径或将外部 EraScript 脚本锁死在启动器内部；外部脚本必须在零内置库沙箱 + `EraSandboxLimits` 配额下运行，禁止 `os`/`io`/`debug`/`package` 与 `ERA223` 底层元表/泛型体操 |

---

## 2. 上游本地仓库依赖边界

后端复用两个独立 C# 引擎仓库，**只单向引用所需库，不污染上游仓库**：

- **`EraScript`**（`C:/RiderProject/EraScript`，`v1.0.0`）：
  - **独立语言与运行时仓库**：包含 `EraScript`（`.ers`/`.erc`/`.erk` 三态编译器、Jai 特性、`EraWorkspace`、`EraVirtualFileSystem`、`EraModLoadOrderResolver`、`EraHotReloadManager`、`EraBundle`、`EraDebugger`+`EraDapSession`、ParaTranz/PO/CSV/TSV/Godot CSV 多格式本地化）、`EraScript.Generators`（Roslyn `[EraModule]`/`[EraGlobal]`/`[EraHostType]`/`[EraSerializable]` 零反射源生成器）、`EraScript.Runtime`（纯 C# `LuaCSharp` 裸沙箱与 `Workspace` 元编程）及可选 `EraScript.Runtime.NuLua`（`Lua54`/`Luau` 沙箱）；配套 `EraScript.Cli`（`ers`）、`EraScript.Lsp` 与 `EraScript.Studio` 可视化工作台。
  - **边界铁律**：`EraScript` 保持 100% 游戏无关、零 `Godot.*` / `EgoPro.*` 耦合；`EgoPro` 业务层仅通过 `[EraModule]` / `[EraHostType]` / `[EraSerializable]` 与 `HostTypeCatalog` 单向注入游戏宿主 API。
- **`YGOProSharp`**（`C:/RiderProject/YGOProSharp`）：
  - **允许引用**：`Abstractions`、`Generators`（Analyzer，供 `WindBot` 源生成）、`Core`（含 `DiyPackageManager` `.ypk` 审计导入与 `ReloadableCardRepository`/`ReloadableScriptProvider`）、`Protocol`（含 `InMemoryNetworkTransport` 与 `YGOClient`）、`NativeApi`、`Native`、`Server`、`WindBot`、`AgentBridge`（纯协议零 Web/DB 的 1v1/2v2 战争迷雾客户端会话 `AgentDuelSession` 与 Tag Force 战术指令）。
  - **禁止引入 Godot 客户端**：`Cli`、`Web`、`Persistence`（服务端 Redis/PostgreSQL 运营库）、`Mcp`（除非未来做独立外联模式）。
  - **遵守上游铁律**：`cards.cdb` 保持只读，不与玩家存档库混表；业务层禁止直接调用 `ocgapi.h`；严守战争迷雾与 1v1/2v2 对局状态一致性。
- **本地参考工程（`.external/`，已加入 `.gitignore` 不入库）**：
  - `.external/Slay the Spire 2`（Godot 4 + C# 卡牌战斗/手牌弧线/相机与 UI 架构参考）、`.external/YGOProUnity_V2`、`.external/YGOPro3` 及 `YGOProSharp/.external/MDPro3-master`（决斗盘区域与交互流参考）；运行时可通过 BYOD 外部数据挂载点按需读取用户本机外部目录（如 `C:/Game/MDPro3` 或 `external_data/`），仓库内零第三方版权资产。

---

## 3. 版权、法律合规与项目定位红线（铁律）

- **启动器 / 规则模拟器打包壳定位（外部 EraScript 项目分离）**：
  - 本仓库（**EgoPro**）定位为 **中立启动器、OCG/Era 通用规则模拟器与绿色打包外壳**；
  - 所有具体的 **EraScript 游戏剧本、角色档案、口上与世界玩法脚本（`.erc` / `.erk` / `.ers`）均放在外部独立项目或外部 `mods/` 目录中**，通过 `--project <dir>`、拖放项目文件夹或 `EGOPRO_PROJECT_DIR` 动态加载；启动器本体严禁写死特定剧情或把某个固定 NPC 当成玩家。
- **仅供学习与免费游玩（非商业用途声明）**：
  - 本启动器与模拟器**仅供个人学习、技术研究与免费游玩，严禁用于任何商业用途、付费分发或盈利活动**。
- **严禁包含任何科乐美（Konami）版权素材与材料**：本仓库（含源码、文档、示例内容、测试用例、`.gitignore` 追踪目录与打包发行物）**绝不包含**任何科乐美或第三方受版权保护的资产，包括但不限于：
  - 官方 `cards.cdb` 卡库、官方卡片 `.lua` 脚本、官方卡图（`pics/`）、卡背、决斗盘造型/商标/Logo、官方音频；
  - 任何受版权保护的角色名、怪兽名、卡名、官方卡号或剧情文本（本体测试占位统一使用 **100% 原创卡号段 `90000001+` / 程序化几何占位美术**）。
- **BYOD（Bring Your Own Data）中立设计**：外部卡库、DIY 卡包、EraScript 剧本与美术素材均由用户通过外部项目、`mods/` 或本地外部目录自行挂载，启动器本体不分发、不内置、不附带任何第三方版权材料。

---

## 3.5 玩家身份与四性别系统规范（铁律）

- **玩家永远是「玩家」（Player），绝非 Alice / Aria 或任何固定 NPC**：
  - 后端、桥接层、HUD 与 EraScript 宿主环境中，`player` / `self` 统一指向独立玩家档案（默认名 `"玩家"`），严禁把任何 NPC 角色表绑定为 `self` 或把玩家写死为特定角色名。
- **统一四性别体系（`EraGender`）**：
  - 全系统严格支持且仅定义为以下 4 种性别：
    1. **男性**（`male` / `EraGender.Male`）
    2. **女性**（`female` / `EraGender.Female`）
    3. **扶她**（`futanari` / `EraGender.Futanari`）
    4. **无性别**（`genderless` / `EraGender.Genderless`）
- **默认所有怪兽为无性别**：
  - 规则引擎与卡片序列化中，**所有怪兽卡片默认性别为 `无性别`（`genderless` / `EraGender.Genderless`）**；仅当外部 EraScript 项目或 Mod 在 `EraMonsterGenderRegistry` / 外部脚本中显式覆写特定卡号时才变更。

---

## 4. 编码与文档规范

- **文档语言**：文档以简体中文为主，核心技术名词与标识符保留英文。
- **C# 后端规范**：启用 `<Nullable>enable</Nullable>` 与 C# 14；热路径尽量减少装箱与跨语言封送；后台线程绝不直接访问 Godot SceneTree，统一经主线程事件队列派发。
- **Godot C# 桥接规范**：桥接脚本必须是 `public partial class <Name> : Node`，使用 PascalCase 生命周期方法；信号统一使用 `[Signal] public delegate void XxxEventHandler(...);`，外部事件在 `_ExitTree()` 释放订阅。
- **GDScript 前端规范**：仅做状态消费与演出播放（View + Input），通过 `BackendBridge` 发送意图指令、监听信号更新画面，支持动画队列背压确认（演出播完再消费下一条决斗原子事件）。

---

## 5. 文档索引

- 总体愿景与系统架构：[docs/VISION_AND_ARCHITECTURE.md](docs/VISION_AND_ARCHITECTURE.md)
- **美术风格与渲染规范（HD-2D + Voxel / Godot 4.7 Forward+）**：[docs/ART_STYLE_HD2D_VOXEL.md](docs/ART_STYLE_HD2D_VOXEL.md)
- **Mod 与外部脚本架构规范（外置 5 目录 + 热重载 + 沙箱隔离）**：[docs/MOD_AND_EXTERNAL_SCRIPTS.md](docs/MOD_AND_EXTERNAL_SCRIPTS.md)
- **本地化指南与多语种示例（`localization/` + 英/日示例 + `.zip` 语言包）**：[docs/LOCALIZATION_GUIDE.md](docs/LOCALIZATION_GUIDE.md)
- **EgoProMaker 类 RPG Maker 可视化创作工作台架构**：[docs/EGOPROMAKER_ARCHITECTURE.md](docs/EGOPROMAKER_ARCHITECTURE.md)
- **EgoUI 纯 C# ImGui + Flex 自研 UI 与 UML 引擎架构**：[docs/EGOUI_ARCHITECTURE.md](docs/EGOUI_ARCHITECTURE.md)
- **EgoGui 跨平台语言无关独立 UI 引擎总规划（融合 PanGui + ImGui + React Hooks + HTML/CSS + UXML）**：[docs/EGOGUI_PLAN.md](docs/EGOGUI_PLAN.md)
- **Spine C# 运行时适配总规划（`spine-csharp` 4.3/4.2 兼容 → `EgoGui` + Godot 4.7.2 C# 2D/3D）**：[docs/SPINE_ADAPTATION_PLAN.md](docs/SPINE_ADAPTATION_PLAN.md)
- GDScript 前端 ↔ C# 后端契约：[docs/GDS_CSHARP_CONTRACT.md](docs/GDS_CSHARP_CONTRACT.md)
- **EraScript 语言、Jai 特性与编译器规范（主方案：现代 C#/TS + Jai → 零内置库 Lua + Roslyn 生成器）**：[docs/ERASCRIPT_SPEC.md](docs/ERASCRIPT_SPEC.md)
- 角色建模、自动绑定与全链路 i18n / ParaTranz 方案：[docs/CHARACTER_DSL_AND_I18N.md](docs/CHARACTER_DSL_AND_I18N.md)
- 全量 Era CSV 替换与配置校验体系：[docs/ERA_CONFIG_SYSTEM.md](docs/ERA_CONFIG_SYSTEM.md)
- `EraScript` & `YGOProSharp` 接入与风险指南：[docs/INTEGRATION_GUIDE.md](docs/INTEGRATION_GUIDE.md)
- 分阶段开发路线图（M0–M6）：[docs/ROADMAP.md](docs/ROADMAP.md)

---

## 6. 工作区 Skills & 验证

- 工作区 Skills 位于 `.agents/skills/`（`erascript`、`godot-csharp`、`csharp-signals`、`godot-nodes-scenes`、`godot-physics`）。
- 未来进入编码阶段后，任何 `.cs` / `.csproj` 改动必须运行 `dotnet build EgoPro.csproj`（及后端 `dotnet test`）确保 **0 错误**。
