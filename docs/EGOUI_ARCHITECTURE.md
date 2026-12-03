# EgoUI / EgoGui 架构说明（已全面迁入独立引擎 `C:\RiderProject\EgoGui`）

> **现状更新**：旧版 `backend/EgoPro.UI` 与 `packages/EgoGui` 已永久移除，全部界面（决斗 HUD、Gal/VN 演出、EgoProMaker、可视化 UI 设计器、UML 画布、F12 Live DevTools）现统一运行于独立跨平台零 GC UI 引擎 **`C:\RiderProject\EgoGui`**（详见 [EGOGUI_PLAN.md](EGOGUI_PLAN.md)）。
>
> **Godot 宿主规范**：所有 Godot UI 根节点（`EgoGuiCanvasHost`、`DuelHudEgoUiHost`、`DuelVnEgoUiHost`、`EgoProMakerUiHost`、`EgoGuiDesignerSceneHost`、`HandCardFan`）统一继承 **`Godot.Control`**（全屏锚点 + `MouseFilter.Ignore` 穿透 + 编辑器可见布局），内部仍使用零重型子 Control 的池化 `RenderingServer.CanvasItem*` RID + SDF Shader (`egogui_sdf_rect.gdshader`) 渲染。

---

## 历史背景（旧版原型记录）

> 旧定位参考：以下为早期 `EgoPro.UI` 原型设计，已由 `EgoGui.Core / Markup / Codegen / Widgets / Designer / Diagrams` 完全替代。

---

## 1. 架构总览（零 `Godot.Control` · 双范式统一内核）

```mermaid
flowchart TB
    subgraph ModeA["范式 1：Unity UI Toolkit 保留模式 (EgoPro.UI.Toolkit)"]
        UXML[".uxml / .euml 声明式界面树\nEgoUxmlLoader + {data_binding}"]
        USS[".ess / .uss 样式表\n#id / .class / :hover / :active / :checked"]
        DOM["EgoElement DOM 树\nQ<T>() 查询 · 事件冒泡 · Slider / Dropdown / Toggle / TabView / Foldout / TextField / Toast"]
        RT["EgoUiRuntime (两趟 Flex 布局 + 命中 + 交互)"]
    end

    subgraph ModeB["范式 2：PanGui / Dear ImGui 即时模式 (EgoPro.UI)"]
        IM["EgoUiContext + EgoPanGuiExtensions\nBeginWindow 可拖拽浮动窗 · ui.Box().Row().Gap(8).Open() · Button / Modal / SliderFloat"]
        TXT["EgoTextEditState\n100% 纯自绘单行/多行代码编辑器 + 多语言语法高亮"]
        UML["UmlDiagramEngine\nPlantUML (.puml/.uml) + .erk/.erc 自动反推 UML 矢量画布"]
    end

    subgraph Core["统一 GPU 渲染指令层"]
        DL["UiDrawList (扁平绘制命令流 + PushClip/PopClip)"]
    end

    subgraph Godot["bridge/ui — 纯 CanvasItem [GlobalClass] 节点（零 Control）"]
        Canvas["[GlobalClass] EgoUiCanvas : Node2D\n池化 RenderingServer CanvasItem RID\nCanvasItemSetClip 硬件剪裁 + DisplayServer 原生中文 IME"]
        Doc["[GlobalClass] EgoUiDocument : Node2D\n对标 Unity UIDocument，挂载 .uxml + .ess 热加载"]
        Maker["[GlobalClass] EgoProMakerUiHost : Node2D\n独立桌面制作器 + 实时 UI Builder + 实时 UML 画布"]
        Duel["[GlobalClass] DuelHudEgoUiHost : Node2D\n决斗场 HD-2D 斜切 HUD + 18px 大字检视器"]
    end

    UXML --> DOM --> RT --> DL
    USS --> RT
    IM --> DL
    TXT --> DL
    UML --> DL
    DL --> Canvas
    Doc --> Canvas
    Maker --> Canvas
    Duel --> Canvas
```

---

## 2. 核心特性清单

1. **100% 零 `Godot.Control`（纯 `CanvasItem` + `[GlobalClass]`）**：
   - 所有节点均直接继承 `Node2D`（`CanvasItem` 的最小具体类，因为 `CanvasItem` 在 Godot `ClassDB` 中为抽象基类），并标注 **`[GlobalClass]`**，可在 Godot 编辑器「添加节点」面板中直接搜索添加 `EgoUiCanvas`、`EgoUiDocument`、`EgoProMakerUiHost`、`DuelHudEgoUiHost`。
   - 绘制层与剪裁层全部使用 **`RenderingServer.CanvasItemCreate()` 原始 RID** 提交（`CanvasItemSetClip` + `CanvasItemSetCustomRect` 硬件剪裁），不产生任何 Godot `Control` 节点。
   - **纯自绘文本/代码编辑 + 操作系统原生中文 IME**：[`EgoTextEditState`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/EgoTextEditBuffer.cs) 全自绘单行输入框与带行号/语法高亮的多行代码编辑器，由 [`EgoUiCanvas`](file:///C:/RiderProject/EgoPro/bridge/ui/EgoUiCanvas.cs) 通过 `DisplayServer.WindowSetImeActive` + `DisplayServer.WindowSetImePosition` 精准定位微软拼音/搜狗中文候选框。
2. **Unity UI Toolkit 完整保留模式（`backend/EgoPro.UI/Toolkit/`）**：
   - **USS 样式表（[`EgoStyleSheet.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/Toolkit/EgoStyleSheet.cs)）**：解析 `.ess` / `.uss`，支持标签 / `.class` / `#id` 权重级联、`flex-direction` / `flex-grow` / `padding` / `margin` / `gap` / `position: absolute` / `overflow: scroll` / `border-radius` / `chamfer` 及 `:hover` / `:active` / `:checked` / `:disabled` 伪类。
   - **UXML 声明式布局（[`EgoUxmlLoader.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/Toolkit/EgoUxmlLoader.cs)）**：解析 `.uxml` / `.euml`，原生支持 `{property_name}` 响应式数据绑定与 `<Style src="..." />`。
   - **保留元素 DOM 与完整控件库（[`EgoElement.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/Toolkit/EgoElement.cs) / [`EgoUiRuntime.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/Toolkit/EgoUiRuntime.cs)）**：`EgoPanel`、`EgoRow`、`EgoColumn`、`EgoScrollView`、`EgoLabel`、`EgoButton`、`EgoToggle`、`EgoSlider`、`EgoProgressBar`、`EgoDropdown`、`EgoFoldout`、`EgoTabView`、`EgoImage`、`EgoTextField`、`EgoUmlView`、`EgoToast`，支持 `Root.Q<T>(name, className)` 查询与事件冒泡（`StopPropagation()`）。
   - **Unity `UIDocument` 对标组件（[`EgoUiDocument.cs`](file:///C:/RiderProject/EgoPro/bridge/ui/EgoUiDocument.cs)）**：挂载 `.uxml` + `.ess` 到任意场景并支持从外部目录热重载。
3. **PanGui + Dear ImGui 即时模式（[`EgoUiContext.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/EgoUiContext.cs) / [`EgoFluentApi.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/EgoFluentApi.cs)）**：
   - `using (ui.BeginWindow("debug", "调试面板", rect, ref open))` 可拖拽/可折叠/可关闭浮动窗口；
   - PanGui 风格流式链式布局 `using (ui.Box("card").Row().Pad(12).Gap(8).Bg(...).Radius(8).Open())`；
   - 精确 `WantCaptureMouse` 穿透 3D 决斗棋盘。
4. **内置纯 C# UML 引擎（[`UmlDiagramEngine.cs`](file:///C:/RiderProject/EgoPro/backend/EgoPro.UI/UmlDiagramEngine.cs)）**：
   - 原生解析 `.puml` / `.uml` 并支持从 `.erk` 口上与 `.erc` 数据自动反推剧情状态图/实体关系图。

---

## 3. 示例资产与测试

- UXML + USS 实时可交互示例：[starlight_hud.uxml](file:///C:/RiderProject/EgoPro/content/ui/starlight_hud.uxml) · [starlight_theme.ess](file:///C:/RiderProject/EgoPro/content/ui/starlight_theme.ess)
- UML 实时矢量示例：[story_flow.puml](file:///C:/RiderProject/EgoPro/content/diagrams/story_flow.puml)
- 独立 `EgoProMaker`（纯 `CanvasItem` Node2D）：[EgoProMakerUiHost.cs](file:///C:/RiderProject/EgoPro/bridge/ui/EgoProMakerUiHost.cs) · [standalone_maker.tscn](file:///C:/RiderProject/EgoPro/frontend/maker/standalone_maker.tscn)
- 无头单元测试：[EgoUiTests.cs](file:///C:/RiderProject/EgoPro/backend/EgoPro.Backend.Tests/EgoUiTests.cs) · [EgoUiToolkitTests.cs](file:///C:/RiderProject/EgoPro/backend/EgoPro.Backend.Tests/EgoUiToolkitTests.cs)
