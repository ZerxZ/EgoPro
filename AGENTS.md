# EgoPro — Godot 4.7.2 + GDScript 前端 + C# (.NET 10) 后端协作规范

本文件是 **EgoPro（eraOCG2 + YGOPro 融合体）** 的仓库级 AI / 开发者协作铁律。

---

## 1. 核心架构分工（铁律）

EgoPro 严格采用 **前后端分离架构**，职责边界不可越界：

| 层级 | 技术栈 | 负责范围 | 严禁事项 |
| :--- | :--- | :--- | :--- |
| **前端表现层** | **GDScript (Godot 4.7.2，纯 2D 文本 RPG 舞台 + 默认 3D/可选 2D 决斗盘)** | 统一 BA 风格的 2D 立绘剧场、多人选择与对话、行动总览、住家建设、建筑寻人、跨城航线和卡店经营界面、立体 / 2D 决斗场与动画队列、Shader、音效与输入采集 | **严禁**编写 OCG 规则判定、Era 数值公式、SQLite 访问、直接 P/Invoke 或持有权威游戏状态 |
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

- **独立决斗者档案**。界面与新档默认名统一使用「决斗者」。保留用户自定义姓名、旧存档的姓名与宿主标识 `player` / `self`。两者始终指向独立档案，不绑定 NPC。临时对局席位和 AI 观战名仅在本局显示。
- **当前角色**。大厅头像、姓名、性别、日期、DP 和继续入口读取 `WorldSaveCatalog.CurrentSlot`。浏览其他角色的槽位不改变当前角色。任务、章节奖励和领取记录随角色存档保存，任务、关卡和 CG 的入口在故事剧场。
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

## 4.1 内容分层与单一职责

- 按功能拆文件。角色与预组卡组各自一份 `.erc`，以顺序号和稳定 ID 命名。地图按城市、片区组织，相关选项和同屏文本按功能成组。静态数据、键与模板使用 `.erc`，可替换数值规则及内容钩子使用 `.ers`，对话、舞台提示和选项使用 `.erk`。引擎侧保留范围验证、协议适配、状态变更和存档迁移。同一数值只允许有一个生效来源。
- 原文放在 `data/text/<模块>/` 的 `ui_text` 声明中。包含变量时命名为 `{name}`。选择、排序和确认用 ID 与枚举，禁止解析翻译后的标题来执行动作。语言包放在 `localization/<locale>/`。
- GDScript 仅渲染和转发输入，使用 `BackendBridge.ui_text` / `format_ui_text`。已有 EgoGui 宿主使用 `ViewText`。适配器按功能放在 `BackendBridge.*.cs`。新增原生后端逻辑不得引用 Godot。
- 新增配置要在 `CreateContentCatalog` 注册，接入合并与快照，测试同键 Mod 覆盖、缺译、越界值和热重载。剧场入口和站位用 `vn_scene`，存档只允许恢复当前项目或启用的 Mod 中的相对剧本标识。
- 自定义开局使用 `vn_scene("story.opening")` 和独立的 `.erk` 文件。默认路由由 `scripts/story/opening.ers` 提供。保留开局事件和选项 ID，签约与发牌交给宿主校验。剧场的 `Story.trigger_duel` 随当前会话结束一次性交给筹备面板，中断会话不能遗留世界指令。
- 行动总览按实际空间分页。委托用 `commission` 条目声明。伙伴活动用 `partner_activity` 指令和独立的 `.activity.ers` 沙箱，预览不得修改世界。按活动 ID 与角色 ID 分开存档。决斗内的卡灵互动只使用玩家可见的己方表侧卡，保持原询问和计时。
- 详细示例见 [EraScript 架构](docs/ERASCRIPT_ARCHITECTURE.md) 和 [回归清单](docs/TESTING.md)。

## 4.2 游戏界面与交互规范

- **一套视觉规范**。所有新页面和旧页面改造均沿用首页与立绘剧场的 BA 风格。使用原创控件与项目已有图标，采用主题面板、深蓝标题条、斜切青色装饰、高对比正文和实心主按钮。黄色只突出重要选择或反馈。卡牌属性、稀有度、敌我与危险提示保留独立语义色。勿引入第三方游戏的界面素材。
- **统一主题**。默认 `skyline`（浅空蓝，主色 `#ADD8E6`），浅色变体 `azure`、`lagoon`、`iris` 与深色变体 `midnight`、`dusk`、`pine` 共用同一布局及组件。已移除的内置主题 ID 和未找到的 Mod ID 回退到默认主题。主按钮搭配 `Accent`、`AccentHover` 与 `TextOnAccent`，勿写死白字。文字高亮用 `CyanBright`。剧情对白、图片上的字幕使用深蓝衬底，保证对白与背景的对比度。
- **分层**。首页、剧场快捷栏和配色由 `data/ui/` 管理，行动配置见 `data/actions/commands/`。Mod 通过 `ui_theme`、`extends`、`set_colors` 和 `ui_entry` 覆盖。使用稳定 ID。EgoGui 的现有绘制代码读取 `EgoProThemes`、`CyberTokens` 和 `CyberPrimitives`。GDScript 面板复用 `frontend/rpg/stage_skin.gd`，通过桥接信号接收已解析的颜色、图标、文字与可用状态。热加载要刷新已打开的面板并保留选择。新增前端交互优先写 GDScript。
- **决斗视角**。默认 3D 使用自绘台座与扇形手牌，2D 横屏使用常驻检视器、中央战场和右侧操作栏。两种视角复用后端询问和选择顺序，换视角不得重发动作。2D 绘制与点选由同一个投影计算，悬停只显示候选，滚动、切换视角或进入下一次询问时清理旧动作菜单。参见 [决斗与卡组操作](docs/DUEL_CONTROLS.md)。
- **探索入口**。只保留立绘剧场。行动总览（A）、多人互动（G）和地图（M 或 P）使用同一套导航。多人名单由后端校验，同室参与者与同行队伍独立。脚本用 `Chara.get_interaction_*` 读取互动名单。经典及书卷模式不再提供切换入口。
- **剧场换人**。用 `@DO stage_cast("场景ID")` 读取 `vn_scene` 的站位，保留当前事件及分支。选牌规则由 [rivals.ers](scripts/story/rivals.ers) 提供，角色档案文件名应与角色 ID 一致，特质在 `data/schema/cast_traits/` 声明。详见[宿敌与立绘记录](docs/RIVAL_ART_AND_STORY.md)。
- **移动端卡组编辑**。按安全区和实际可用宽高选择三栏、双栏或窄屏分页。竖滑优先滚动卡池，横向拖出进入拖卡，弹窗独占滑动与输入。禁限表按卡号和限制数量查询，浏览时保留草稿和卡池搜索。
- **剧场布局**。底栏从「探索、人物、地图」开始，顺序见 `data/ui/stage.erc`。左上角只保留日志和图鉴。同室默认多人同台，手势跟随、轻扫与吸附由 `portrait_browser.gd` 处理。通知和紧急事件只能占用顶栏，不得参与立绘宽度或中心点计算。滑动只浏览，同台顺序和互动名单分别维护。
- **选人与立绘**。首页换人和剧场换立绘共用 `portrait_picker.gd`。只从已启用的 Mod 和当前项目的立绘索引取图。预览不写入，确认时校验候选。首页按顺序保存角色 ID 到用户设置，剧场按 NPC 保存立绘标签到世界存档。导出预设保持排除整个本地 `mods/`，由 `addons/project_mods` 单独收集清单标记 `bundle` 的项目 Mod。
- **住家与公共区**。`data/ui/residence/` 关联楼上住宅、一层卡店、装修与可扩建公共店面。`scripts/housing/property.ers` 与 `scripts/housing/venues.ers` 提供费用、户数与净收入规则。后端验证扣款、唯一租约和每日结算。楼宇节点及住户随世界存档恢复，房间只按楼层分页展示。
- **地图与经营**。地图的住家、附近、街区和世界共用 `world_map.gd`。建筑图在 `data/ui/map/` 映射。在场人物按房间 ID 匹配，建筑访客属于独立的吸引名单。选中节点只预览，确认后才发送意图。卡店用 `shop_market.gd` 展示柜台、进货、库存与伙伴，各类商品共享后端交易与展柜，报价及代售参数在 `scripts/shop/`，奖池入口在 `scripts/shop_rules.ers`。界面不得自行扣款、增删库存、计算好感或改写角色位置。
- **适配和输入**。沿用 1600 × 900、`canvas_items` 和 `expand`。按安全区、实测字高及可用空间重排，容器约束可操作控件。按钮有文字或图标，选择态与焦点应可区分。最上层面板独占输入，返回键逐层退出，关闭面板恢复焦点。原生输入框编辑期间不得吞掉输入法事件或触发全局快捷键。

---

## 5. 文档索引

- 项目简介与快速开始：[README.md](README.md)
- CI 自动发版与 Android 固定签名指南：[docs/CI_AND_RELEASE_GUIDE.md](docs/CI_AND_RELEASE_GUIDE.md)
- 多语种本地化与 `.zip` 语言包说明：[localization/README_LOCALIZATION.md](localization/README_LOCALIZATION.md)
- [EraScript 界面和配色 Mod 指南](data/ui/README.md)
- EgoGui UI 引擎说明：[egogui/README.md](egogui/README.md)

---

## 6. 工作区 Skills & 验证

- 工作区 Skills 位于 `.agents/skills/`（`game-ui-ux`、`erascript`、`godot-csharp`、`csharp-signals`、`godot-nodes-scenes`、`godot-physics`）。
- 任何 `.cs` / `.csproj` 改动需执行 `dotnet build EgoPro.csproj` 和 `dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj`。EgoGui 改动还应运行 `dotnet test egogui/tests/EgoGui.Core.Tests/EgoGui.Core.Tests.csproj`。
- 文案改动运行 `dotnet run --project backend/EgoPro.TextCatalog -- .`。检查原文、调用点和已有译文的命名占位符。
- 界面回归用 `./tools/test_ui.ps1 -Godot <Godot .NET 可执行文件路径>`，加 `-Rendered` 可使用图形渲染运行同一组用例。手工验证会触发存档的操作前，把 `EGOPRO_PROJECT_DIR` 指向独立测试项目。不要使用玩家存档跑自动化。检查 1280 × 720、2560 × 1080、1080 × 2340、200% 字号和带安全区的小屏，覆盖触摸、键盘与手柄焦点。
