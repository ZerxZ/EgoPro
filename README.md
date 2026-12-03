# EgoPro

> **合规与使用声明**：本启动器与规则模拟器**仅供个人学习、技术研究与免费游玩，严禁用于任何商业用途**。本仓库与任何打包发行物**严格不包含任何科乐美（Konami）或第三方版权素材**（零官方卡库/卡图/脚本/音频/角色文本）。所有具体游戏剧情与 **EraScript**（`.erc` / `.erk` / `.ers`）脚本均位于**外部独立项目**，本项目仅作为中立**启动器、规则模拟器与开放绿包打包外壳**。

**EgoPro** 是一款基于 **Godot 4.7.2 (Forward+) + GDScript 前端**、**独立零 GC UI 引擎 `EgoGui`** 与 **C# 14 / .NET 10 后端** 构建的开源 **HD-2D + Voxel 立体/2D 双视图卡牌对战模拟器与外部 EraScript 项目启动器**。

---

## 核心定位与规则约定

- **启动器 / 模拟器打包壳（与外部 EraScript 项目彻底解耦）**：
  - 本项目负责提供通用卡牌对战模拟器（3D / 2D 热切）、类 RPG Maker 可视化创作工作台（`EgoProMaker`）、`EraScript` 零内置库安全沙箱运行时、BYOD 外部卡库挂载与开放绿包打包；
  - 所有外部独立游戏工程统一采用 **5 目录开放架构**并支持 `FileSystemWatcher` 实时热重载（+ `F5` 手动热载）：
    - `scripts/`：全部游戏 EraScript 脚本（`.ers` / `.erk`）
    - `data/`：全部游戏静态数据（`.erc` / `.json` / `monster_genders.json`）
    - `localization/`：多语种本地化散文件（`zh-CN` / `en-US` / `ja-JP`；支持 ParaTranz JSON / Flat JSON / GNU `.po` / 多语种 `.csv` / `.tsv`）与 **`.zip` 免解压语言包**
    - `package/`：可选 Godot `.pck` 资源包（启动器运行时按序挂载）
    - `mods/`：开放模组目录（`mods/<id>/` 同样支持 `scripts/`、`data/`、`localization/` 含 `.zip`、`package/`）
  - 支持直接把外部项目文件夹拖放到 `EgoPro.exe` 上，或以 `--project <外部项目路径>` / `EGOPRO_PROJECT_DIR` 启动；运行 `--maker` 打开类 RPG Maker 编辑器工作台。
- **玩家身份与四性别体系**：
  - **玩家就是「玩家」**（独立玩家档案，绝非任何固定 NPC 角色）；
  - 全系统支持四类性别：**男性 (`male`)**、**女性 (`female`)**、**扶她 (`futanari`)**、**无性别 (`genderless`)**，可在设置中自由切换；
  - **默认所有怪兽卡片均为「无性别 (`genderless`)」**（仅当外部 EraScript 项目显式覆写时才变更）。
- **零科乐美素材 & 仅供学习与免费游玩**：
  - 仓库本身与打包输出严格过滤第三方版权文件，不包含、不分发任何科乐美版权材料；仅供学习交流与免费体验。

- **严格前后端分离架构**：
  - **前端表现层（GDScript / Godot 4.7.2 Forward+）**：HD-2D + Voxel 箱庭立体决斗场、八角石雕格位 Shader、沉浸式四角斜切 LP 铭牌、中右圆形 Turn/Phase 晶球与六圆阶段跳转面板、右侧侧滑结构化卡片战报抽屉、底部紧凑扇形手牌（增量飞入与发光描边）以及顺序演出缓冲队列（支持 `⏸` 暂停与 `2x` 倍速）。
  - **桥接适配层（`BackendBridge.cs`）**：极薄 Godot C# Autoload 单例，负责主线程安全派发信号与转发指令。
  - **后端核心层（`EgoPro.Backend`，纯 C# 14 / .NET 10）**：零 `Godot.*` 耦合，单向集成独立脚本引擎 **`EraScript`**（`.ers` / `.erc` / `.erk` 零内置库沙箱）与 **`YGOProSharp`**（内存协议传输、嵌入式规则引擎与 `WindBot` AI），支持 `dotnet test` 无头验证。
- **开箱即玩 + BYOD（Bring Your Own Data）中立设计**：
  - 内置 100% 原创演示卡包（`OriginalStarlightPack`，卡号段 `90000101+`）与程序化几何/像素卡面生成器（`CardTextureCache`），零外部文件即可直接运行完整 1v1 决斗与 AI vs AI 观战；
  - 支持按需挂载本地外部卡库、DIY 卡包与开放 `mods/<id>/` 目录，无需重打 `.pck`。
- **版权合规（零第三方版权资产）**：
  - 仓库本身不包含、不分发任何第三方受版权保护的卡库、脚本、卡图、商标或角色文本。

---

## 目录结构

```text
EgoPro/
├── frontend/               # GDScript 前端视图、HD-2D Voxel 决斗场、HUD 组件与 Shader
├── bridge/                 # Godot C# 极薄主线程信号桥接层 (BackendBridge)
├── backend/                # 纯 C# 14 / .NET 10 决斗与 Era 联动后端、热重载、本地化 (.zip) 与无头单元测试
├── localization/           # 中/英/日三语中立 UI 与四性别本地化示例（支持散文件与 .zip 语言包）
├── docs/                   # 架构、美术规范、前后端契约、本地化指导、Mod 体系与路线图文档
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
# 编译 Godot C# 与后端工程
dotnet build EgoPro.csproj

# 运行纯 C# 后端无头测试
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj
```

随后使用 **Godot 4.7.2 (.NET)** 打开 `project.godot` 并运行主场景 `res://frontend/duel/duel_stage.tscn` 即可开始决斗（点击右下角 `⚙` 可切换卡组、开启 AI 观战或重开对局）。

---

## 文档索引

- [总体愿景与系统架构](docs/VISION_AND_ARCHITECTURE.md)
- [美术风格与渲染规范（HD-2D + Voxel）](docs/ART_STYLE_HD2D_VOXEL.md)
- [GDScript 前端 ↔ C# 后端契约](docs/GDS_CSHARP_CONTRACT.md)
- [Mod 与外部脚本架构规范](docs/MOD_AND_EXTERNAL_SCRIPTS.md)
- [本地化指南与多语种示例（`localization/` + `.zip` 语言包）](docs/LOCALIZATION_GUIDE.md)
- [EraScript 语言与编译器规范](docs/ERASCRIPT_SPEC.md)
- [角色 DSL 与多格式本地化方案](docs/CHARACTER_DSL_AND_I18N.md)
- [全量 Era 配置校验体系](docs/ERA_CONFIG_SYSTEM.md)
- [上游仓库接入指南](docs/INTEGRATION_GUIDE.md)
- [分阶段开发路线图（M0–M6）](docs/ROADMAP.md)
