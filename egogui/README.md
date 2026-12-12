# EgoGui

EgoPro 中的使用约定见 [内容分层](../docs/ERASCRIPT_ARCHITECTURE.md)。控件库只处理布局、输入、焦点和绘制。游戏文案通过 Godot 宿主的 `ViewText` 注入，业务数值、对话路径和存档均由纯 C# 后端提供。请保持控件库可独立测试。

> **A cross-platform, language-agnostic UI library with a razor sharp focus on performance, simplicity and expressive power.**

EgoGui fuses the best strengths of **PanGui** (data-oriented zero-GC linear arena, multi-pass IMGUI, SDF rendering), **React** (zero-GC native Hooks, keyed reconciliation, context, subtree memoization), **HTML + Modern CSS** (Flexbox, CSS Grid, variables, pseudo-classes, smooth easing & spring transitions), **Unity UXML/USS** (hot-reloadable markup & stylesheets), and **Dear ImGui** (zero-boilerplate tools & 20-byte `ImDrawVert`-compatible draw buffers) — plus **Roslyn compile-time source generators**, a **CodeMirror-class code editor**, and a canonical `EgoUiBlueprint` IR.

## Structure

- `src/EgoGui.Core` — Zero-dependency, NativeAOT-ready DOD linear arena, multi-pass Flex/Grid solver, zero-GC React Hooks (`EgoFiberStore`), zero-GC Tween engine (`EgoEase`/`EgoEasing` + CSS `CubicBezier` + `EgoTweenTimeline` + `UseTween`/`UseMountTween`/`UseLoopTween` + automatic node `.Transition()`), CSS engine, and SDF/triangle draw buffer.
- `src/EgoGui.Generator` — Roslyn Incremental Source Generators (0 reflection, NativeAOT-safe):
  - `[EgoFluentStyle]`: emits 45+ shared fluent style/transform/transition/query methods onto ref-struct handles.
  - `[EgoTweenTarget]`: emits zero-GC struct `Lerp`, `ApproximatelyEquals`, `ui.UseTween(in T)`, and `ui.UseMountTween(in T, in T)`.
  - `[EgoAutoForm]` + `[EgoField]`: compiles C# data models directly into grouped Inspector/Form UI (`RenderEgoForm`).
  - `.egox` compile-time markup & CSS generator (`transition`, `hover-scale`, `active-scale`, `opacity`, `monospace`).
- `src/EgoGui.Widgets` — Complete HeroUI-inspired widget library with smooth Tween motion:
  - Core controls, overlays (`Modal`, `Drawer`, `Popover`, `ContextMenu`, `Tooltip`), navigation (`Tabs`, `SegmentedControl`, `Disclosure`, `Select`), forms, feedback (`Meter`, `ProgressCircle`, `ToastHost`), color picker, rich text, curves/radar charts.
  - Modern UI components: `EgoCommandPalette` (`Ctrl+K`), `EgoStepper`, `EgoTimeline`, `EgoRating`, `EgoTagInput`, `EgoToggleCard`, `EgoStatCard` (+ `AnimatedCounter` + `EgoSparkline`), `EgoCarousel`, `EgoRadialKnob`, `EgoFileDropZone`, `EgoCollapsibleSideNav`.
  - EraScript-native VN & Spatial Dialogue suite (`Dialogue/`): `EgoDialogueParser` (`.erk` pacing `[-]`/`[>]`/`[wait]`/`[speed]`, nested `[if]`, `[ruby]`/`[wave]`/`[shake]`), `EgoDialogueState` (smart Latin/CJK punctuation pause & async inline directive gate), `EgoDialogueSessionController` (thread-safe EraScript coroutine lifecycle & anti-flicker mutation hide cooldown), `EgoDialogueBalloon` (`GalgameClassic`, `NvlFullscreen`, `CompactSpeechBalloon` + concurrent chorus sublines), `EgoDialogueSpatialBubble` & `EgoDialogueMarkerRegistry` (2D/3D multi-speaker world bubbles), `EgoDialogueActionPrompt` & `EgoDialogueActionableRegistry` (proximity interaction prompts), `EgoDialogueResponsesMenu`, `EgoDialogueBacklogView`, and `EgoDialogueDebuggerView`.
  - CodeMirror-class `EgoCodeEditor`: virtualized O(visible lines) canvas, 6-language syntax highlighting (`EraScript`/`.erk` with inline dialogue tags, `EraConfig`, `C#`, `Lua`, `JSON`, `PlainText`), code folding, matching brackets, word highlight, indent guides, Undo/Redo, multi-line indent/comment/duplicate/move, animated Find & Replace (`Ctrl+F`/`Ctrl+H`), Autocomplete (`Ctrl+Space`), inline diagnostic squiggles, GPU Minimap, and Status Bar.
- `src/EgoGui.Markup` — Canonical `EgoUiBlueprint` IR, HTML/UXML/CSS/USS parser, and live zero-VDOM executor.
- `src/EgoGui.Spine` — Version-agnostic Spine 4.2/4.3 mesh emitter for EgoGui draw buffers.
- `src/EgoGui.Codegen` — Multi-target source code generator (C# Partial/Hooks/ImGui, EraScript `.ers`, Lua 5.1/5.4/Luau, `.egox`/`.html`/`.uxml`).
- `tests/EgoGui.Core.Tests` — Core, Tween, Roslyn Generator, CodeEditor, and Widgets xUnit test suite including strict 0-byte/frame GC gates.
