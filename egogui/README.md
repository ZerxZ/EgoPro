# EgoGui 开发指南

EgoGui 是 EgoPro 使用的 .NET 10 界面库。布局、输入状态、控件与绘制命令可以在 Godot 之外测试。游戏如何更新存档、判定行动或结算决斗，由后端决定。只想改配色、快捷入口或文本，请直接看[界面与主题 Mod](../data/ui/README.md)。

## 先找到实际绘制入口

- 大厅、剧场外框、卡组编辑器和决斗 HUD 由 [Godot 画布宿主](../bridge/ui/EgoGuiCanvasHost.cs)的子类设置 `RenderCallback`。例如[大厅](../bridge/ui/MainLobbyEgoUiHost.cs)把状态与回调传给 `MainLobbyViews.RenderAll`。宿主负责输入转换、纹理、绘制提交及原生 `LineEdit` 的焦点与输入法。
- 行动总览、地图、住家和商店等面板由 [GDScript 舞台](../frontend/rpg/era_rpg_stage.gd)挂载。以行动总览为例，[桥接层](../bridge/ui/exploration/ExplorationActionBridge.cs)提供视图数据，[面板](../frontend/rpg/action_drawer.gd)负责布局、翻页与选择。修改控件库不会自动改变这些原生面板。
- 宿主也支持 `ExternalBlueprintPath`、`BlueprintBindings` 和 `OnBlueprintEvent`。同时设置回调与蓝图时优先执行回调。修改 `.egox` 后看不到变化，先确认当前宿主是否真的在渲染蓝图。

### 插画、排版和输入

[备战封面与页签](../bridge/ui/lobby/DuelHubShowcase.cs)和[席位](../bridge/ui/lobby/DuelHubLineup.cs)分别管理画面与卡组选择。装饰层独立于热区。主题、语言和字号改变时复用当前模式与角色。文字用 `Typeface(EgoFontRole.…)` 指定用途，普通界面使用宿主字体，标题缩写用 `DisplayFace()`。自定义宿主可实现 `IEgoTextMeasurer.MeasureStyledText` 和 `MeasureStyledLineHeight`。度量与绘制必须选择同一个字体。参见[字体规则](../docs/UI_FONTS.md)和[界面制作](../.agents/skills/egopro-dev/references/ui.md)。

## 模块与职责

| 修改目标 | 入口 |
| --- | --- |
| 节点、输入、布局与绘制队列 | [Core](src/EgoGui.Core/) 中的 `EgoUi`、`EgoInput`、`EgoLayoutSolver`、`EgoDrawBuffer` |
| 组件、焦点、弹层、滚动与导航 | [Widgets](src/EgoGui.Widgets/) 中的 `EgoFocusNavigator`、`EgoScreenStack`、`EgoVirtualList` 等 |
| 编辑器输入与绘制 | [CodeEditor](src/EgoGui.Widgets/CodeEditor/) 中的 `EgoCodeEditor.Render` 组织一帧，`EgoCodeEditorState` 保留文档状态，`Keyboard`、`Pointer`、`Editing`、`Canvas` 分别处理键盘、指针、编辑与绘制。[语法高亮](src/EgoGui.Widgets/EgoCodeSyntax.cs)独立提供 |
| 剧情显示 | [Dialogue](src/EgoGui.Widgets/Dialogue/) 中的 `EgoDialogueBalloon` 分派布局，`RichText` 和 `Speaker` 处理文字与说话人，`EgoDialogueResponsesMenu` 与 `EgoDialogueBacklogView` 分别处理选项和回顾。组件支持的布局不等同于游戏提供的模式 |
| 蓝图读取、保存和预览 | [Markup](src/EgoGui.Markup/) 和 [Designer](src/EgoGui.Designer/) 共用 `EgoUiBlueprint` |
| 编译期辅助 | [Generator](src/EgoGui.Generator/) 作为 Roslyn 分析器提供样式、补间、表单及显式注册的 `.egox` 编译支持 |
| 其他宿主与绘制适配 | [Native](src/EgoGui.Native/)、[ImGui](src/EgoGui.Backend.ImGui/)、[Standalone](src/EgoGui.Backend.Standalone/)、[Spine](src/EgoGui.Spine/) |

主项目的实际依赖见 [EgoPro.csproj](../EgoPro.csproj)。单独构建控件库时，[EgoGui.slnx](EgoGui.slnx) 还会构建 CLI、设计器等工具。Spine 适配依赖的两版本运行库各有许可，见 [4.2](third_party/spine-csharp-4.2/LICENSE) 和 [4.3](third_party/spine-csharp-4.3/LICENSE)。

## 蓝图工作流

将下面的内容保存为 `sample.egox`。宿主给 `title` 绑定文本，点击按钮会发送 `confirm` 事件。宿主自行决定允许执行的动作。

```xml
<component name="Sample" props="string title">
  <column id="panel" style="gap: 8px">
    <span id="heading">{title}</span>
    <button id="submit" onclick="{confirm}">确认</button>
  </column>
</component>
```

从仓库根目录执行 `dotnet run --project egogui/src/EgoGui.Cli -- check sample.egox`。检查器解析文件并报告节点、属性和样式规则数量。成功解析只说明文件可读。当前[运行器](src/EgoGui.Markup/EgoBlueprintRunner.cs)显式处理文本、按钮、进度条、图片与容器，图片使用占位纹理。未实现的标签可能作为普通容器显示。

[设计器文档](src/EgoGui.Designer/EgoDesignerDocument.cs)用 `LoadFromEgox` 加载，`SaveToEgox` 返回蓝图文本。嵌入方设置 `EgoDesignerView.OnSaveRequested` 后可显示「保存蓝图」，由嵌入方选择保存位置并写入文件。工具栏保留撤销、重做与预览。CLI 和设计器已移除多语言源码导出。现有 `.egox` 文件仍可读写，游戏语言包和编辑器的语法高亮独立工作。

## 维护与验证

1. 先确认改动属于通用控件、游戏专用组件还是具体页面。通用控件只接收显示数据和事件，不读取世界档案，也不要反向引用大厅或决斗页面。角色编辑器与剧本工作台共用的 `EgoCodeEditor.Render` 可作为参考。
2. 主按钮颜色与可读文字从[主题适配](../bridge/ui/components/EgoProThemes.cs)获取。显示文案通过 `ViewText` 或 `BackendBridge.ui_text` 获取，选择项使用稳定 ID。下层控件在弹窗打开时不得响应快捷键，原生输入期间优先交给输入法。
3. 在仓库根目录运行以下命令。编辑器文档往返与撤销用例见 [EgoDesignerDocumentTests](tests/EgoGui.Core.Tests/EgoDesignerDocumentTests.cs)。涉及游戏宿主的变更还需执行[项目回归](../docs/TESTING.md)。

```powershell
dotnet build egogui/EgoGui.slnx
dotnet test egogui/tests/EgoGui.Core.Tests/EgoGui.Core.Tests.csproj
```

## EgoGui 2.0 设计方向

计划先用行动总览、卡牌详情和设置表单验证组件组合。目标是让页面只声明内容、绑定数据和响应事件，由共用组件处理安全区、焦点恢复、主题与布局。自定义组件标签、插槽、按 ID 重用列表项和跨宿主的统一弹层栈仍需实现和验证。现阶段请沿用上文的实际入口。
