# EgoGui — 跨平台、语言无关的现代 GUI + IMGUI 独立引擎规划蓝图

> **核心宣言（Mission Statement）**：
> **A cross-platform, language-agnostic UI library with a razor sharp focus on performance, simplicity and expressive power.**
>
> **设计基因（五合一统一内核 + 可视化拼装多语言代码生成）**：
> 以 **[PanGui](https://pangui.io/)** 的**数据导向（DOD）多趟 IMGUI + SDF 矢量管线 + 语言无关 ABI** 为性能与表现力地基，横向融合 **Dear ImGui**（零样板即时交互与通用 `ImDrawList` 生态）、**React**（函数式组件 `UI = f(state)`、零 GC 原生 Hooks、`Key` 协调、`Context` 与子树缓存 `Memo`）、**HTML + 现代 CSS**（Flexbox / Grid / CSS 变量 / 伪类 / 过渡的通用心智模型）以及 **Unity UXML / USS**（结构样式分离、热重载与可视化编辑工作流），并配套**内置所见即所得「手动拼 UI」设计器（`EgoGui.Designer`）与多语言代码生成器（`EgoGui.Codegen`）**——拖拽拼好界面后一键生成干净可读的 **C#**、**EraScript (`.ers`)**、**原生 Lua (5.1/5.4/Luau)** 或 **`.egox`/`.html`/`.uxml`** 代码，打造完全独立于 Godot 与任何单一框架的现代 GUI 引擎 **`EgoGui`**。

---

## 1. 大统一核心洞察：为什么五种范式可以收束为「同一套超轻量内核」？

表面上看，IMGUI、React、HTML/CSS、UXML 与 PanGui 分属不同世界，但剥离历史包袱后，它们在计算机科学本质上高度同构：

```text
  React 心智:   UI = f(state) + 跨帧稳定身份 (Hooks / Key / Context / Memo)
  ImGui 心智:   UI = f(state) 零样板直接执行 + 极薄顶点缓冲输出 (ImDrawList)
  PanGui 引擎:  线性内存池 (DOD Arena) + 多趟求解 (Multi-Pass) + SDF 着色器
  HTML / CSS:   通用语义标签 + 现代 Flexbox/Grid + CSS 变量/伪类/过渡语法
  UXML / USS:   外部声明式资产热重载 + <Template> 复用 + 可视化编辑器友好
```

**传统痛点在于各自缺了一块拼图**：
- **纯 Dear ImGui**：执行快、无 VDOM，但单趟布局做不好居中/自适应/Grid，缺少组件局部状态管理（被迫满地 `static` 变量）、缺少 `Key` 列表重排保护与现代 CSS 视觉表现力；
- **Web HTML + React**：开发心智全球第一、组件化与排版表现力极强，但被浏览器历史包袱、JS Virtual DOM 堆分配与双树 Diff 拖累，无法塞进游戏 HUD、原生 C++/Rust 引擎或 < 15MB 桌面工具；
- **Unity UXML / USS**：适合设计师与热重载，但强绑定 Unity 运行时，且纯保留模式写动态工具/调试器样板代码太重。

### EgoGui 的「吸收 vs 坚决剔除」铁律（守住简洁与极致性能）

| 参考对象 | ✅ 吸收的核心精髓（20% 设计换取 99% 价值） | ❌ 坚决剔除的历史包袱（防膨胀红线） |
| :--- | :--- | :--- |
| **[PanGui](https://pangui.io/)** | 扁平 DOD Linear Arena（0 GC/帧）、**Multi-Pass 多趟 IMGUI**、SDF 矢量/阴影/渐变、MSDF 字体、C99 语言无关 ABI、0-CPU 惰性休眠 | —（作为整体内核基线全面对标） |
| **React** | 函数式组件、`Key(id)` 稳定协调、**零 GC 原生 Hooks**（`UseState` / `UseRef` / `UseEffect` 挂载与自动卸载清理 / `UseMemo` / `UseContext`）、**子树缓存 `Memo` 脏跳帧** | 严禁每帧分配托管 Virtual DOM 对象树、严禁重型双 Fiber 树 GC Diff、严禁弱类型字符串 Props 字典 |
| **HTML + 现代 CSS** | 语义化标签心智（`div`/`box`、`span`/`text`、`img`、`input`、`button`、`scroll`、`svg`）、**纯现代 CSS 子集**：`border-box`、**Flexbox + CSS Grid**、`gap`、`position: relative/absolute/fixed/sticky`、`z-index`、`overflow`、`aspect-ratio`、**CSS 变量 `--var`**、`:hover/:active/:focus/:focus-visible/:disabled/:checked`、`transition` 物理弹簧、`border-radius`（含 `chamfer` 斜切）、`box-shadow`、渐变、`transform` | 严禁 `float/clear`、外边距折叠（margin collapse）、怪异 `inline-block` 空白符、历史表格布局、深度后代组合选择器爆炸（如 `div div span ~ a`）、DOM/JS 浏览器运行时 |
| **Unity UXML / USS** | 结构（`.uxml`/`.html`）与样式（`.ess`/`.css`）资产分离、`<Template>`/`<Instance>` 模板复用、`{binding}` 声明式绑定、`Q<T>("#id")` 查询、外部文件实时热重载与所见即所得 UI Builder | 严禁强制所有界面都写 XML、严禁为万行列表维护厚重托管 `VisualElement` 节点树 |
| **Dear ImGui** | 极简即时工具语法（`BeginWindow`、`DragFloat`、`CollapsingHeader`、`SameLine`）、**20 字节 `ImDrawVert` 内存 1:1 对齐**、`ImGuiIO` + `ImDrawList` 零成本借壳后端 | 严禁手动像素游标拼接（`SetCursorPosX`）、严禁单趟布局导致的首帧尺寸闪烁、严禁不成对 `PushStyle`/`PopStyle` 泄漏 |

---

## 2. 总体五层统一架构（所有写法最终 100% 降维到同一 DOD 内核）

无论开发者是**在可视化设计器里拖拽手动拼 UI**，还是直接手写 **React Hooks 风格 C#**、**`.egox` 类 JSX/HTML 单文件组件**、**Dear ImGui 即时语法**、**EraScript/Lua 脚本**或**热重载 `.html`/`.uxml` + `.css`/`.ess` 资产**，在底层**完全没有两套引擎**——全部汇聚到 **L1 数据导向多趟内核**，实现「一种底层，可视拼装 + 多语言代码生成 + 四种手写范式，零 VDOM 损耗」：

```mermaid
flowchart TB
    subgraph Visual["L4 可视化「手动拼 UI」与多语言代码生成管线 (EgoGui.Designer + EgoGui.Codegen)"]
        DESIGN["EgoGui.Designer (用 EgoGui 自身构建的所见即所得设计器)\n控件面板 · 层级树拖拽 · Flex/Grid 对齐标尺 · CSS/样式检视器 · 多分辨率预览"]
        IR["EgoUiBlueprint (语言无关规范 UI 蓝图 IR)\n支持 .egox / .html+.css / .uxml+.ess 双向解析与往返编辑"]
        CODEGEN["EgoGui.Codegen 多目标代码生成器 (安全增量生成，绝不覆盖手写逻辑)\n→ C# (Hooks/Partial/ImGui) · EraScript (.ers) · Lua (5.1/5.4/Luau) · .egox/.html/.uxml"]
    end

    subgraph Authoring["L3 多范式统一开发前端 (按场景自由混写，全部降维至 L1)"]
        A_REACT["① React 风格组件 + Hooks (C# / EraScript / Lua / C++ / Rust)\nUseState · UseRef · UseEffect · UseContext · Key · Memo"]
        A_EGOX["② .egox 单文件组件 (HTML + UXML + JSX + CSS 融合)\nRoslyn Source Generator 编译期 AOT 零 GC 代码生成"]
        A_MARKUP["③ 运行时热重载资产 (.html/.uxml + .css/.ess)\n面向 Mod / 策划 / EgoProMaker 所见即所得 + {binding} + Q<T>()"]
        A_IMGUI["④ Dear ImGui / PanGui 流式即时语法\nBeginWindow · ui.Box().Row() · DragFloat · Inspector 调试器"]
    end

    subgraph L2["L2 现代组件库与工作台能力 (EgoGui.Widgets)"]
        W_CORE["现代基础控件：Button / Input / Slider / Toggle / Select / Tabs / Modal / Toast / Popover"]
        W_PRO["专业桌面能力：Docking 停靠空间 · SplitPane · 10万行虚拟滚动 TreeView/DataGrid"]
        W_EDIT["纯自绘多语言代码编辑器 (多光标/Undo/高亮/OS 原生 IME) · 矢量画布/UML/节点图"]
    end

    subgraph L1["L1 核心引擎：DOD 多趟 IMGUI + 零 GC Fiber 状态机 + 现代 CSS 布局 (EgoGui.Core)"]
        FIBER["EgoFiberStore (零 GC Hooks 槽位池)\n(ComponentId, HookIdx) → Blittable Slab · 自动 Unmount 清理 · 子树 Memo 缓存"]
        CSS["EgoStyleEngine (编译期/缓存化现代 CSS 子集)\n--var 主题令牌 · 伪类状态机 · 弹簧/贝塞尔 Transition"]
        ARENA["Linear Frame Arena (Span<UiNodeData> 每帧 O(1) Reset，0 托管堆分配)"]
        SOLVER["Multi-Pass 排版求解器：Upward Measure → Flexbox + CSS Grid + Sticky/Anchor → HitTest"]
    end

    subgraph L0["L0 统一 SDF 矢量渲染与文本管线 (EgoGui.Render)"]
        SDF["统一 SDF Uber-Shader 图元流：独立四角圆角 / Chamfer 斜切 / 解析阴影 / 渐变 / 贝塞尔 / 模糊钩子"]
        TEXT["多语言文本排版 (CJK 避头尾 UAX #14 · MSDF 图集 / 宿主 HarfBuzz 可插拔)"]
        OUT["双通道输出：① 扁平命令流 EgoDrawCmd[]  ② 20B 顶点/索引网格 (1:1 对齐 ImDrawVert)"]
    end

    subgraph Bindings["语言无关 ABI & 可插拔后端"]
        CABI["EgoGui.Native (.NET 10 NativeAOT → libegogui + egogui.h)\nC / C++20 RAII / Rust / Zig / EraScript / GDScript"]
        B_IMGUI["EgoGui.Backend.ImGui\n直连 ImDrawList + ImGuiIO (DX11/12/VK/GL/Metal)"]
        B_GODOT["EgoGui.Backend.Godot\nGodot 4.7 纯 CanvasItem (Node2D + RenderingServer RID + SDF Shader + IME)"]
        B_STAND["EgoGui.Backend.Standalone\nSDL3 + WebGPU / Vulkan / D3D12 (<15MB 独立原生应用)"]
        B_TEST["EgoGui.Backend.Headless\n无头布局快照 / 黄金图回归测试 / AI 驱动"]
    end

    DESIGN <--> IR
    IR --> CODEGEN
    CODEGEN --> A_REACT
    CODEGEN --> A_EGOX
    CODEGEN --> A_MARKUP
    CODEGEN --> A_IMGUI
    A_REACT --> L1
    A_EGOX --> L1
    A_MARKUP --> L1
    A_IMGUI --> L1
    L2 --> L1
    FIBER <--> ARENA
    CSS --> ARENA
    ARENA <--> SOLVER
    SOLVER --> L0
    SDF --> OUT
    TEXT --> OUT
    OUT --> B_IMGUI
    OUT --> B_GODOT
    OUT --> B_STAND
    OUT --> B_TEST
    CABI -.-> L1
```

---

## 3. 四大写法融合设计：同一套界面，任选最顺手的表达方式

EgoGui 刻意做到**在同一帧、甚至同一棵界面树内，四套写法无缝互嵌**（例如：外层用 `.egox` / `.html` 定义主框架，中间嵌一个 React 风格带 Hooks 的列表组件，旁边挂一个 Dear ImGui 风格的实时调参浮窗）。

### 3.1 写法一：React Hooks + PanGui 零 GC 函数式组件（复杂业务 UI 首选）

把 React 的精髓直接跑在 PanGui 的无 GC 线性内存池上，**彻底解决 ImGui 状态难维护 + 列表重排串位问题**：

```csharp
// 一个典型的 EgoGui 函数式组件：React 心智 + PanGui 零 GC 性能
static void DeckCardList(EgoUi ui, ReadOnlySpan<CardInfo> cards, Action<int> onPick)
{
    // 1. React 风格零 GC Hooks（按当前组件稳定 UiId + 调用顺序存取，无需外部维护状态字段）
    var filter   = ui.UseState(string.Empty);
    var selected = ui.UseState(-1);
    var theme    = ui.UseContext<EgoTheme>();      // 作用域依赖注入，告别 Push/Pop 泄漏

    // 2. React 生命周期：依赖变更触发；组件某帧未被渲染时，EndFrame 自动执行卸载清理回调！
    ui.UseEffect(selected.Value, id =>
    {
        AudioPreview.PlayHover(id);
        return () => AudioPreview.Stop(id);        // 自动 Unmount / 依赖切换清理
    });

    // 3. CSS Flexbox + 语义化容器 + 现代视觉样式
    using (ui.Div("deck-panel").Class("panel flex-col gap-3 p-4").Style(s => s.Bg(theme.Surface).Radius(12).Shadow(0, 8, 24)))
    {
        ui.Input("search", ref filter.Ref).Placeholder("搜索卡片...").Class("input-md");

        // 4. CSS Grid 自适应多列网格 + Keyed 稳定协调（重排/增删不丢焦点与弹簧动画！）
        using (ui.Scroll("grid-scroll").Class("grow grid cols-[repeat(auto-fill,minmax(140px,1fr))] gap-2"))
        {
            foreach (ref readonly var card in cards)
            {
                if (!card.Matches(filter.Value)) continue;

                // 5. React.memo 级子树跳过：props 哈希不变时直接复用上帧 Arena 切片！
                using (ui.Key(card.Id).Memo(card.VersionHash, selected.Value == card.Id))
                {
                    CardTile(ui, card, isSelected: selected.Value == card.Id, () =>
                    {
                        selected.Value = card.Id;
                        onPick(card.Id);
                    });
                }
            }
        }
    }
}
```

### 3.2 写法二：`.egox` 单文件组件（HTML + UXML + React JSX 终极融合，编译期零开销）

参考 **React JSX + HTML/CSS + Unity UXML + Svelte/SolidJS AOT 编译**，支持编写极其直观的 `.egox` 单文件组件：

```xml
<!-- DeckCardTile.egox — HTML 语义 + UXML 属性 + React 状态/事件 + 作用域 CSS -->
<component name="DeckCardTile" props="CardInfo card, bool isSelected, Action onClick">
  <div class="card-tile" class:selected="{isSelected}" on:click="{onClick}">
    <img class="art" src="{card.ArtworkId}" aspect-ratio="0.69" />
    <div class="meta">
      <span class="title">{card.Name}</span>
      <span class="badge">ATK {card.Atk}</span>
    </div>
  </div>

  <style scoped>
    .card-tile {
      display: flex;
      flex-direction: column;
      gap: 6px;
      padding: 8px;
      background: var(--bg-card);
      border-radius: 10px;
      chamfer: 0 10px 0 0;            /* HD-2D 斜切角扩展 */
      transition: transform 0.16s spring(320, 26), background 0.12s ease;
    }
    .card-tile:hover {
      background: var(--bg-card-hover);
      transform: translateY(-3px) scale(1.02);
      box-shadow: 0 10px 24px rgba(0, 0, 0, 0.45);
    }
    .card-tile.selected {
      border: 2px solid var(--accent-gold);
    }
  </style>
</component>
```

**双模式执行机制（兼得编译期极致性能与运行时热重载）**：
1. **生产 / C# 编译期（Roslyn Source Generator `EgoGui.Generator`）**：
   - 将 `.egox` 直接编译成 **纯静态 C# L1 Multi-Pass IMGUI 代码**（无 XML 解析、无反射、0 字节 VDOM 分配，样式表预编译为整型 `StyleRule` 静态数组）。
2. **Mod / 策划热重载期（`EgoGui.Markup`）**：
   - 外部目录的 `.uxml` / `.html` + `.ess` / `.css` 文件直接由轻量无 GC 解析器编译为紧凑字节码 `EgoTemplateChunk`，**保存即实时刷新（< 2ms）**，无需重新编译 C#，完美兼容 Unity UI Toolkit 风格 `<Template>` / `<Instance>`、`<Style src="..."/>`、`{binding}` 与 `Root.Q<T>("#id")`！

### 3.3 写法三：HTML + 现代 CSS 资产直写（对设计师与 AI 最友好）

完整支持标准开发者最熟悉的 **现代 HTML/CSS 精简子集**：
- **语义标签别名统一映射**（同一内核节点，HTML 标签与 UXML 标签零成本互通）：
  - `<div>` / `<Box>` / `<VisualElement>` → 通用容器
  - `<span>` / `<p>` / `<Label>` → 文本节点
  - `<button>` / `<Button>` → 可交互按钮（内置键盘 Space/Enter 焦点触发）
  - `<input>` / `<textarea>` / `<TextField>` → 纯自绘输入框 + OS 原生 IME
  - `<img>` / `<Image>` → 纹理/九宫格/圆角头像
  - `<scroll>` / `<ScrollView>` → 虚拟化/惯性滚动容器
  - `<svg>` / `<path>` / `<Canvas>` → SDF 矢量路径与 UML/图表画布
- **现代 CSS 特性矩阵**：
  - **布局**：`display: flex | grid | none`、`flex-direction/wrap/grow/shrink/basis`、`grid-template-columns/rows`（支持 `px` / `%` / `fr` / `auto` / `minmax()` / `repeat(auto-fill, ...)`）、`gap` / `row-gap` / `column-gap`、`justify-content`、`align-items`、`align-self`、`position: relative | absolute | fixed | sticky`、`inset`、`z-index`、`aspect-ratio`、`min/max-width/height`。
  - **视觉与主题**：CSS Custom Properties（`--color-primary`、`var(--radius-md, 8px)`）、多主题 `@theme [data-theme="hd2d-dark"]`、线性/径向渐变、`border-radius` 四角独立 + `chamfer` 扩展、`box-shadow` 解析 SDF 软阴影、`opacity`、`transform: translate/scale/rotate`。
  - **交互与动效**：`:hover`、`:active`、`:focus`、`:focus-visible`、`:disabled`、`:checked`、`:first-child`、`:last-child`、`transition`（支持 `ease` / `cubic-bezier` / `spring(stiffness, damping)` 物理弹簧）。
  - **可选原子类（Tailwind 风格 Utility Tokens）**：内置轻量化预编译常用原子类（如 `flex-row gap-2 p-4 grow items-center rounded-lg`），既可写独立 `.css`/`.ess`，也能像 Tailwind 一样单行快速原型。

### 3.4 写法四：Dear ImGui 风格即时工具模式（Debug / Inspector / 编辑器零样板）

```csharp
// 在同一 EgoUi 上下文中，零切换直接写 Dear ImGui 习惯代码
if (ui.BeginWindow("inspector", "实体检视器", ref showInspector))
{
    ui.DragFloat("缩放", ref scale, speed: 0.05f, min: 0.1f, max: 5.0f);
    ui.ColorEdit4("高光色", ref rimColor);
    if (ui.CollapsingHeader("骨骼状态", defaultOpen: true))
    {
        ui.SameLine();
        if (ui.Button("重置姿态")) ResetPose();
    }
    ui.EndWindow();
}
```

### 3.5 写法五：可视化「手动拼 UI」设计器 + 一键生成 C# / EraScript / Lua 代码

借鉴 Unity UI Builder、Figma Auto-Layout 与 Qt Designer，**用 EgoGui 自身构建一套零引擎依赖的所见即所得可视化设计器（`EgoGui.Designer`）**（既可独立桌面运行，也可直接嵌进 `EgoProMaker` 或 Dear ImGui 窗口内）：

1. **所见即所得「手动拼 UI」工作流**：
   - **左侧组件箱 + 层级树**：直接把 `Row / Column / Grid / Card / Label / Button / Input / Slider / ProgressBar / Image / ScrollView / Modal / UML Canvas` 拖进画布，支持树状拖拽重排、复制、编组与抽离为 `<Template>` 组件；
   - **中央交互画布**：实时显示 **Flexbox / CSS Grid 辅助线、Padding/Gap 可拖拽手柄、边缘与中心磁吸标尺**，一键切换分辨率预设（`1920x1080` / `1280x720` / `Steam Deck` / `竖屏`）与主题（`Dark` / `Light` / `HD-2D`）；
   - **右侧样式与绑定检视器**：可视化调节 Flex/Grid 方向对齐、CSS 变量 `--var`、独立四角圆角与 `Chamfer` 斜切角、柔和阴影、伪类状态预览（`:hover` / `:active` / `:selected`），以及声明式 **Props 数据绑定（`lp`, `name`）与事件槽（`onAttack`, `onCancel`）**。
2. **统一中间表示（Canonical IR：`EgoUiBlueprint`）与往返编辑**：
   - 设计器操作的是语言无关的规范蓝图树 `EgoUiBlueprint`（可直接保存为可读的 `.egox` / `.html`+`.css` / `.uxml`+`.ess`），**支持双向往返**：既能拖画布自动改代码，也能改完 `.egox`/`.html` 立刻回显到设计器画布！
3. **多语言多风格一键代码生成器（`EgoGui.Codegen`）**：
   同一份手动拼好的 UI，只需在导出面板选择目标语言，即可生成**干净、地道、无垃圾注释、可直接提交 Git** 的源码，并通过 **分离生成层与手写层（Safe Regeneration）** 保证二次微调布局重新生成后**绝不覆盖用户手写业务逻辑**：

   - **目标 A：C#（`Partial View + Code-Behind` 零 GC 模式，亦可选 `ImGuiCompat` 风格）**：
     ```csharp
     // 自动生成：DuelStatusHud.g.cs（重新拼 UI 时仅刷新此文件，业务逻辑写在 DuelStatusHud.cs）
     public partial class DuelStatusHud
     {
         public void Render(EgoUi ui, in DuelStatusProps props)
         {
             using (ui.Div("status_hud").Row().Gap(12).Pad(14).Bg(props.Theme.Panel).Radius(10).Chamfer(0, 12, 0, 0))
             {
                 ui.Image("avatar", props.PortraitId).Size(56, 56).Circle();
                 using (ui.Div("info").Column().Grow(1).Gap(4))
                 {
                     ui.Label("name", props.PlayerName).FontSize(18).Bold();
                     ui.ProgressBar("lp_bar", props.Lp / 8000f).Height(10).Fill(props.Theme.Accent);
                 }
                 if (ui.Button("btn_act", "发动效果").AlignSelfCenter().Clicked())
                     OnTriggerEffect(); // partial 钩子方法，由手写 DuelStatusHud.cs 实现
             }
         }
         partial void OnTriggerEffect();
     }
     ```
   - **目标 B：EraScript (`.ers`)（100% 符合零内置库沙箱、`.` 点调用与 ParaTranz 可翻译双引号文本）**：
     ```ts
     // 自动生成：duel_status_hud.gen.ers（供 EgoPro Mod 作者在零内置库沙箱内直接挂载）
     export function render_duel_status_hud(ui, props, handlers) {
         ui.div("status_hud", { dir: "row", gap: 12, pad: 14, radius: 10, chamfer: [0, 12, 0, 0] }, () => {
             ui.image("avatar", props.portrait_id, { w: 56, h: 56, circle: true });
             ui.div("info", { dir: "col", grow: 1, gap: 4 }, () => {
                 ui.label("name", props.player_name, { font_size: 18, bold: true });
                 ui.progress_bar("lp_bar", props.lp / 8000, { h: 10 });
             });
             if (ui.button("btn_act", "发动效果", { align_self: "center" })) {
                 if (handlers.on_trigger_effect != null) {
                     handlers.on_trigger_effect();
                 }
             }
         });
     }
     ```
   - **目标 C：原生 Lua（支持 Lua 5.1 / LuaJIT / Lua 5.4 / Luau 方言切换，通用游戏脚本生态）**：
     ```lua
     -- 自动生成：duel_status_hud.gen.lua（零外部依赖，可直连 C99 ABI / Sol2 / xLua / MoonSharp）
     local M = {}

     function M.render(ui, props, handlers)
         ui.div("status_hud", { dir = "row", gap = 12, pad = 14, radius = 10, chamfer = { 0, 12, 0, 0 } }, function()
             ui.image("avatar", props.portrait_id, { w = 56, h = 56, circle = true })
             ui.div("info", { dir = "col", grow = 1, gap = 4 }, function()
                 ui.label("name", props.player_name, { font_size = 18, bold = true })
                 ui.progress_bar("lp_bar", props.lp / 8000, { h = 10 })
             end)
             if ui.button("btn_act", "发动效果", { align_self = "center" }) then
                 if handlers and handlers.on_trigger_effect then
                     handlers.on_trigger_effect()
                 end
             end
         end)
     end

     return M
     ```
   - **目标 D：声明式标记导出**：同样一键输出 `.egox`、`.html` + `.css` 或 `.uxml` + `.ess` 热重载资产包，且支持通过 **CLI（`egogui gen hud.egox --lang csharp|erascript|lua`）** 接入 CI/CD 或 `build.ers` 构建管线！

---

## 4. 四大核心底层机制（PanGui 级极致性能的工程真相）

### 4.1 数据导向线性内存池（DOD Frame Arena）—— 目标 0 Bytes/Frame GC

- **扁平结构体节点**：`UiNodeData` 为定长非托管结构体（~128~192 Bytes，缓存行对齐），存放在预分配的连续数组 `NativeArray<UiNodeData>` 中，用 `int` 索引（`Parent`, `FirstChild`, `LastChild`, `NextSibling`）建树，彻底避免托管对象图与 GC Mark 扫描。
- **O(1) 帧复位**：每帧 `BeginFrame()` 仅把 `_nodeCount = 0; _cmdCount = 0; _vtxCount = 0; _idxCount = 0;` 归零。
- **UTF-8 零拷贝管线**：所有文本与 ID 哈希原生走 `ReadOnlySpan<byte>`（UTF-8）+ C# `DefaultInterpolatedStringHandler` 帧内临时文本竞技场（`TextArena`），写 `ui.Text($"LP: {lp}/{maxLp}")` **零堆字符串分配**，并直接与 C/C++/Rust/Dear ImGui 零转码对接。

### 4.2 零 GC React Hooks 引擎（`EgoFiberStore`）

如何在**不构造 Virtual DOM** 的前提下，完美实现 React 的 `UseState`、`UseRef`、`UseEffect`、`UseMemo`、`UseContext` 与 `Memo`？

1. **稳定组件身份栈（Identity Stack）**：
   - 每个作用域自动维护 `UiId = Fnv1a64(parentId, callSiteOrComponentName, explicitKey)`；
   - 列表项调用 `ui.Key(item.Id)` 显式锚定 `UiId`，增删改排序时状态、焦点、光标、弹簧动画 100% 跟随正确条目。
2. **扁平分代 Hooks 槽位（Generational Hook Slots）**：
   - `EgoFiberStore` 维护开放寻址哈希表 `UiId -> FiberRecord`；
   - `UseState<T>` / `UseRef<T>`：对非托管值类型（`int`, `float`, `bool`, `Vector2`, 自定义 struct）直接存放在非托管 `ByteSlab` 中（**0 装箱、0 GC**）；对引用类型（如 `string`）使用类型化槽位池复用。
3. **自动卸载清理（Auto-Unmount `UseEffect`）**：
   - 每帧递增 `frameGen`；组件被渲染时标记 `fiber.LastVisitedFrame = frameGen`；
   - 在 `EndFrame()` 末尾，自动扫描本帧未访问且上一帧活跃的 `FiberRecord`（即已卸载组件），依次执行所有 `UseEffect` 注册的 `cleanup` 回调并回收槽位——**完全具备 React 生命周期语义，却无需保留整棵 DOM 树**！
4. **子树缓存（Zero-VDOM `Memo` 脏跳帧）**：
   - `ui.Memo(depsHash)` 在未命中脏标且子状态未变时，直接跳过用户回调，从上一帧快照切片中按 `O(1)` 复用节点树切片与计算好的样式结果；
   - 配合编辑器惰性休眠机制：当整帧无输入事件、无活跃弹簧、无脏状态，直接输出 `FrameStatus.Idle`（**0% CPU、0 布局重算、复用上帧 GPU 缓冲**）。

### 4.3 Multi-Pass 现代排版引擎（真正支持 Flexbox + CSS Grid）

采用 PanGui 的 **单次声明 + 自动两趟 + 显式多趟逃生舱** 机制：
1. **Pass 0（Record & Cascade）**：执行用户组件 / `.egox` / `.html` / ImGui 调用，将节点压入 Arena 并匹配编译化样式表（BloomFilter 快速过滤 + 缓存 `ComputedStyle`），解析 CSS 变量 `--var` 与伪类动画插值。
2. **Pass 1（Upward Measure，自底向上）**：精确汇总所有子树的 `MinContent`、`MaxContent`、纵横比（`aspect-ratio`）与文本多行断行高度。
3. **Pass 2（Downward Solve，自顶向下）**：
   - 执行完整 **Flexbox**（含 `flex-wrap` 多行换行、`flex-grow/shrink` 弹性分配、`justify-content`、`align-items/content`）与 **CSS Grid**（`fr` / `minmax` / `auto-fit` / 跨行跨列 `grid-column: span 2`）；
   - 解析 `position: absolute / fixed / sticky`、滚动偏移与硬件裁剪区 `ClipRect`；
   - 支持显式 `ui.MultiPass((ctx, pass) => ...)` 处理节点连线图等跨兄弟依赖，确保 **100% 单帧收敛零闪烁**。
4. **Pass 3（Z-Order HitTest & SDF Emit）**：按 `z-index` + 浮窗层级逆序命中测试（确保弹窗/下拉菜单严格拦截下层输入并正确输出 `WantCaptureMouse/Keyboard`），再正序合批生成 SDF 命令流与三角网格。

### 4.4 统一 SDF 矢量渲染 + MSDF 文本 + 双后端对齐

- **单一 SDF Uber-Shader**：一个合批着色器同时渲染矩形、独立四角圆角、HD-2D 斜切角（`Chamfer`）、圆形/圆环、贝塞尔曲线（UML/节点图）、线性/径向渐变、描边与**解析式柔和投影（Analytical Rounded Box Shadow，单 Pass 零模糊 RT 开销）**；
- **20 字节顶点布局 1:1 对齐 `ImDrawVert`**：
  ```c
  typedef struct { float x, y, u, v; uint32_t rgba; } EgoDrawVertex; // 20 bytes == ImDrawVert
  ```
- **极薄 4 契约渲染后端（Thin Backend Contract）**：任意新引擎/图形 API 只需实现 **4 个方法**即可接入整套 EgoGui：
  1. `MeasureText`（测量与字形回退，支持 Godot HarfBuzz 或内置 MSDF 图集）
  2. `UploadTexture`（纹理/字形图集上传）
  3. `SubmitDrawBuffer`（提交 `EgoDrawBatch[]` + `Vertex[]/Index[]` 或 SDF Uniform Buffer）
  4. `SyncPlatform`（鼠标光标形状、剪贴板、OS 原生 IME 候选框坐标）

---

## 5. 双核心生态 + 独立桌面 + 语言无关 ABI

1. **Dear ImGui 双向生态（`EgoGui.Backend.ImGui`）**：
   - **借壳嵌入**：10 行代码从 `ImGuiIO` 收输入、把 `EgoDrawBatch` 提交到 `ImDrawList`（支持 `ImDrawCallback` 挂载 SDF Shader，或纯三角化零 Shader 回退），让现有任何 C++/C# ImGui 工程（DX11/12/Vulkan/OpenGL/Metal）立刻用上 **React Hooks + HTML/CSS Grid + UXML + UML**！
   - **平滑迁移**：内置 `EgoGui.ImGuiCompat` 经典 API，Dear ImGui 老用户 0 成本过渡。
2. **Godot 4.7 原生后端（`EgoGui.Backend.Godot`）**：
   - 继承并升级 `EgoPro` 已跑通的 **0 个 `Godot.Control`** 架构：`[GlobalClass] EgoUiCanvas : Node2D` + 池化 `RenderingServer.CanvasItem*` RID + `CanvasItemSetClip` + 自定义 SDF `CanvasItem` Shader + `DisplayServer` 原生中文 IME；
   - 支持 **3D 世界空间 Diegetic UI**（贴在 HD-2D 决斗盘/体素场景上的悬浮血条与信息牌）；
   - 后续通过 NativeAOT + **GDExtension** 覆盖**纯 GDScript 项目**（无需安装 .NET）。
3. **Standalone 独立桌面后端（`EgoGui.Backend.Standalone`）**：
   - SDL3 + WebGPU / Vulkan / D3D12 + MSDF 字体，可将 `EgoProMaker` 或任何工具直接发布为 **< 15MB、冷启动 < 80ms、空闲 0% CPU** 的原生桌面应用（Win / Linux / macOS）。
4. **NativeAOT C99 ABI（`EgoGui.Native` → `libegogui` + `egogui.h`）**：
   - 通过 `.NET 10 NativeAOT` 导出零运行时依赖的 C99 库（包含完整 Context / Hooks / Style / Markup / Multi-Pass / DrawBuffer API），自动派生：
     - **C++20 RAII 头文件**（`egogui.hpp`）
     - **Rust Safe Crate**（`egogui-rs`）
     - **EraScript Mod 沙箱模块**（`[EraModule("ui")]`，让游戏 Mod 作者安全编写带 Hooks + CSS 的自定义界面！）

---

## 6. 仓库目录结构（已迁入 `EgoPro\egogui\`，保持零耦合独立分层）

`EgoGui` 已迁入本仓库 **`egogui\`** 目录（带 `.gdignore`，并通过 `EgoPro.csproj` / `EgoPro.sln` 直接引用，继续保持 **100% 游戏无关、零 Godot/ImGui 内核依赖、零第三方版权素材**）：

```text
egogui\
├── src\
│   ├── EgoGui.Core\                  # 纯 C# 14 / .NET 10 零依赖内核（DOD Arena / Multi-Pass Flex+Grid / Fiber Hooks / CSS Engine / SDF / IME / Spring）
│   ├── EgoGui.Markup\                # EgoUiBlueprint 规范 IR + HTML/UXML/CSS/USS 双向解析与热重载 + {binding} / Q<T>()
│   ├── EgoGui.Codegen\               # 多目标源码生成器（C# Partial/Hooks/ImGui · EraScript .ers · 原生 Lua 5.1/5.4/Luau · .egox/.html/.uxml）
│   ├── EgoGui.Generator\             # Roslyn Source Generator：编译期将 .egox 直接 AOT 为零 GC L1 代码
│   ├── EgoGui.Widgets\               # 现代控件库 + Docking 停靠 + 10万行虚拟滚动 + 多光标代码编辑器 + ImGuiCompat
│   ├── EgoGui.Designer\              # 可视化「手动拼 UI」设计器（组件箱/层级拖拽/Flex+Grid 标尺/CSS 检视器/实时多语言代码预览与导出）
│   ├── EgoGui.Diagrams\              # 矢量画布 + PlantUML / 状态机 / 节点图引擎
│   ├── EgoGui.Cli\                   # `egogui` 命令行工具（`egogui gen` 批量生成 C#/EraScript/Lua、`egogui check` 校验蓝图）
│   ├── EgoGui.Native\                # NativeAOT C99 ABI 导出 → libegogui.dll/.so/.dylib + egogui.h
│   ├── EgoGui.Backend.ImGui\         # Dear ImGui ImDrawList / ImGuiIO 双向桥接后端
│   ├── EgoGui.Backend.Godot\         # Godot 4.7 纯 CanvasItem (Node2D + RenderingServer RID + SDF Shader)
│   └── EgoGui.Backend.Standalone\    # SDL3 + WebGPU/Vulkan/D3D12 独立跨平台桌面后端
├── bindings\
│   ├── cpp\                          # egogui.hpp (C++20 Header-Only RAII + Hooks Wrapper)
│   ├── rust\                         # egogui-rs
│   ├── lua\                          # 原生 Lua 5.1/5.4/Luau 与 EraScript [EraModule("ui")] 沙箱绑定
│   └── gdextension\                  # 纯 GDScript Godot 4.7 插件
├── samples\
│   ├── Sample.ImGuiHost\             # 在 Dear ImGui 窗口内运行 React Hooks + .egox + 可视化拼 UI 设计器 + UML
│   ├── Sample.Godot4\                # Godot 4.7 零 Control HUD + 嵌入式 EgoGui.Designer
│   └── Sample.Standalone\            # 独立原生 EgoGui Designer 桌面应用演示
└── tests\
    ├── EgoGui.Core.Tests\            # 无头 Flex/Grid/Hooks/Unmount/Memo/HTML/UXML/Codegen(C#/ers/Lua)/IME/UML 单元测试
    └── EgoGui.Benchmarks\            # BenchmarkDotNet 帧耗时 (<0.25ms) & 0-Byte GC 回归门禁
```

---

## 7. 分阶段工程路线图（Phase 0 → Phase 5）

| 阶段 | 核心交付物 | 量化验收门禁（Exit Criteria） | 状态 |
| :--- | :--- | :--- | :--- |
| **Phase 0：概念验证 & EgoPro 去 `Control` 化** | 在 `EgoPro` 内落地初版纯 C# 双范式 `EgoPro.UI`（UXML/USS + IMGUI + 自绘代码编辑器 + UML）与 Godot 4.7 纯 `CanvasItem` RID 渲染 | `0` 个原生 `Godot.Control`；`14/14` 测试全绿；Godot 4.7.2 无头启动 0 报错 | **已完成** |
| **Phase 1：独立仓库 + DOD 多趟内核 + 零 GC Hooks + 现代 CSS 布局** | 创建 `C:\RiderProject\EgoGui`；重构为扁平 `UiNodeData[]` Arena；实现 **Flexbox (含 Wrap) + CSS Grid + Sticky/Anchor** 多趟求解器；落地 **React 风格 `EgoFiberStore`**（`UseState`/`UseRef`/`UseEffect` 自动卸载/`UseContext`/`Key`/`Memo` 子树跳过）与 CSS `--var`/伪类/弹簧状态机；落地 `EgoGui.Markup` 规范蓝图 IR 与 `EgoGui.Codegen`（C#/EraScript/Lua/`.egox` 生成）；`EgoPro` 切换单向引用 | 2,002 控件单帧 **P50 0.33 ms / 0.00 B/frame（500 帧总分配 0 B）**；`10/10` 单元测试全绿；`EgoPro` 单向引用构建与测试全绿 | **已完成** |
| **Phase 2：`.egox` Roslyn 源生成器 + Dear ImGui & Godot SDF 双后端 + `egogui` CLI** | 落地 **`EgoGui.Generator`**（`.egox` 编译期零 GC 增量源生成器）、**`EgoGui.Cli`**（`egogui check/gen`）与 **`EgoGui.Backend.ImGui`**（`ImGuiIO` + `ImDrawList` 双模式桥接 + 20B `ImDrawVert` 零拷贝）；落地双后端统一 **SDF Uber-Shader**（`.gdshader` + `.glsl`：独立四角圆角/斜切/解析阴影/渐变）与 Godot 4.7 零 Control 宿主 `EgoGuiCanvasHost`（含外部 `.egox`/`.html` 热重载） | `EgoGui.slnx` 8 工程 Release 0 警告 0 错误、`12/12` 单测全绿（含编译期 `.egox` 实测与 ImGui 桥接）；`egogui gen` 实测生成 C#/EraScript/Lua；`EgoPro` 0 警告 0 错误 + `14/14` 测试 + Godot 4.7.2 无头启动 Exit 0 | **已完成** |
| **Phase 3：可视化「手动拼 UI」设计器 + 专业工作台组件** | 上线 **`EgoGui.Designer`**（4 栏所见即所得设计器：组件箱拼装、层级树重排/复制/删除、Undo/Redo、实时画布预览、样式/斜切/颜色检视器、右侧实时 C#/ImGui/EraScript/Lua/Luau/`.egox` 代码预览与导出）与 **`EgoGui.Widgets`**（`EgoDockSpace` 停靠分屏、`EgoVirtualList` 10 万行虚拟滚动、`EgoFocusNavigator` 键盘/手柄焦点环），同步接入 `EgoPro` | 10 万行虚拟列表 **P50 0.0137 ms / 0.00 B/frame**；`EgoGui.slnx` 10 工程 Release 0 警告 0 错误 + `16/16` 测试全绿；`EgoPro` `14/14` 测试全绿 | **已完成** |
| **Phase 4：NativeAOT C99 ABI + 多语言运行时绑定** | 完成 **`EgoGui.Native`**（.NET 10 NativeAOT C99 ABI `egogui_*` 导出，含 UTF-8 控件、Hooks 状态与 20B `ImDrawVert` 视图指针）与 **`bindings/c/egogui.h`**；产出 **`bindings/cpp/egogui.hpp`**（C++20 RAII）、**`bindings/rust`**（Safe Crate）、**`bindings/lua/egogui_lua_bridge.lua`**（LuaJIT FFI，1:1 匹配 Codegen 输出），并在 `EgoPro.Backend` 落地 **`EraGuiSandboxHost`**（零内置库 `EraRuntime` 沙箱实时运行 `EgoGui.Codegen` 生成的 `.ers` 界面） | `EgoGui.slnx` 11 工程 **`17/17`** 全绿（含 C99 ABI 全链路指针/Hooks 验证）；`EgoPro` **`15/15`** 全绿（实测：**可视化设计器拼 UI → 生成 `.ers` → `EraCompiler` 0 错编译 → `EraRuntime` 沙箱驱动 `EgoUi` → 点击触发 C# 回调**全链路贯通） | **已完成** |
| **Phase 5：Standalone 原生桌面后端 + Live DevTools + Godot 设计器集成** | 落地 **`EgoGui.Backend.Standalone`**（零第三方依赖抗锯齿 BGRA32 SDF 软件光栅器 + 原生 Win32 桌面窗口 + 0-CPU `WaitMessage` 休眠）、**`EgoLiveDevTools` + `EgoFrameProfiler`**（120 帧零 GC 性能曲线、Arena 节点审查与 Chrome 风格盒模型高亮）、独立可执行桌面设计器 **`Sample.StandaloneDesigner`**（`EgoGuiDesigner`），并在 `EgoPro` 落地零 Control 场景 **`egogui_designer.tscn`**（`EgoGuiDesignerSceneHost`，按 `F12` 唤出 DevTools） | `EgoGui.slnx` 13 工程 **`19/19`** 全绿；`EgoGuiDesigner --smoke-test` 渲染 `651,868` UI 像素 Exit 0；`EgoPro` 0 警告 0 错误 + **`15/15`** 测试全绿 + Godot 4.7.2 无头启动 `egogui_designer.tscn` Exit 0 | **已完成** |
| **Phase 6：迁入 `EgoPro\egogui\` + HeroUI v3 风格语义令牌与完整组件库补充** | 迁入 `egogui\` 并更新 `EgoPro.csproj` / `EgoPro.sln` / CI；升级 `EgoGui.Core`（HeroUI v3 分层 `Surface`/`Overlay` 与成对前景令牌、`CreateDefaultLight`/`CreateCyberNeon`、`ImageTint`/`RotationDeg`/`Disabled`/`Selected`/`Invalid`/`Opacity`/`TextOverflow`/`MaxLines`、正 ZIndex 确定性排序、滚轮隔离与 `ContentSize` 限位、`IEgoClipboard`/`IEgoImeBridge`）；在 `EgoGui.Widgets` 补全 9 大组件家族：`EgoSurface`/`EgoCard`/`EgoSeparator`/`EgoToolbar`/`EgoSplitPane`、`EgoButton`/`EgoButtonGroup`/`EgoKbd`/`EgoBadge`/`EgoChip`/`EgoTagGroup`/`EgoAvatar`、`EgoAlert`/`EgoMeter`/`EgoSpinner`/`EgoProgressCircle`/`EgoSkeleton`/`EgoToastQueue`/`EgoToastHost`、`EgoScrollView`/`EgoScrollShadow`/`EgoVirtualGrid`/`EgoListBox`、`EgoFormField`/`EgoTextInput`/`EgoNumberField`/`EgoInputOtp`/`EgoSelectionControls`、`EgoOverlayStack`/`EgoModal`/`EgoAlertDialog`/`EgoDrawer`/`EgoPopover`/`EgoTooltip`、`EgoTabs`/`EgoDisclosure`/`EgoBreadcrumbs`/`EgoPagination`/`EgoPickers`、`EgoColorWidgets`、`EgoDataTable`/`EgoTreeView` | `EgoGui.Core.Tests` 全绿；`EgoPro` 0 警告 0 错误 + 全部后端与场景校验全绿 | **已完成** |

---

## 8. 工程设计红线（防走偏守则）

1. **绝不引入 Virtual DOM**：React 借鉴的是**函数式心智 + Hooks + Key + Context + Memo 脏跳帧**，底层始终是 PanGui 式扁平 DOD Linear Arena + `EgoFiberStore`，保持 0 B/frame 托管分配。
2. **绝不做「迷你 Chrome」**：HTML/CSS 只实现高价值的**现代精简子集**（Flex/Grid/Variables/Pseudo/Transition/SDF 视觉），果断抛弃历史排版怪癖，代码量与复杂度保持极简可控。
3. **可视化生成绝不锁死手写代码（Safe Round-Trip）**：设计器与 `EgoGui.Codegen` 严格遵守「生成层（`.g.cs` / `.gen.ers` / `.gen.lua`）与手写业务层分离」，支持反复拖拽重新生成，绝不丢失一行用户手写逻辑。
4. **编译期零开销 + 运行时热重载并存**：内置 UI 与高频游戏 HUD 用 C# Hooks 或 `.egox`（Roslyn 编译期零 GC 生成）；Mod / 策划界面用 `.html`/`.uxml` + `.css`/`.ess` 或生成的 `.ers`/`.lua` 热重载——全部共享同一 CSS 引擎与 L1 内核。
5. **渲染后端极薄化**：布局、Hooks、事件冒泡、裁切栈、滚动惯性、文本选区、IME 状态机 100% 留在 `EgoGui.Core`，保证 Dear ImGui、Godot 4.7 与 Standalone 三端行为 100% 一致。
