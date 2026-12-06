# EgoGui

> **A cross-platform, language-agnostic UI library with a razor sharp focus on performance, simplicity and expressive power.**

EgoGui fuses the best strengths of **PanGui** (data-oriented zero-GC linear arena, multi-pass IMGUI, SDF rendering), **React** (zero-GC native Hooks, keyed reconciliation, context, subtree memoization), **HTML + Modern CSS** (Flexbox, CSS Grid, variables, pseudo-classes, spring transitions), **Unity UXML/USS** (hot-reloadable markup & stylesheets), and **Dear ImGui** (zero-boilerplate tools & 20-byte `ImDrawVert`-compatible draw buffers) — plus a canonical `EgoUiBlueprint` IR and multi-target code generator for **C#**, **EraScript (`.ers`)**, and **Lua**.

## Structure

- `src/EgoGui.Core` — Zero-dependency, NativeAOT-ready DOD linear arena, multi-pass Flex/Grid solver, zero-GC React Hooks (`EgoFiberStore`), CSS engine, and SDF/triangle draw buffer.
- `src/EgoGui.Markup` — Canonical `EgoUiBlueprint` IR, HTML/UXML/CSS/USS parser, and live zero-VDOM executor.
- `src/EgoGui.Codegen` — Multi-target source code generator (C# Partial/Hooks/ImGui, EraScript `.ers`, Lua 5.1/5.4/Luau, `.egox`/`.html`/`.uxml`).
- `tests/EgoGui.Core.Tests` — Comprehensive xUnit test suite including strict 0-byte/frame GC gates.
- `tests/EgoGui.Benchmarks` — High-precision latency and allocation benchmark harness.
