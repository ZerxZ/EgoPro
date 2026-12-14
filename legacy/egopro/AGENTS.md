# EgoPro 协作指南

本文记录当前工程的边界。已经实现的入口见 [README](README.md)，[Arch ECS 实验](docs/WORLD_LAB.md)独立于正式世界。4X、EgoGui 2.0 和新工作台等规划见[重构路线](docs/ROADMAP.md)。维护时先查具体调用点、项目引用和测试，避免把规划当成现有 API。

### 本仓库的 AI 技能

- `$egopro-dev` 对应[项目开发](.agents/skills/egopro-dev/SKILL.md)，适用于宿主功能、界面和测试。处理双打和伙伴交互时先读[三作设计参考](docs/TAG_FORCE_DESIGN.md)，区分设计建议与已实现功能。
- `$egopro-mod` 对应[Mod 创作](.agents/skills/egopro-mod/SKILL.md)。用现有接口做角色、剧情、主题和卡组时，从[角色与分支示例](.agents/skills/egopro-mod/assets/signal_post/)开始，改稳定 ID 后按技能里的命令做隔离验证。缺少宿主能力再切换到开发技能。

## 1. 模块职责

- **先保证可读性，再优化性能。** 一个文件围绕一项可命名的职责组织。页面编排、输入、状态变更、协议和绘制分别维护。新增功能先寻找合适的小模块，大类只保留入口。拆分按行为和依赖边界，避免机械编号、巨型回调集合和跨页共享可变状态。优化热点要有测量和回归依据。
- **Godot 4.7.2 .NET 与 GDScript**。场景负责组合，前端负责渲染、动画、音频、焦点和输入。只保存视图临时状态。不要在视图中判定 OCG 规则、计算游戏经济、访问 SQLite、直接调用 native 或持有权威存档。
- **Godot C# 桥接**。按功能扩展 `bridge/BackendBridge.*.cs`。通过主线程队列把后台事件投递为信号，接收用户意图。业务逻辑放到后端。EgoGui 现有宿主位于 `bridge/ui/`，组件不得反向依赖大厅等具体页面。
- **后端**。纯 C# 14 和 .NET 10，独立运行无头测试。游戏状态、输入校验、事务、持久化、规则核心适配和战争迷雾由后端维护。禁止引用 `Godot.*`。现有后端的 UI 沙箱使用 EgoGui.Core，新增世界逻辑保持独立。
- **EraScript 与 Mod**。`data/`、`scripts/`、`localization/`、`package/`、`mods/<id>/` 分离。保持源内容可替换，启动器不要硬编码剧情、角色或外部资源绝对路径。执行外部脚本采用零内置库与 `EraSandboxLimits`，不得开放 `os`、`io`、`debug`、`package` 或规避 ERA223 限制。热载与 PCK 的边界见[内容架构](docs/ERASCRIPT_ARCHITECTURE.md)。

## 2. 上游依赖与分发

- 同级 `../EraScript` 与 `../YGOProSharp` 是独立仓库。单向引用，禁止为 EgoPro 改动其源码或引入 Godot 依赖。EraScript 使用源生成的宿主 API 和类型目录。后端的实际项目列表见 [EgoPro.Backend.csproj](backend/EgoPro.Backend/EgoPro.Backend.csproj)。
- 决斗只经 YGOProSharp 的 Abstractions、Core、Protocol、Server、WindBot、AgentBridge、EgoOcg 与各 NativeApi/Native 项目接入。Generators 仅用于构建。客户端禁止引入 Cli、Web、Persistence 及 Mcp。业务代码不得直接调用 `ocgapi.h`。新核心的询问、回复、事件、查询分别维护，遵守[核心适配与验收](docs/OCG_CORES.md)。一个会话固定一个核心，不在局中切换，不混用未遮蔽数据。
- 自有代码与随附说明遵循 [LICENSE](LICENSE) 和 [COPYING](COPYING) 的 AGPL-3.0-or-later，保留第三方条款。不得把额外的禁商用条件写入项目代码授权。变更依赖时核对 [第三方声明](THIRD_PARTY_NOTICES.md)、`notices/`、关于面板、翻译、发行附件和对应源码。
- 本项目与原作权利人没有官方关联。外部卡库只读，禁止与存档混表。严禁将无分发权的卡库、卡片脚本、卡图、音频、商标、角色立绘和文本纳入仓库或发行物。示例与测试使用原创卡号段 `90000001+` 和原创或程序化素材。参考项目在忽略的 `.external/`，运行数据由用户挂载，禁止打包本机参考工程或用户存档。

## 3. 决斗者身份与存档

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

### 4.1 内容分层与单一职责

- 按功能拆文件。角色与预组卡组各自一份 `.erc`，以顺序号和稳定 ID 命名。地图按城市、片区组织，相关选项和同屏文本按功能成组。静态数据、键与模板使用 `.erc`，可替换数值规则及内容钩子使用 `.ers`，对话、舞台提示和选项使用 `.erk`。引擎侧保留范围验证、协议适配、状态变更和存档迁移。同一数值只允许有一个生效来源。
- 原文放在 `data/text/<模块>/` 的 `ui_text` 声明中。包含变量时命名为 `{name}`。选择、排序和确认用 ID 与枚举，禁止解析翻译后的标题来执行动作。语言包放在 `localization/<locale>/`。
- GDScript 仅渲染和转发输入，使用 `BackendBridge.ui_text` / `format_ui_text`。已有 EgoGui 宿主使用 `ViewText`。适配器按功能放在 `BackendBridge.*.cs`。新增原生后端逻辑不得引用 Godot。
- 新增配置要在 `CreateContentCatalog` 注册，接入合并与快照，测试同键 Mod 覆盖、缺译、越界值和热重载。剧场入口和站位用 `vn_scene`，存档只允许恢复当前项目或启用的 Mod 中的相对剧本标识。
- 自定义开局使用 `vn_scene("story.opening")` 和独立的 `.erk` 文件。默认路由由 `scripts/story/opening.ers` 提供。保留开局事件和选项 ID，签约与发牌交给宿主校验。剧场的 `Story.trigger_duel` 随当前会话结束一次性交给筹备面板，中断会话不能遗留世界指令。
- 行动总览按实际空间分页。委托用 `commission` 条目声明。伙伴活动用 `partner_activity` 指令和独立的 `.activity.ers` 沙箱，预览不得修改世界。按活动 ID 与角色 ID 分开存档。决斗内的卡灵互动只使用玩家可见的己方表侧卡，保持原询问和计时。
- 详细示例见 [EraScript 架构](docs/ERASCRIPT_ARCHITECTURE.md) 和 [回归清单](docs/TESTING.md)。

- Mod 根目录用 `mod.ers`，清单与独立的 DIY `cards/*.ers` 只读 EraScript 字面量声明。旧清单仅兼容读取。用 [CardForge](docs/CARD_AUTHORING.md) 生成到新目录，勿把卡片源混入事件脚本。原始已购素材只能留在忽略的本地目录，使用时按具体来源标注许可。
- 角色立绘以 NAI 5 为首选。背景与车辆可单独制作。学院是可选支线，公共技能、D 轮、店铺和每季 WC 不依赖学籍。交互原型与已实现玩法分别标明。

### 4.2 游戏界面与交互规范

- **一套视觉规范**。所有新页面和旧页面改造均沿用首页与立绘剧场的 BA 风格。使用原创控件与项目已有图标，采用主题面板、深蓝标题条、斜切青色装饰、高对比正文和实心主按钮。黄色只突出重要选择或反馈。卡牌属性、稀有度、敌我与危险提示保留独立语义色。不要从参考游戏抽取界面素材。
- **渲染与输入**。沿用 EgoGui 宿主或 GDScript 自绘，优先使用可复用的绘制组件。原生输入框负责软键盘和 IME，文件选择与平台能力保留必要原生接口。生成插画时分离图像、可翻译内容与可点击区域。动效只改变表现，支持减少动画、跳过和中断。参见[界面制作](.agents/skills/egopro-dev/references/ui.md)和[字体规则](docs/UI_FONTS.md)。
- **原创卡图**。项目及已启用 Mod 的 `data/cards/art/<卡号>.png` 由 `WorkspaceCardArt` 索引。按卡号解析，与外部只读卡库分开。项目 PNG 使用 Keep 保留原始文件。导出后可用 [Windows 玩家包测试](tools/test_windows_player.ps1) 检查首次释放和赛季结算。
- **随附卡面包**。用户指定的本地构建读取 `assets/card_skins/index.json` 所列原件，由专用导出插件校验。该目录只保留指定文件。勿将卡面包的许可归到程序源码，公开分发之前须核实[字体和图像的单独限制](docs/CARD_SKIN_CREDITS.md)。
- **统一主题**。默认 `skyline`（浅空蓝，主色 `#ADD8E6`），浅色变体 `azure`、`lagoon`、`iris` 与深色变体 `midnight`、`dusk`、`pine` 共用同一布局及组件。已移除的内置主题 ID 和未找到的 Mod ID 回退到默认主题。主按钮搭配 `Accent`、`AccentHover` 与 `TextOnAccent`，勿写死白字。文字高亮用 `CyanBright`。剧情对白、图片上的字幕使用深蓝衬底，保证对白与背景的对比度。
- **分层**。首页、剧场快捷栏和配色由 `data/ui/` 管理，行动配置见 `data/actions/commands/`。Mod 通过 `ui_theme`、`extends`、`set_colors` 和 `ui_entry` 覆盖。使用稳定 ID。EgoGui 的现有绘制代码读取 `EgoProThemes`、`CyberTokens` 和 `CyberPrimitives`。GDScript 面板复用 `frontend/rpg/stage_skin.gd`，通过桥接信号接收已解析的颜色、图标、文字与可用状态。热加载要刷新已打开的面板并保留选择。新增前端交互优先写 GDScript。EgoGui 的 C# 宿主只做展示和意图转发。
- **决斗视角**。默认 3D 使用自绘台座与扇形手牌，2D 横屏使用常驻检视器、中央战场和右侧操作栏。两种视角复用后端询问和选择顺序，换视角不得重发动作。2D 绘制与点选由同一个投影计算，悬停只显示候选，滚动、切换视角或进入下一次询问时清理旧动作菜单。参见 [决斗与卡组操作](docs/DUEL_CONTROLS.md)。
- **探索入口**。只保留立绘剧场。行动总览（A）、多人互动（G）和地图（M 或 P）使用同一套导航。多人名单由后端校验，同室参与者与同行队伍独立。脚本用 `Chara.get_interaction_*` 读取互动名单。经典及书卷模式不再提供切换入口。
- **剧场换人**。用 `@DO stage_cast("场景ID")` 读取 `vn_scene` 的站位，保留当前事件及分支。选牌规则由 [rivals.ers](scripts/story/rivals.ers) 提供，角色档案文件名应与角色 ID 一致，特质在 `data/schema/cast_traits/` 声明。详见[宿敌与立绘记录](docs/RIVAL_ART_AND_STORY.md)。
- **移动端卡组编辑**。按安全区和实际可用宽高选择三栏、双栏或窄屏分页。竖滑优先滚动卡池，横向拖出进入拖卡，弹窗独占滑动与输入。禁限表按卡号和限制数量查询，浏览时保留草稿和卡池搜索。
- **星讯和日程**。剧场按 `Y` 进入[星讯](docs/CITY_LINK.md)，按 `J` 打开任务。四类规则使用 `scripts/circuit/*.activity.ers` 纯规则环境。日程预览不移动 NPC。季度赛只在实际单打终场后结算。更新赛制或开包功能时分别运行 `circuit_duel_smoke`、`pack_receipt_smoke`，外部卡包年表保持只读。
- **剧场布局**。底栏从「探索、人物、地图」开始，顺序见 `data/ui/stage.erc`。左上角只保留日志和图鉴。同室默认多人同台，手势跟随、轻扫与吸附由 `portrait_browser.gd` 处理。通知和紧急事件只能占用顶栏，不得参与立绘宽度或中心点计算。滑动只浏览，同台顺序和互动名单分别维护。
- **选人与立绘**。首页换人和剧场换立绘共用 `portrait_picker.gd`。只从已启用的 Mod 和当前项目的立绘索引取图。预览不写入，确认时校验候选。首页按顺序保存角色 ID 到用户设置，剧场按 NPC 保存立绘标签到世界存档。导出预设保持排除整个本地 `mods/`，由 `addons/project_mods` 单独收集清单标记 `bundle` 的项目 Mod。
- **住家与公共区**。`data/ui/residence/` 关联楼上住宅、一层卡店、装修与可扩建公共店面。`scripts/housing/property.ers` 与 `scripts/housing/venues.ers` 提供费用、户数与净收入规则。后端验证扣款、唯一租约和每日结算。楼宇节点及住户随世界存档恢复，房间只按楼层分页展示。
- **地图与经营**。地图的住家、附近、街区和世界共用 `world_map.gd`。建筑图在 `data/ui/map/` 映射。在场人物按房间 ID 匹配，建筑访客属于独立的吸引名单。选中节点只预览，确认后才发送意图。卡店用 `shop_market.gd` 展示柜台、进货、库存与伙伴，各类商品共享后端交易与展柜，报价及代售参数在 `scripts/shop/`，奖池入口在 `scripts/shop_rules.ers`。界面不得自行扣款、增删库存、计算好感或改写角色位置。
- **适配和输入**。沿用 1600 × 900、`canvas_items` 和 `expand`。按安全区、实测字高及可用空间重排，容器约束可操作控件。按钮有文字或图标，选择态与焦点应可区分。最上层面板独占输入，返回键逐层退出，关闭面板恢复焦点。原生输入框编辑期间不得吞掉输入法事件或触发全局快捷键。

---

## 5. 提交前验证

- 工作区 Skills 位于 `.agents/skills/`。文档写简体中文，保留准确的代码标识。移动或删除说明时检查 README、文档内链、生成模板和测试引用。新工作区指南由 `WorkspaceTemplates` 读取嵌入资源，保留用户已有说明。
- 任意 C# 或项目引用变更都执行 `dotnet build EgoPro.csproj` 和 `dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj`。EgoGui 相关改动另执行 `dotnet test egogui/tests/EgoGui.Core.Tests/EgoGui.Core.Tests.csproj`。文案变更执行 `dotnet run --project backend/EgoPro.TextCatalog -- .`。
- 使用独立工程运行测试。推荐 `./tools/test_all.ps1 -Godot <Godot.NET路径> -Rendered`，它会隔离进度并分开运行两项路径探测测试。手工操作前设置 `EGOPRO_PROJECT_DIR`，不要使用用户存档。界面改动通过 `./tools/test_ui.ps1` 检查触摸、键盘、手柄、输入法、安全区、竖屏、超宽屏和 200% 字号。详见[测试指南](docs/TESTING.md)。
- 项目导航与作者入口统一维护在 [README](README.md)。发布前核对[构建与签名](docs/CI_AND_RELEASE_GUIDE.md)。内部 Roslyn 生成器继续服务构建，无需恢复 EgoGui 旧多语言导出器。
