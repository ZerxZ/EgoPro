<p align="center">
  <img src="assets/branding/egoaltersphere_logo_zh.png" alt="EgoAlterSphere 自我异界箱庭" width="520" />
</p>

# EgoPro / EgoAlterSphere（自我异界箱庭）

> **快速提示**：本项目为受《游戏王》系列（漫画原作：**高桥和希**）启发的非官方规则模拟器、外部 **`EraScript`**（`.ers` / `.erc` / `.erk`）项目启动器与开放绿包打包外壳。本项目与原作者及原版权方无任何官方关联或授权关系；代码与框架遵循 **EDOPro License** 开放与复用；仓库及打包发行物不含任何第三方受版权保护的卡图、音频、立绘或官方文本，仅供个人学习与免费体验，严禁用于任何商业用途。

**EgoPro** 使用 Godot 4.7.2 .NET 和 C# 14 / .NET 10。探索采用 2D 立绘剧场，决斗默认使用 3D 场地。按 `V` 可切换到 2D，横屏下左侧看牌，中间悬停选动作，右侧选择阶段和连锁模式。[决斗与卡组操作](docs/DUEL_CONTROLS.md) 介绍拖牌、选区、连锁、试手和换副。剧情、数据和本地化工作流见 [EraScript 内容架构](docs/ERASCRIPT_ARCHITECTURE.md)。

大厅左上角显示当前存档的决斗者，点头像可建档或读档。故事开局可以先选一套牌，再和拿到其余两套牌的林飒、白栞切磋。[宿敌路线与立绘](docs/RIVAL_ART_AND_STORY.md) 记录三种分配、约会条件和 NAI V5 提示词。剧场内按 `J` 查看任务，`U` 进入关卡，`V` 打开 CG。

---

## 原作、许可与版权声明

1. **原作灵感与权利归属**
   - 本项目的卡牌决斗规则与玩法体验受《游戏王》系列启发。
   - 《游戏王》漫画原作为 **高桥和希**，原作、相关角色、商标及一切既有知识产权均归 **高桥和希 / Studio Dice、集英社、KONAMI（科乐美）** 等原权利方所有。
2. **非官方独立项目声明**
   - 本项目为社区技术研究与个人学习向的独立工程，与原作者、原版权方及其关联公司**无任何官方关联、背书或授权关系**。
3. **代码与框架开放许可（EDOPro License）**
   - 本项目不作个人排他性归属宣示，代码与框架的开放及复用采用 **EDOPro License**。
   - **上游依赖与第三方组件许可提示**：本仓库引用的上游独立仓库与第三方组件各自遵循其原始许可证，使用或再分发时需分别遵守对应条款，包括但不限于：
     - `EraScript`（MIT License）
     - `YGOProSharp`（AGPL-3.0-or-later，另含其引用的上游组件与第三方声明）
     - `Godot Engine`（MIT License）、`Lucide Icons`（ISC License）等（完整第三方许可清单可在启动器「关于与许可」界面中查阅）
   - **根目录许可文件说明**：当前仓库根目录尚未内置外部 `EDOPro License` 原文文件，建议从上游 EDOPro 仓库获取标准许可原文并放置于仓库根目录 `LICENSE` 文件中（本仓库不自行编造外部许可证全文）。
4. **零第三方版权素材与非商用红线**
   - 本仓库（含源码、文档、示例内容、测试用例与所有打包发行物）**严格不包含、不分发**任何第三方受版权保护的卡库、卡图、脚本、音频、立绘、商标或官方文本。
   - 所有外部卡库、卡图、DIY 卡包与具体剧情剧本均由用户通过 BYOD（Bring Your Own Data）只读目录或独立外置项目自行挂载。
   - 本启动器与规则模拟器**仅供个人学习、技术研究与免费体验，严禁用于任何商业用途、付费分发或盈利活动**。

---

## 核心定位与架构约定

- **职责划分**
  - GDScript 负责输入、场景和渲染。现有 EgoGui 宿主渲染一部分界面，使用同一份内容快照。
  - `bridge/BackendBridge.*.cs` 按功能适配 Godot 类型、主线程信号和用户意图。
  - `backend/EgoPro.Backend` 独立完成校验、事务、存档与协议处理，单向使用 EraScript 与 YGOProSharp。
  - 项目和 Mod 在 `.erc` 声明数据、原文和剧场入口，在 `.ers` 提供内容规则，在 `.erk` 编写分支。翻译使用稳定键。
- **启动器 / 模拟器打包壳（与外部 EraScript 项目彻底解耦）**：
  - 所有外部独立游戏工程统一采用 **5 目录开放架构**，数据、脚本和语言包支持热重载：
    - `scripts/`：全部游戏 EraScript 脚本（`.ers` / `.erk`）
    - `data/`：游戏静态配置与角色/世界声明（`.erc`）
    - `localization/`：多语种本地化散文件（`zh-CN` / `en-US` / `ja-JP`；支持 ParaTranz JSON / Flat JSON / GNU `.po` / 多语种 `.csv` / `.tsv`）与 **`.zip` 免解压语言包**
    - `package/`：可选 Godot `.pck` 资源包（启动器运行时按序挂载）
    - `mods/`：开放模组目录（`mods/<id>/` 同样支持 `scripts/`、`data/`、`portraits/`、`localization/` 含 `.zip`、`package/`）
  - 支持直接将外部项目文件夹拖放到 `EgoPro.exe` 上，或以 `--project <外部项目路径>` / `EGOPRO_PROJECT_DIR` 启动；运行 `--maker` 打开创作工作台。
- **玩家身份与四性别体系**：
  - **玩家就是「玩家」**（独立玩家档案，绝非任何固定 NPC 角色）；
  - 全系统支持四类性别：**男性 (`male`)**、**女性 (`female`)**、**扶她 (`futanari`)**、**无性别 (`genderless`)**，可在设置中自由切换；
  - **默认所有怪兽卡片均为「无性别 (`genderless`)」**（仅当外部 EraScript 项目显式覆写时才变更）。
- **开箱即玩 + BYOD（Bring Your Own Data）中立设计**：
  - 内置 100% 原创演示卡包（`OriginalStarlightPack` / `OriginalEgoArchetypePack`，卡号段 `90000101+`）与程序化卡面渲染器，零外部文件即可直接运行完整决斗与探索体验；
  - 支持按需只读挂载本地外部卡库、DIY 卡包与开放 `mods/<id>/` 目录，无需重打 `.pck`。

---

## 目录结构

```text
EgoPro/
├── assets/                 # 原创品牌标识（assets/branding/）、背景与离线开源矢量图标
├── frontend/               # GDScript 前端、2D / 3D 决斗场、立绘舞台与 Shader
├── bridge/                 # Godot C# 极薄主线程信号桥接层 (BackendBridge) 与 EgoGui 宿主
├── backend/                # 纯 C# 14 / .NET 10 决斗、自由改图与 Era 联动后端、热重载、本地化 (.zip) 与无头单元测试
├── egogui/                 # 纯 C# 即时模式 UI 引擎 (EgoGui.Core / Widgets / Markup / Generator)
├── data/                   # 模块化 .erc 配置，原文位于 data/text/
├── scripts/                # .ers 玩法和 .erk 分支剧本
├── mods/                   # 按清单加载的可选扩展
├── package/                # 可选资源包
├── localization/           # 中/英/日三语中立 UI、关于/许可声明与四性别本地化示例（支持散文件与 .zip 语言包）
├── docs/                   # CI 自动发版与 Android 固定签名构建指南
├── AGENTS.md               # 仓库级架构边界与合规开发规范
├── EgoPro.sln              # .NET 10 解决方案
└── project.godot           # Godot 4.7.2 (.NET / Forward+) 工程配置
```

---

## 快速开始

### 环境依赖
- **Godot Engine 4.7.2-stable (.NET / Mono)**
- **.NET 10 SDK**
- 同级目录检出本地上游仓库：
  - `../EraScript`
  - `../YGOProSharp`

### 构建与测试

```powershell
# 推荐使用单独的测试工作区构建并跑全套回归，Godot .NET 需在 PATH 中
./tools/test_all.ps1 -Godot godot -Rendered

# 单独编译 Godot C# 与后端工程
dotnet build EgoPro.csproj

# 在隔离的测试项目中可分别运行后端和 EgoGui 测试
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj
dotnet test egogui/tests/EgoGui.Core.Tests/EgoGui.Core.Tests.csproj
```

随后使用 **Godot 4.7.2 (.NET)** 打开 `project.godot` 并运行主场景 `res://frontend/main/main.tscn` 即可进入启动器主大厅（可在首页左下角或「设置 → 关于与许可」中查阅完整的原作归属、EDOPro License 说明与开源组件许可清单）。

---

## 第一日怎么玩

故事模式可听完契约、直接登记选牌，或快速登记并保留建档卡组。签约后可试牌、邀请伙伴或独自出发。自由模式跳过签约。想替换序章可启用默认关闭的 [清晨渡口示例](mods/harbor_opening/README.md) 再新建故事角色。

进入剧场后按 `A` 打开行动总览。先到 [委托板](docs/WORLD_COMMISSIONS.md) 选目标，再按线索找到对方。与同室伙伴交谈、切磋，或在 [共鸣教室](mods/era_training/README.md) 练习配合。切磋前可以调整故事卡组。出牌时按 `T` 与己方表侧怪兽交流，操作见 [决斗指南](docs/DUEL_CONTROLS.md)。

## 文档索引

- [内容分层与开发示例](docs/ERASCRIPT_ARCHITECTURE.md)
- [剧场分支与存档](docs/STORY_RUNTIME.md)
- [界面、主题与 Mod](data/ui/README.md)
- [完整回归与隔离测试](docs/TESTING.md)
- [《EgoAlterSphere（自我异界箱庭）》世界观与核心设定文档](docs/EGOALTERSPHERE_DESIGN.md)
- [仓库级架构与协作规范（AGENTS.md）](AGENTS.md)
- [CI 自动发版与 Android 签名构建指南](docs/CI_AND_RELEASE_GUIDE.md)
- [多语种本地化与 `.zip` 语言包说明](localization/README_LOCALIZATION.md)
- [EgoGui UI 引擎说明](egogui/README.md)
