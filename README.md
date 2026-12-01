# EgoPro

**EgoPro** 是一款基于 **Godot 4.7.2 (Forward+) + GDScript 前端** 与 **C# 14 / .NET 10 后端** 构建的开源 **HD-2D + Voxel 立体卡牌对战与 Era 叙事养成融合引擎框架**。

---

## 核心特性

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
├── backend/                # 纯 C# 14 / .NET 10 决斗与 Era 联动后端及无头单元测试
├── content/                # 100% 原创伙伴口上脚本 (.erk) 与示例内容
├── docs/                   # 架构、美术规范、前后端契约、Mod 体系与路线图文档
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
- [EraScript 语言与编译器规范](docs/ERASCRIPT_SPEC.md)
- [角色 DSL 与多格式本地化方案](docs/CHARACTER_DSL_AND_I18N.md)
- [全量 Era 配置校验体系](docs/ERA_CONFIG_SYSTEM.md)
- [上游仓库接入指南](docs/INTEGRATION_GUIDE.md)
- [分阶段开发路线图（M0–M6）](docs/ROADMAP.md)
