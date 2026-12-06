# Spine C# 运行时适配总规划（EgoGui + Godot 4.7.2 C#）

> **文档状态**：规划设计阶段（Architecture & Implementation Plan，尚未开始业务代码编写）
> **目标运行时**：[`EsotericSoftware/spine-runtimes` (`4.3/spine-csharp`)](https://github.com/EsotericSoftware/spine-runtimes/tree/4.3/spine-csharp) + 面向存量 `4.2` 外部素材的兼容层
> **双适配目标**：独立跨引擎 UI 引擎 **`EgoGui`**（`egogui/`）与 **Godot 4.7.2 C#**（2D `CanvasItem` / 3D HD-2D `MeshInstance3D`）
> **测试素材来源**：本机 BYOD 外部目录 `.external/YGOPro3_Spine`（已加入 `.gitignore`，严禁入库）

---

## 1. 背景、目标与前置调研结论

### 1.1 为什么采用纯 C# `spine-csharp` 而非 C++ GDExtension

在正式设计前，我们完整剖析了三个本地参考工程的 Spine 集成架构，并与 EgoPro 目标做了横向对比：

| 参考项目 | 使用的 Spine 运行时 | 渲染与资源架构 | 优点 | 对 EgoPro 的启示 / 局限 |
| :--- | :--- | :--- | :--- | :--- |
| **YGOPro3** (`.external/YGOPro3`) | `@esotericsoftware/spine-pixi-v8` (`4.2.120`) | Rust 侧解析 `config/spine.toml`（`skeleton` / `atlas` / `img` 映射表），前端异步拉取并通过 PixiJS 渲染；带 `generation` 防竞态令牌、12s 超时兜底与自适应视口缩放居中 | 完整覆盖 `.atlas` 内 `.png` → 磁盘 `.webp` 映射、多页图集、超大骨骼坐标系自适应居中 | 值得全盘借鉴 **TOML 索引 + 纹理名重映射 + `generation` 抢占取消 + 自动 Fit 居中算法** |
| **MDPro3** (`YGOProSharp/.external/MDPro3-master`) | `spine-unity` (`4.2-2024-09-12`) | `CutinViewer` 负责召唤特写（属性光效背景 + Spine 居中 + 名牌/ATK/DEF + 前景特效 + `CacheCutin` 预热）与鉴赏廊；`UIManager` 负责大厅动态壁纸淡入淡出 | 业务场景完整（决斗/观战/回放独立开关、召唤特写 + 动态壁纸 + 预览器） | 依赖 Unity AssetBundle 预编译封装；EgoPro 需改为**直接运行时加载散文件（JSON/SKEL + Atlas + WebP/PNG）** |
| **Slay the Spire 2** (`.external/Slay the Spire 2`) | `spine-godot` C++ GDExtension (`libspine_godot.*.dll`) | C# 通过 `MegaSpineBinding` 反射/封送调用 Godot C++ 原生扩展节点 | 节点直接挂在场景树 | 1) 需要为 Win/Linux/macOS/Android 分别编译维护 C++ 动态库；2) 触发 Godot `RefCounted` 终结器线程 UAF（不得不引入大量 `GC.KeepAlive` + `Dispose` 补丁）；3) **完全无法原生嵌入 `EgoGui` 的画家顺序绘制管线** |
| **EgoPro 目标方案（本文）** | **纯 C# `spine-csharp`（零原生 C++ 依赖）** | **`EgoGui.Spine` 负责骨骼仿真与三角网合批 → 双后端输出到 `EgoGui`（任意 UI 宿主）与 `Godot 4.7.2 C#`（2D/3D）** | 1) 100% 托管 C#，Windows / Linux / Android 零原生库构建成本；2) 可在 `EgoGui` 内按 `ZIndex`、`PushClip`、`Opacity` 精确夹层渲染；3) 纯 C# 后端可无头 `dotnet test` 批量校验素材 | 需在 `EgoGui` 与 Godot 桥接层补齐 **TexturedMesh 指令、PMA 着色器与 BlendMode 合批**（均为通用底层能力，收益远超 Spine 本身） |

---

### 1.2 本地测试素材库 `.external/YGOPro3_Spine` 全量实证审计

对本机 `.external/YGOPro3_Spine` 全部 **497 套**测试素材执行了全量结构、版本与特性扫描，关键实证数据直接决定了本方案的底层设计：

| 审计维度 | 实测结果 | 架构硬约束 |
| :--- | :--- | :--- |
| **目录与文件规模** | 共 **497** 个独立素材目录（`textures/spine/<card_id>/`）；包含 1 个 `config/spine.toml`、497 个 `.json`、497 个 `.atlas`、640 个 `.webp`、**0 个 `.png`** | 必须支持 **`spine.toml` 索引模式** 与 **目录自动探测模式**；必须原生解码 `.webp` |
| **骨骼版本号（关键红灯）** | **100%（497 / 497）均为 Spine `4.2.x` JSON**（分布在 `4.2.08`–`4.2.43`，其中 `4.2.20` 占 178 套、`4.2.22` 占 154 套、`4.2.43` 占 55 套）；**0 套为 `4.3`** | **Spine `4.3` 运行时与 `4.2` JSON 存在破坏性不兼容**（详见第 2 节专门决策） |
| **图集与 Alpha 通道** | **100%（497 / 497）声明 `pma:true`**（Premultiplied Alpha）；`scale:` 差异极大（`0.5`、`0.43`、`0.33`、`0.145` 等）；**112 / 497 套使用多页图集（2–4 张 `.webp`）** | 必须实现 **PMA 专用渲染管线与着色器**（直接按 Straight Alpha 渲染会产生明显黑边）；必须按 `(TextureId, BlendMode)` 拆分子批次 |
| **纹理文件名映射** | `.atlas` 内引用的页名全部为 `*.png`（如 `P0001.png`），磁盘实际文件为 `*.webp`，由 `spine.toml` 的 `[spine.img]` 表显式重映射 | `IEgoSpineTextureResolver` 必须支持「TOML 显式映射 → 同路径 → 自动替换扩展名（`.png`→`.webp`）→ 同目录模糊匹配」四级回退 |
| **高级骨骼特性覆盖率** | `PathConstraint`：**421 / 497**；`IkConstraint`：**337 / 497**；`TransformConstraint`：**215 / 497**；`ClippingAttachment`：**14 / 497**；`PhysicsConstraint`：**10 / 497**；`Two-Color Tint (dark)`：**1 / 497** | **不能做阉割版裁剪运行时**：必须完整保留 IK / Path / Transform / Physics 约束、`SkeletonClipping` 多边形裁切以及双色染色（Two-Color Tint） |
| **画布尺寸与坐标范围** | 大量素材导出尺寸极大且中心偏移非零（实测出现 `width: 7188.71, height: 7191.5, x: -3925.71, y: -3820`） | 必须提供 **`AutoFitContain` / `AutoFitCover` 自适应视口框选居中算法**，禁止假定骨骼默认 1:1 像素对齐 |
| **动画命名规律** | `animation`（461 套）、`animation_kde`（55 套）、`animation2`（15 套）、`animation3`（6 套）、`animation_kde2`（5 套）及少量自定义名 | 播放入口必须支持优先级解析：`指定动画名` → `"animation"` → `"idle"` → `Animations[0]` |

`config/spine.toml` 标准结构示例（已脱敏，使用原创占位卡号 `90000001`）：

```toml
[[spine]]
id = 90000001
skeleton = "90000001/P0001.json"
atlas = "90000001/P0001.atlas"

[spine.img]
"P0001.png" = "90000001/P0001.webp"
"P0001_2.png" = "90000001/P0001_2.webp"
```

---

## 2. 核心架构决策与合规声明

### 2.1 关键决策：Spine `4.3` 运行时与 `4.2` 测试素材的版本兼容方案

`spine-runtimes` `4.3`（`spine-csharp`）引入了三项底层破坏性变更：
1. **全新解耦 Pose 系统**：`Bone` / `Slot` / `Constraint` 拆分为 `Pose` 与 `AppliedPose`（例如 `PhysicsConstraint.Pose.Mix/Gravity/Wind`，`ConstraintData.GetSetupPose()`）。
2. **JSON / `.skel` 约束结构统一**：`4.2` 顶层分离的 `"ik"`、`"transform"`、`"path"`、`"physics"` 数组在 `4.3` 中被合并进统一的顶层 `"constraints"` 数组（并新增 `slider` 约束），**`spine-csharp 4.3` 原生 `SkeletonJson` 无法直接解析 `4.2` 约束数组**（上述 421 套 Path / 337 套 IK / 215 套 Transform / 10 套 Physics 将直接丢失或抛异常）。
3. **`AnimationState` 混合与保持机制重构**：移除 `TrackEntry.HoldPrevious` 与 `InterruptAlpha`，引入 `TrackEntry.mixInterpolation` 与统一保持计算。

为此，必须在 `EgoGui.Spine` 中**用抽象接口 `ISpineRuntimeBackend` 隔离上游 `spine-csharp` 版本细节**，并在以下三种落地路径中选择一种（**强烈推荐方案 A**）：

| 维度 | **方案 A（推荐）：双运行时隔离 + 文件头自动路由 (`V42` + `V43`)** | 方案 B：仅引 `4.3` 运行时 + 内存 `4.2→4.3` JSON 迁移器 | 方案 C：先锁定 `4.2` 运行时，后续整体切 `4.3` |
| :--- | :--- | :--- | :--- |
| **实现方式** | 通过独立程序集 / `extern alias` 同时封装 `spine-csharp 4.2`（`EgoGui.Spine.V42`）与 `spine-csharp 4.3`（`EgoGui.Spine.V43`）；加载时先窥探 JSON `"spine"` 字段或 `.skel` 头版本号，自动路由到对应后端 | 仅引入 `4.3/spine-csharp`；加载 `4.2` JSON 时先经 `Spine42To43JsonMigrator` 在内存中将 `ik`/`transform`/`path`/`physics` 与对应 Timeline 改写为 `4.3` Schema | 仅引入 `4.2/spine-csharp`，暂不支持 `4.3` 新特性（如 Slider 约束） |
| **`YGOPro3_Spine` 497 套素材还原度** | **100% 像素级原版还原**（Path/IK/Transform/Physics/Clipping 全官方算法，零偏差） | 中高（`.json` 可做近似迁移，但复杂 4.2 Physics/Path 曲线时间轴存在边角行为差异，且**完全无法支持 `4.2 .skel` 二进制文件**） | **100%** |
| **Spine `4.3` 原生支持** | **100% 原生支持**（完整支持 4.3 Pose / Slider / `.skel` 二进制） | **100% 原生支持** | 0%（需后续二次改造） |
| **上层 `EgoGui` / Godot / EgoPro 耦合度** | **零耦合**（全部只依赖 `EgoGui.Spine.Abstractions` 统一接口） | 零耦合 | 若不做抽象层，升级 4.3 时会大面积破坏 API |
| **体积 / 维护成本** | 多 ~180 KB 托管 DLL，接口层约 250 行重复适配代码，极易维护 | 体积最小，但迁移器维护复杂度高且容易出隐蔽动画 Bug | 初期最快，但违背直接适配 `4.3` 目标 |

> [!IMPORTANT]
> **待确认决策点**：在进入 M1 编码阶段前，请确认是否采用 **方案 A（`EgoGui.Spine.V42` + `EgoGui.Spine.V43` 双后端自动路由）**，或明确选择方案 B（纯 `4.3` + 内存 4.2→4.3 JSON 转换器）。无论选哪种，**第 3–6 节的抽象接口、`EgoGui` 渲染管线、Godot 2D/3D 适配器和 EgoPro 业务接入架构 100% 通用不变**。

### 2.2 版权合规与许可证红线（遵循 `AGENTS.md`）

1. **BYOD 零第三方版权资产**：
   - `.external/YGOPro3_Spine` 仅作开发者本机联调与可选冒烟测试，**绝不复制任何 `.json`/`.atlas`/`.webp`/`spine.toml` 到受 Git 追踪目录或发行包**。
   - 单元测试的内置夹具仅使用 **100% 原创极简程序化骨骼 JSON + 4×4 程序化图集**（卡号段 `90000001+`）；涉及 `.external/YGOPro3_Spine` 497 套素材的批量回归测试通过环境变量/目录检测自动跳过（无外部素材时 CI 依然全绿）。
2. **Esoteric Software Spine Runtimes 许可证隔离**：
   - 官方 `spine-csharp` 受 [Spine Runtimes License](https://esotericsoftware.com/spine-runtimes-license) 约束（在最终分发产品中使用官方运行时需遵守其许可证要求）。
   - 因此上游 `spine-csharp` 必须以独立目录/子模块（如 `third_party/spine-runtimes/`）单向引用，**不混入 `EgoGui.Core` 源码**；且 `EgoPro` 在无 Spine 运行时或无外部素材时可编译、可运行，并自动平滑降级为静态立绘 / 卡图演出。
3. **前后端分层边界**：
   - `EgoGui.Core` 与 `EgoGui.Spine`：**100% 引擎无关、零 `Godot.*`、零 `EgoPro.*`**。
   - `EgoPro.Backend`：**100% 纯 C#、零 `Godot.*`**，仅负责 BYOD 目录扫描、`spine.toml` 解析、资源元数据索引及决斗/VN 触发语义。
   - `bridge/`（`EgoPro.GodotBridge`）：负责 `.webp`/`.png` 解码、GPU 纹理上传、`EgoGuiLowLevelDrawer` 网格执行、以及独立 Godot 2D/3D Spine 节点。
   - `frontend/`（GDScript）：仅作薄层场景挂载与输入转发，不持有骨骼或业务状态。

---

## 3. 总体分层架构与模块边界

### 3.1 分层架构与依赖边界图（UML 组件流程图）

```mermaid
flowchart TB
    subgraph L0["Layer 0: 上游运行时层 (独立隔离, 零业务耦合)"]
        SP43["spine-csharp 4.3 (third_party/spine-4.3)"]
        SP42["spine-csharp 4.2 (可选兼容后端 third_party/spine-4.2)"]
    end

    subgraph L1["Layer 1: EgoGui 跨引擎核心层 (egogui/src/*, 零 Godot 依赖)"]
        CORE["EgoGui.Core (UiNodeData.CustomDrawHandle / IEgoCustomDrawer / EgoDrawCmdKind.TexturedMesh / EgoBlendMode)"]
        SP_ABS["EgoGui.Spine (ISpineRuntimeBackend / EgoSpineAsset / EgoSpineInstance / EgoSpineMeshBuilder / EgoUi.Spine)"]
        SP_V43["EgoGui.Spine.V43 (4.3 Pose & Skeleton 适配)"]
        SP_V42["EgoGui.Spine.V42 (4.2 Skeleton 兼容适配)"]
    end

    subgraph L2["Layer 2: EgoPro 纯 C# 后端层 (backend/EgoPro.Backend, 零 Godot 依赖)"]
        MOUNT["ExternalDataMount (BYOD 挂载点 / mods 扫描)"]
        CATALOG["SpineAssetCatalog (解析 config/spine.toml + 散目录扫描 + 卡片/角色 ID 映射)"]
        TRIG["Duel / VN Trigger Intent (召唤特写 / 口上立绘 / 大厅壁纸事件)"]
    end

    subgraph L3["Layer 3: Godot 4.7.2 C# 桥接渲染层 (bridge/spine & bridge/ui)"]
        LOADER["GodotSpineAssetService (后台线程 JSON/WebP 解码 + 主线程分帧 GPU 上传 + LRU 缓存)"]
        DRAWER["EgoGuiLowLevelDrawer (扩展 TexturedMesh + 池化子 CanvasItem RID + PMA/Blend/TwoColor Shader)"]
        NODE2D["GodotSpineCanvasNode (独立 Node2D 渲染器, 支持 Tool 编辑器预览)"]
        NODE3D["GodotSpineStage3D (HD-2D ArrayMesh 3D 立体决斗场/箱庭舞台)"]
        SHADERS["Godot Shaders (spine_canvas_pma.gdshader & spine_spatial_pma.gdshader)"]
    end

    subgraph L4["Layer 4: EgoPro 场景与 UI 消费层"]
        CUTIN["DuelHudPrompts (召唤特写: 属性背景 + Spine + 名牌)"]
        VN["DuelVnEgoUiHost (Gal/VN 口上多轨动态立绘)"]
        LOBBY["MainLobbyViews (大厅动态壁纸)"]
        VIEWER["SpinePreviewPanel (卡组放大灯箱 + CutinViewer 497 素材调试廊)"]
        ARENA3D["DuelArena3D (HD-2D 3D 怪兽投影, M5 可选)"]
    end

    SP43 --> SP_V43
    SP42 --> SP_V42
    SP_V43 --> SP_ABS
    SP_V42 --> SP_ABS
    CORE --> SP_ABS

    MOUNT --> CATALOG
    CATALOG --> TRIG

    SP_ABS --> LOADER
    CATALOG --> LOADER
    LOADER --> DRAWER
    LOADER --> NODE2D
    LOADER --> NODE3D
    SHADERS --> DRAWER
    SHADERS --> NODE2D
    SHADERS --> NODE3D

    DRAWER --> CUTIN
    DRAWER --> VN
    DRAWER --> LOBBY
    DRAWER --> VIEWER
    NODE3D --> ARENA3D
    TRIG --> CUTIN
    TRIG --> VN
```

### 3.2 模块落盘规划

| 工程 / 目录 | 职责 | 对 Godot 依赖 | 对 EgoPro 依赖 |
| :--- | :--- | :--- | :--- |
| `third_party/spine-csharp-4.3/` (及可选 `4.2`) | 上游官方 `spine-csharp` 源码（独立 `.csproj`，`Nullable` 隔离，禁止直接改写业务） | 无 | 无 |
| `egogui/src/EgoGui.Core/`（增量扩展） | `UiNodeKind.CustomDraw`、`UiNodeData.CustomDrawHandle`、`IEgoCustomDrawer`、`EgoDrawCmdKind.TexturedMesh`、`EgoBlendMode`、`EgoMeshFlags`、`EgoDrawBuffer.AddTexturedMesh` | 无 | 无 |
| `egogui/src/EgoGui.Spine/`（新增） | 跨引擎 Spine 适配库：`ISpineRuntimeBackend`、`SpineVersionDetector`、`EgoSpineAtlasResolver`、`EgoSpineController`、`EgoSpineMeshBuilder`（含 Clipping & 0-GC 顶点池）、`EgoSpineFitLayout`、`EgoUi.Spine(...)` 扩展组件 | 无 | 无 |
| `backend/EgoPro.Backend/Spine/`（新增） | `SpineAssetDescriptor`、`SpineTomlParser`、`SpineAssetCatalog`（接入 `ExternalDataMount`，支持 `textures/spine/`、`config/spine.toml`、`mods/<id>/assets/spine/`） | 无 | 仅后端自身 |
| `bridge/spine/`（新增） | `GodotSpineTextureRegistry`、`GodotSpineAssetService`（异步加载 + LRU 缓存）、`GodotSpineShaderCache`、`GodotSpineCanvasNode`、`GodotSpineStage3D`、`SpineCutInPlaybackController` | 依赖 `Godot.*` | 依赖 `EgoPro.Backend` + `EgoGui.Spine` |
| `bridge/ui/EgoGuiLowLevelDrawer.cs`（增量扩展） | 消费 `EgoDrawCmdKind.TexturedMesh`，维护池化子 `CanvasItem` RID 与 PMA/Blend/TwoColor 材质切换 | 依赖 `Godot.*` | 仅 UI 桥接 |
| `frontend/shaders/`（新增） | `spine_canvas_pma.gdshader`（2D PMA + Blend + TwoColor）、`spine_spatial_pma.gdshader`（3D HD-2D PMA + Depth/AlphaClip） | Godot Shader | 无 |

---

## 4. 核心 UML 类图与接口设计

### 4.1 跨层核心 UML 类图 (`classDiagram`)

```mermaid
classDiagram
    direction TB

    class EgoDrawCmdKind {
        <<enumeration>>
        SdfRect
        Text
        Image
        Line
        PushClip
        PopClip
        TexturedMesh
    }

    class EgoBlendMode {
        <<enumeration>>
        Normal
        Additive
        Multiply
        Screen
    }

    class EgoMeshFlags {
        <<enumeration>>
        None
        PremultipliedAlpha
        TwoColorTint
    }

    class IEgoCustomDrawer {
        <<interface>>
        +EmitDrawCommands(drawBuffer, layoutRect, opacity, zIndex)
    }

    class EgoDrawBuffer {
        +Commands ReadOnlySpan~EgoDrawCmd~
        +Vertices ReadOnlySpan~EgoDrawVertex~
        +Indices ReadOnlySpan~uint~
        +AddTexturedMesh(vertices, indices, textureId, blendMode, flags, darkTint, zIndex)
    }

    class ISpineTextureLoader {
        <<interface>>
        +ResolveTextureId(atlasPagePath, imageRemap) ulong
        +ReleaseTexture(textureId)
    }

    class ISpineRuntimeBackend {
        <<interface>>
        +SupportedMajorMinor string
        +LoadSkeletonAsset(skeletonBytes, isBinary, atlasText, imageRemap, texLoader) ISpineSkeletonAsset
    }

    class ISpineSkeletonAsset {
        <<interface>>
        +SpineVersion string
        +Bounds EgoRect
        +AnimationNames IReadOnlyList~string~
        +SkinNames IReadOnlyList~string~
        +CreateInstance() ISpineSkeletonInstance
        +Dispose()
    }

    class ISpineSkeletonInstance {
        <<interface>>
        +Asset ISpineSkeletonAsset
        +TimeScale float
        +SetAnimation(trackIndex, animationName, loop) bool
        +AddAnimation(trackIndex, animationName, loop, delay) bool
        +SetEmptyAnimation(trackIndex, mixDuration)
        +SetSkin(skinName) bool
        +Update(deltaSeconds)
        +ComputeBounds(outBounds)
        +BuildMeshBatches(builder, transform, opacity, flipY)
        +OnTrackComplete Action~int, string~
        +OnSpineEvent Action~string, int, float, string~
    }

    class EgoSpineMeshBuilder {
        -float[] _worldVertScratch
        -EgoDrawVertex[] _vertexScratch
        -uint[] _indexScratch
        +BeginFrame()
        +AppendBatch(textureId, blendMode, flags, darkTint, verts, indices)
        +FlushToDrawBuffer(drawBuffer, zIndex)
        +FlushToGodot2D(targetCanvas, ridPool, texMap, shaderCache, clipRect)
        +FlushToGodot3D(arrayMesh, texMap, materialCache)
    }

    class EgoSpineDrawer {
        -ISpineSkeletonInstance _instance
        -EgoSpineFitMode _fitMode
        -EgoSpineMeshBuilder _builder
        +EmitDrawCommands(drawBuffer, layoutRect, opacity, zIndex)
    }

    class SpineAssetCatalog {
        -Dictionary~string, SpineAssetDescriptor~ _byKey
        +ScanExternalRoot(rootDir) int
        +LoadSpineToml(tomlPath, texturesBaseDir) int
        +TryGetByCardId(cardId, outDescriptor) bool
        +TryGetByCharacterId(charId, outDescriptor) bool
    }

    class GodotSpineAssetService {
        -SpineAssetCatalog _catalog
        -LinkedList~string~ _lruOrder
        -Dictionary~string, CachedSpineEntry~ _cache
        +RequestAssetAsync(assetKey, generation, ct) Task~ISpineSkeletonAsset~
        +PumpMainThreadUploads(maxPerFrame)
        +PrewarmCard(cardId)
        +TrimMemory(maxEntries)
    }

    class GodotSpineCanvasNode {
        +AssetKey string
        +AnimationName string
        +Loop bool
        +FitMode EgoSpineFitMode
        +Play(animationName, loop)
        +_Process(delta)
        +_Draw()
    }

    class GodotSpineStage3D {
        +AssetKey string
        +PixelsPerUnit float
        +BillboardMode int
        +CastShadow bool
        +_Process(delta)
        +RebuildArrayMesh()
    }

    IEgoCustomDrawer <|.. EgoSpineDrawer
    EgoSpineDrawer --> ISpineSkeletonInstance : drives
    EgoSpineDrawer --> EgoSpineMeshBuilder : builds mesh
    EgoSpineMeshBuilder ..> EgoDrawBuffer : writes TexturedMesh
    EgoDrawBuffer --> EgoDrawCmdKind : emits
    EgoDrawBuffer --> EgoBlendMode : tags
    EgoDrawBuffer --> EgoMeshFlags : tags

    ISpineRuntimeBackend ..> ISpineSkeletonAsset : creates
    ISpineRuntimeBackend ..> ISpineTextureLoader : resolves textures
    ISpineSkeletonAsset ..> ISpineSkeletonInstance : instantiates

    GodotSpineAssetService --> SpineAssetCatalog : queries
    GodotSpineAssetService --> ISpineRuntimeBackend : routes V42 or V43
    GodotSpineAssetService ..|> ISpineTextureLoader : uploads WebP/PNG
    GodotSpineCanvasNode --> GodotSpineAssetService : requests
    GodotSpineCanvasNode --> EgoSpineMeshBuilder : renders 2D
    GodotSpineStage3D --> GodotSpineAssetService : requests
    GodotSpineStage3D --> EgoSpineMeshBuilder : renders 3D
```

### 4.2 `EgoGui.Core` 最小侵入式扩展设计（守住 DOD 零 GC 铁律）

核对现状代码（[`UiNodeArena.cs`](../egogui/src/EgoGui.Core/UiNodeArena.cs)、[`EgoLayoutSolver.cs`](../egogui/src/EgoGui.Core/EgoLayoutSolver.cs)、[`EgoDrawBuffer.cs`](../egogui/src/EgoGui.Core/EgoDrawBuffer.cs)）后，设计如下**零 GC、零耦合、零帧延迟**扩展点：

1. **保持 `UiNodeData` 为纯非托管 DOD Struct**：
   - `UiNodeKind` 新增 `CustomDraw = 10`。
   - `UiNodeData` 仅新增 1 个 `public int CustomDrawHandle;`（默认 `-1`），**绝不在 `UiNodeData` 中放任何引用类型字段**，维持 `UiNodeArena` 0 GC 扫描与 O(1) 帧重置特性。
2. **帧内同帧精确排版回填（0 帧延迟）**：
   - `EgoUi` 内部维护复用数组 `_customDrawers[]`（`BeginFrame()` 仅 `_customDrawerCount = 0`，零分配）。
   - 组件层调用 `ui.CustomDraw(id, IEgoCustomDrawer drawer)`（`EgoGui.Spine` 封装为一行 `ui.Spine(id, spineInstance, options)`）。
   - 当 `EgoLayoutSolver.EmitSubtree(...)`（[`EgoLayoutSolver.cs`](../egogui/src/EgoGui.Core/EgoLayoutSolver.cs)）遍历到 `UiNodeKind.CustomDraw` 时，此时**当前帧最终 `node.LayoutRect`、`opacity`、`ZIndex` 以及祖先 `PushClip` 均已就绪**，直接回调 `drawer.EmitDrawCommands(drawBuffer, rect, opacity, style.ZIndex)`。
   - **天然收益**：窗口缩放、首帧召唤特写、滚动容器裁剪、悬浮框叠层（`ZIndex`）、透明度淡入淡出（`Opacity`）全部 **0 帧延迟严丝合缝**！
3. **`EgoDrawBuffer` 通用纹理网格指令**：
   - `EgoDrawCmdKind` 新增 `TexturedMesh`。
   - `EgoDrawCmd` 新增轻量字段：`int MeshVertexOffset`、`int MeshVertexCount`、`int MeshIndexOffset`、`int MeshIndexCount`、`EgoBlendMode BlendMode`、`EgoMeshFlags MeshFlags`、`EgoColor DarkColor`（利用每槽位统一暗色的特性，复用 20 字节 `EgoDrawVertex(X, Y, U, V, Rgba)`，无需膨胀顶点结构！）。
   - 注意：`EgoGuiCanvasHost` 默认设置 `_ui.DrawBuffer.EmitTessellatedMesh = false`（[`EgoGuiCanvasHost.cs`](../bridge/ui/EgoGuiCanvasHost.cs)），所以普通 `SdfRect` 依旧不写入 `_vertices/_indices`，唯有 `AddTexturedMesh(...)` 写入复用的 `_meshVertices` / `_meshIndices` 池，二者互不干扰。

---

## 5. 端到端数据流、时序与状态机 UML 图

### 5.1 异步资源加载与逐帧渲染时序图 (`sequenceDiagram`)

```mermaid
sequenceDiagram
    autonumber
    participant Caller as 业务层 (Duel/VN/Lobby/Viewer)
    participant Catalog as SpineAssetCatalog (Backend 纯 C#)
    participant Service as GodotSpineAssetService (Bridge)
    participant Worker as 后台 IO 线程池
    participant Runtime as ISpineRuntimeBackend (V42/V43)
    participant Builder as EgoSpineMeshBuilder (0-GC)
    participant Drawer as EgoGuiLowLevelDrawer / Godot Node

    Caller->>Service: RequestPlay(cardId, animName, generation++)
    Service->>Catalog: TryGetByCardId(cardId)
    Catalog-->>Service: SpineAssetDescriptor (json, atlas, img remap)

    alt LRU 缓存命中
        Service-->>Caller: 立即返回缓存 ISpineSkeletonAsset
    else 缓存未命中 (异步加载)
        Service->>Worker: 投递读取任务 (携带 generation)
        Worker->>Worker: 读取 .json/.skel + .atlas 文本
        Worker->>Worker: 检测 Spine 版本头 ("4.2.*" / "4.3.*")
        Worker->>Worker: 按 [spine.img] 将 *.png 重映射为 *.webp 并解码 Image
        Worker-->>Service: 返回原始字节 + 已解码 CPU Image 列表
        Note over Service: 主线程 _Process 分帧预算上传 (避免卡顿)
        Service->>Service: 校验 generation 未过期
        Service->>Service: ImageTexture.CreateFromImage + RegisterTexture (ulong)
        Service->>Runtime: LoadSkeletonAsset(bytes, atlas, remap, texLoader)
        Runtime-->>Service: ISpineSkeletonAsset (写入 LRU 缓存)
        Service-->>Caller: 回调就绪 (创建 ISpineSkeletonInstance)
    end

    loop 每帧 _Process / BuildUiFrame(dt)
        Caller->>Runtime: instance.Update(dt) (AnimationState + Physics + WorldTransform)
        Caller->>Drawer: ui.Spine(id, instance, fitOptions)
        Note over Drawer: EgoLayoutSolver 计算精确 LayoutRect
        Drawer->>Builder: BuildMeshBatches(layoutRect, opacity, flipY=true)
        Builder->>Builder: 遍历 DrawOrder Slots (Region / Mesh / Clipping)
        Builder->>Builder: 按 (TextureId, BlendMode, TwoColor) 合并 Sub-Batch
        Builder-->>Drawer: 写入 EgoDrawBuffer (TexturedMesh 指令)
        Drawer->>Drawer: 分配池化子 CanvasItem RID + 绑定 PMA/Blend 材质 + 提交三角数组
    end
```

### 5.2 PMA + 混合模式 + 裁切渲染管线流程图 (`flowchart LR`)

```mermaid
flowchart LR
    START["开始帧内 Spine 绘制 (已获 LayoutRect 与 Opacity)"] --> FIT["计算自适应变换矩阵 (AutoFitContain / Cover / Manual + Y轴翻转)"]
    FIT --> ITER["按 Skeleton.DrawOrder 顺序遍历每个 Slot"]
    ITER --> ATT{"Attachment 类型判断"}

    ATT -->|"ClippingAttachment"| CLIP_ON["SkeletonClipping.ClipStart (写入多边形裁切区)"]
    ATT -->|"RegionAttachment"| REG["ComputeWorldVertices (4 顶点 + 固定 6 索引)"]
    ATT -->|"MeshAttachment"| MESH["ComputeWorldVertices (N 顶点 + Triangles 索引)"]
    ATT -->|"null / 透明"| CLIP_END

    REG --> COLOR["计算 LightRgba (PMA 预乘 RGB*A) 与 DarkRgba"]
    MESH --> COLOR

    COLOR --> IS_CLIP{"当前处于 Clipping 状态?"}
    IS_CLIP -->|"是"| DO_CLIP["SkeletonClipping.ClipTriangles (0-GC 复用缓冲输出裁剪三角网)"]
    IS_CLIP -->|"否"| DIRECT["直接输出世界坐标三角网"]

    DO_CLIP --> BATCH["检查 Batch Key: (TextureId, BlendMode, HasDarkColor, DarkRgba)"]
    DIRECT --> BATCH

    BATCH --> MERGE{"与上一批 Key 相同?"}
    MERGE -->|"相同"| APPEND["追加到当前 Sub-Batch (减少 Draw Call)"]
    MERGE -->|"不同"| FLUSH_NEW["封口上一批, 开启新 Sub-Batch"]

    APPEND --> CLIP_END["SkeletonClipping.ClipEnd(slot)"]
    FLUSH_NEW --> CLIP_END
    CLIP_ON --> CLIP_END

    CLIP_END --> MORE{"还有下一个 Slot?"}
    MORE -->|"是"| ITER
    MORE -->|"否"| OUT{"目标渲染后端"}

    OUT -->|"EgoGui"| OUT_EGO["写入 EgoDrawBuffer.AddTexturedMesh (严格画家顺序)"]
    OUT -->|"Godot 2D"| OUT_2D["池化子 CanvasItem RID + spine_canvas_pma.gdshader + CanvasItemAddTriangleArray"]
    OUT -->|"Godot 3D"| OUT_3D["ArrayMesh 多 Surface + spine_spatial_pma.gdshader (HD-2D 立体舞台)"]
```

### 5.3 召唤特写 / VN 立绘播放状态机图 (`stateDiagram-v2`)

```mermaid
stateDiagram-v2
    [*] --> Idle

    Idle --> LoadingAsync : 触发召唤/切换立绘 (generation++)
    Idle --> Playing : 命中热缓存 (Prewarm/LRU Hit)

    state LoadingAsync {
        [*] --> IoAndDecode : 后台线程读文件与解码 WebP
        IoAndDecode --> GpuUpload : 主线程分帧上传纹理
        GpuUpload --> BuildSkeleton : 解析 SkeletonData 与 Atlas
    }

    LoadingAsync --> FallbackStatic : 无 Spine 素材 / 解析失败 / 超时
    LoadingAsync --> LoadingAsync : 新请求抢占 (generation++, 丢弃旧结果)
    LoadingAsync --> Playing : 资源就绪且 generation 匹配
    LoadingAsync --> Idle : 外部主动取消 / 切换场景

    state Playing {
        [*] --> FadeIn : 入场淡入 (0.12s - 0.18s)
        FadeIn --> ActiveAnim : 正常驱动 AnimationState.Update(dt)
        ActiveAnim --> Crossfade : VN 切换表情/动作 (Track 0/1 混合)
        Crossfade --> ActiveAnim : 混合完成
    }

    Playing --> LoadingAsync : 新召唤打断 (generation++)
    Playing --> FadeOut : 非循环动画 Complete 或 12s 安全超时或主动隐藏
    FallbackStatic --> FadeOut : 静态卡图特写时长结束

    FadeOut --> Idle : 淡出完成 (实例回收, SkeletonData 保留于 LRU)
    Idle --> [*] : 节点退出树 (_ExitTree 释放 GPU 纹理与 RID)
```

---

## 6. Godot 4.7.2 双路径渲染细化设计

### 6.1 路径一：`EgoGui` 内嵌渲染（升级 `EgoGuiLowLevelDrawer`）

核对 [`EgoGuiLowLevelDrawer.cs`](../bridge/ui/EgoGuiLowLevelDrawer.cs) 现状：
- 普通 UI 帧（无 `TexturedMesh` 指令）完全走现有单 `canvasRid` 快速路径（**零回归、零额外 RID**）。
- 当本帧指令流包含 `EgoDrawCmdKind.TexturedMesh`（如大厅壁纸、召唤特写、VN 立绘、预览窗）时，切换为 **分层池化子 `CanvasItem` RID 模式**：
  1. 维护轻量池 `List<Rid> _layerRids`（挂在 `target.GetCanvasItem()` 下，`_ExitTree()` 时统一 `RenderingServer.FreeRid`）。
  2. 每帧首部仅 `CanvasItemClear(rid)`，不重新创建 RID；按遇到材质切换的顺序递增分配层索引 `layerCursor`：
     - **Layer 0**（默认 UI 材质）：位于 Spine 后方的 UI（如召唤特写暗幕、属性光效底板）。
     - **Layer 1**（`spine_canvas_pma_normal.gdshader`）：Spine Normal PMA 网格批次（497 套测试素材 100% 仅需 1 个材质层，哪怕多页图集也可在同一子 RID 上连续多次 `CanvasItemAddTriangleArray(..., textureRid)`，按页合批）。
     - **Layer 2**（按需切换 `Additive` / `Multiply` / `Screen` 或 `TwoColorTint` 材质）：仅当某 Slot 切换混合模式或开启暗色染色时才切层。
     - **Layer 3**（默认 UI 材质）：位于 Spine 前方的 UI（名牌、ATK/DEF、跳过按钮、对话字幕框、菜单弹窗）。
  3. **裁剪对齐**：当 Spine 位于 `EgoGui` 滚动区或卡片框（`PushClip`）内部时，对对应子 `CanvasItem` 设置 `CanvasItemSetClip(childRid, true)` + `CanvasItemSetCustomRect(childRid, true, clipRect)`，**硬件剪刀裁剪零 CPU 顶点切分开销**！
  4. **Two-Color Tint 零膨胀优化**：因为 Spine 的 `DarkColor` 是**逐 Slot 常量**而非逐顶点变化，当某 Slot 启用 `TwoColorTint` 时，通过子 RID 调用 `CanvasItemSetInstanceShaderParameter(rid, "dark_color", darkCol)`（仅 1 / 497 套测试素材触发），99.8% 普通 Slot 保持零额外顶点属性与极速合批。

### 6.2 路径二：独立 Godot 4.7.2 C# 场景节点（脱离 `EgoGui` 也能用）

为了满足纯 Godot 2D/3D 场景与编辑器可视化摆放需求，额外提供两个零 GDExtension 的独立 C# 节点（均支持 `[Tool]` 编辑器实时预览）：

1. **`GodotSpineCanvasNode : Node2D`**（`bridge/spine/GodotSpineCanvasNode.cs`）：
   - 直接复用同一个 `EgoSpineMeshBuilder` + 子 `CanvasItem` RID 池，可在任意 Godot 2D 场景中挂载、使用 `Node2D` 变换/缩放/Modulate、绑定 `[Signal] AnimationCompleted(int track, string name)` 与 `[Signal] SpineEventFired(string name, int intVal, float floatVal, string strVal)` 供 GDScript 监听。
2. **`GodotSpineStage3D : Node3D`**（`bridge/spine/GodotSpineStage3D.cs`）：
   - 面向 EgoPro 的 **HD-2D + Voxel 3D 立体决斗场与箱庭场景**（契合 [`ART_STYLE_HD2D_VOXEL.md`](./ART_STYLE_HD2D_VOXEL.md)）。
   - 内部持有 `MeshInstance3D` + 复用 `ArrayMesh`，按 `(TextureId, BlendMode)` 写入多个 Surface，**Z 轴微步进偏移**（每 Slot `+0.0002f` 防止 3D 透视深度冲突 Z-fighting），`FlipY = false`（Godot 3D 与 Spine 同为 Y-Up），支持 Y 轴公告板（Billboard）与 `PhantomCamera3D` 移轴景深兼容。

### 6.3 Godot 4.7.2 专用 PMA + Two-Color Tint 着色器设计

**1. 2D 着色器 `frontend/shaders/spine_canvas_pma.gdshader`**（通过 4 份轻量变体或 `render_mode` 宏覆盖 `blend_premul_alpha` / `blend_add` / `blend_mul` / Screen）：

```glsl
shader_type canvas_item;
render_mode blend_premul_alpha;

instance uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0); // a > 0.5 启用 Two-Color Tint

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    // 顶点 COLOR 已在 CPU 端按 Spine PMA 规则预乘 alpha:
    // light = vec4(r * a, g * a, b * a, a)
    if (dark_color.a > 0.5) {
        // Spine 官方 PMA Two-Color Tint 公式:
        // rgb = tex.rgb * light.rgb + (vec3(tex.a) - tex.rgb) * dark.rgb * light.a
        float out_a = tex.a * COLOR.a;
        vec3 rgb = tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a;
        COLOR = vec4(rgb, out_a);
    } else {
        COLOR = tex * COLOR;
    }
}
```

**2. 3D HD-2D 着色器 `frontend/shaders/spine_spatial_pma.gdshader`**：
- 使用 `render_mode unshaded, cull_disabled, blend_premul_alpha, depth_draw_opaque;`（或透明排序模式 `depth_draw_never` + 固定 `render_priority`），配合 `alpha_scissor` 可选阴影投射通道，确保与体素场景光照/景深自然融合且无黑边。

---

## 7. EgoPro 五大业务场景接入设计

| 场景 | 现有接入点 | 升级设计 | 降级与性能策略 |
| :--- | :--- | :--- | :--- |
| **1. 决斗召唤特写（Summon Cut-In）** | [`DuelHudPrompts.cs`](../bridge/ui/duel/DuelHudPrompts.cs) (`RenderSummonCutIn`) | 参考 MDPro3 + YGOPro3：全屏轻暗幕 + 召唤类型主题斜切光带背景 + **居中 `ui.Spine(...)` 动态怪兽立绘**（自适应 `75% W × 80% H`）+ 底部浮雕名牌/ATK/DEF；复用卡组内已知高阶怪兽在开局/抽卡时 `PrewarmCard(cardId)` 预热 | 1) 无 Spine 素材或仍在加载时瞬间回退现有高清卡图特写，绝不卡死动画队列背压；2) 沿用 YGOPro3 `generation` 抢占取消与 `12s` 超时硬兜底；3) 设置项独立控制「决斗/观战/回放」开关 |
| **2. Gal/VN 口上差分立绘舞台** | `bridge/ui/DuelVnEgoUiHost.cs` | 抽象统一立绘槽 `IVnPortraitRenderer`（静态 PNG/WebP 差分 与 Spine 动态立绘并存）：`Track 0` 循环待机呼吸，`Track 1` 按 EraScript 口上指令播放表情/动作差分，支持跨动画 Mix 混合与嘴型事件回调 | EraScript 外部项目仅需在 `mods/<id>/assets/spine/` 放置 `.json/.skel + .atlas + .webp` 即可无代码热挂载 |
| **3. 大厅动态壁纸（Live Wallpaper）** | `bridge/ui/MainLobbyViews.cs` | 背景层插入 `ui.Spine("lobby_wp", ...)`（`AutoFitCover` 满屏裁切 + 低饱和暗角蒙版），支持切换角色/怪兽时平滑淡入淡出（参考 MDPro3 `ShowWallpaper`） | 移动端低功耗模式 / 设置关闭动态壁纸时零加载、零更新 |
| **4. 鉴赏廊 & 卡片灯箱预览（CutinViewer）** | `bridge/ui/DeckEditorViews.cs` + 新增独立调试面板 `SpineGalleryPanel` | 卡片放大灯箱检测 `Catalog.HasSpine(cardId)` 自动显示「动态演出」切换按钮；独立鉴赏调试页支持搜索/浏览本地挂载的全部 497 套素材、切动画、切皮肤、调速、开关 Bounds/Mesh 线框与实时显示 DrawCall/顶点数/GC | **作为 M2/M3 核心验收工具**，肉眼与自动脚本双重验证全部 497 套素材 |
| **5. HD-2D 3D 决斗场怪兽投影（M5 可选）** | `frontend/duel/` + `bridge/spine/GodotSpineStage3D.cs` | 当怪兽召唤到 3D 体素决斗盘且配置允许时，以 `GodotSpineStage3D` 替代静态 `Sprite3D` 投影，待机循环 + 攻击/发动效果触发动作 | 严格受限于同屏活跃 Spine 数量上限（如桌面 ≤ 6，移动端 ≤ 2），超出自动回退静态 `Sprite3D` |

---

## 8. 关键技术难点与防坑清单

| # | 风险 / 坑点 | 根因 | 明确防坑措施 |
| :--- | :--- | :--- | :--- |
| 1 | **Spine 4.2 素材在 4.3 运行时崩溃或动画错乱** | `YGOPro3_Spine` 497 套全部是 `4.2.08–4.2.43`，`4.3` 合并了约束数组并重构 Pose | 采用 `ISpineRuntimeBackend` 抽象 + 版本头探测；默认推荐方案 A（`V42`+`V43` 双后端自动路由） |
| 2 | **贴图边缘黑框 / 脏边** | 100% 素材 `pma:true`，而 Godot 默认 `CanvasItem` 是 Straight Alpha 混合 | 专用 `spine_canvas_pma.gdshader`（`blend_premul_alpha`），CPU 顶点色按 `(r*a, g*a, b*a, a)` 预乘；同时解析 `.atlas` 的 `pma:true/false` 字段兼容非 PMA Mod 素材 |
| 3 | **Y 轴倒置 & 三角形背面剔除消失** | Spine 为 Y-Up，EgoGui / Godot 2D 为 Y-Down，直接翻 Y 会反转三角形绕序 | 2D 管线在 `EgoSpineMeshBuilder` 内统一应用 `Y = centerY - (worldY - pivotY) * scale` 并在必要时对调每三角 `(i1, i2)`；3D 着色器启用 `cull_disabled` |
| 4 | **`.atlas` 找不到 `.png` 文件** | `.atlas` 页名全写 `*.png`，磁盘全是 `*.webp` | 四级解析：`spine.toml` `[spine.img]` → 原路径 → 同名 `.webp`/`.png`/`.jpg` → 目录大小写不敏感匹配 |
| 5 | **超大骨骼画布飞出屏幕或缩成 1 像素** | 实测部分素材 `width/height > 7000` 且 `x/y < -3800` | `EgoSpineFitLayout`：优先取 `SkeletonData` 默认包围盒，若缺失则取首帧 `SetupPose` 计算 `ComputeBounds`，按 `scale = min(rectW * fillRatio / max(bw, 1), rectH * fillRatio / max(bh, 1))` 精确居中 |
| 6 | **连续召唤竞态 & 动画卡死队列** | 异步加载耗时导致旧召唤回调覆盖新召唤，或某些循环/异常动画永不触发 `Complete` | 严格沿用 YGOPro3 模式：单调递增 `generation` 令牌校验 + 召唤特写强制 `loop = false` + `12s` 硬超时自动收尾 |
| 7 | **移动端 / Android 显存爆炸（OOM）** | 多页 2K/4K `.webp` 解压后单套骨骼可占 16–64 MB 显存，497 套不可全量常驻 | `GodotSpineAssetService` 强制有界 LRU 显存缓存（桌面默认上限 24 套 / ~256 MB，移动端上限 6 套 / ~64 MB），淘汰时立即释放 `ImageTexture` 并通知 `EgoGuiCanvasHost` 注销纹理 ID |
| 8 | **每帧 GC 抖动与帧率波动** | 每帧 `new float[]`、`new Vector2[]`、`ToArray()` 拷贝 | `EgoSpineMeshBuilder` 全程复用内部缓冲池；仅在最终提交 Godot `RenderingServer` 边界复用定长数组池（按 2 的幂分桶），确保核心构建阶段 **0 B/frame 托管分配** |
| 9 | **`EgoGui` 空闲休眠导致 Spine 静止不动** | 若未来 `EgoGui` 启用脏帧休眠，动画帧需持续唤醒重绘 | `ui.Spine(...)` 在实例处于活跃播放状态时标记本帧有持续动画（请求持续 `QueueRedraw()`），暂停/隐藏时自动停止唤醒 |

---

## 9. 分阶段开发路线图与验收门禁（M0–M5）

### 阶段规划总览

| 阶段 | 核心目标 | 主要新增 / 修改文件 | 验收标准（Definition of Done） |
| :--- | :--- | :--- | :--- |
| **M0：依赖引入与契约冻结** | 确定 4.2/4.3 方案（A 或 B）；接入 `third_party/spine-csharp-*`；冻结 `EgoGui.Core` 扩展接口 | `third_party/spine-csharp-*`、`egogui/src/EgoGui.Core/UiNodeArena.cs`、`EgoDrawBuffer.cs`、`EgoLayoutSolver.cs`、`EgoUi.cs` | `dotnet build EgoPro.csproj` 0 错误；现有全部 `EgoGui` 单元测试全绿；未引入任何 `Godot.*` 到 `EgoGui.Core` |
| **M1：`EgoGui.Spine` 核心与无头测试** | 完成 `ISpineRuntimeBackend`（V43 + V42）、`EgoSpineMeshBuilder`（含 `SkeletonClipping` + Sub-Batch + AutoFit）、`SpineAssetCatalog`（Backend 纯 C# 解析 `spine.toml`） | `egogui/src/EgoGui.Spine/*`、`backend/EgoPro.Backend/Spine/*`、`tests/EgoPro.Backend.Tests/Spine/*` | 1) 原创夹具单元测试全绿；2) **本地冒烟测试自动遍历 `.external/YGOPro3_Spine` 全部 497 套素材**：JSON/Atlas/WebP 映射加载 **497 / 497 成功（0 崩溃）**，无头驱动 `Update(0.016f) × 30 帧` + `BuildMeshBatches` 全部输出合法顶点数与包围盒（CI 无该目录时自动 `Skip`） |
| **M2：Godot 4.7.2 2D 渲染与 `EgoGui` 深度合流** | 扩展 `EgoGuiLowLevelDrawer` 消费 `TexturedMesh` + 池化子 `CanvasItem` RID；落地 `spine_canvas_pma.gdshader`、`GodotSpineAssetService`（异步 WebP + LRU）与 `GodotSpineCanvasNode` | `bridge/spine/*`、`bridge/ui/EgoGuiLowLevelDrawer.cs`、`bridge/ui/EgoGuiCanvasHost.cs`、`frontend/shaders/spine_canvas_pma.gdshader` | 1) 在 `EgoGui` 夹层（背后 UI → Spine → 前景文字/按钮）中严格画家顺序正确；2) PMA 边缘无黑框；3) 14 套含 `ClippingAttachment`、112 套多页图集、1 套 `Two-Color Tint` 视觉校验通过；4) 场景退出 `_ExitTree()` 无 RID/Texture 泄漏 |
| **M3：鉴赏调试廊（CutinViewer）与召唤特写接入** | 落地独立 `SpineGalleryPanel`（测试全部 497 套）并升级 `DuelHudPrompts.RenderSummonCutIn` + `ExternalDataMount` 自动发现 `spine.toml` | `bridge/ui/duel/DuelHudPrompts.cs`、`bridge/ui/SpineGalleryPanel.cs`、`backend/EgoPro.Backend/ExternalDataMount.cs` | 1) 决斗召唤拥有 Spine 素材的怪兽时自动播放动态特写，无素材时无缝回退静态卡图；2) 连续快速召唤触发 `generation` 抢占不串画面；3) 设置项支持开关；4) 60 FPS 下稳态每帧核心构建分配 ≈ 0 B |
| **M4：VN 口上立绘舞台 + 大厅动态壁纸** | `DuelVnEgoUiHost` 接入多轨 Spine 表情/动作混合；`MainLobbyViews` 支持动态壁纸与淡入淡出 | `bridge/ui/DuelVnEgoUiHost.cs`、`bridge/ui/MainLobbyViews.cs` | 静态立绘与 Spine 立绘在 VN 舞台同一接口无缝切换；大厅切换壁纸内存平稳无上涨 |
| **M5：HD-2D 3D 立体舞台适配（可选扩展）** | 完成 `GodotSpineStage3D` + `spine_spatial_pma.gdshader`，支持在 3D 体素决斗盘与箱庭场景挂载 Spine 角色/怪兽 | `bridge/spine/GodotSpineStage3D.cs`、`frontend/shaders/spine_spatial_pma.gdshader` | 在 Godot 4.7 Forward+ 3D 决斗盘内与体素深度、移轴景深相机兼容，无 Z-fighting 与黑边 |

---

## 10. 下一步确认事项（开始 M0 编码前）

在动手修改任何代码或拉取上游 `spine-csharp` 前，建议确认以下 3 项：

1. **版本兼容策略选择（核心）**：采用 **方案 A（`spine-csharp 4.3` + `4.2` 双后端隔离按文件头自动路由，推荐）**，还是 **方案 B（仅引入 `4.3` + 内存 4.2→4.3 JSON 迁移器）**？
2. **外部目录自动发现约定**：除 `.external/YGOPro3_Spine`（开发调试默认探测路径）外，正式 BYOD 发行版是否约定优先扫描 `<ExternalDataRoot>/textures/spine/` + `<ExternalDataRoot>/config/spine.toml` 以及 `mods/<id>/assets/spine/`？
3. **首个实战交付里程碑**：确认后将严格按 **M0 → M1（497 套素材无头全量解析冒烟通过）→ M2（EgoGui + Godot 2D 实机渲染）→ M3（召唤特写 + 鉴赏廊）** 顺序推进。
