---
name: erascript
description: >
  Write EraScript .ers, .erc and .erk content, bind C# hosts, add custom config and kojo
  descriptors, build with EraWorkspace and diagnose compilation or localization issues.
  Use for games and integrations that consume EraScript.
---

# EraScript authoring and host integration

## EgoPro 工程约定

从 [EgoPro.slnx](../../../EgoPro.slnx) 所在仓库根执行命令。先核对 [目录与依赖](../../../docs/ARCHITECTURE.md)、[新版内容加载](../../../modules/content/README.md) 和 [EraScript MIT](../../../notices/EraScript.txt)。同级 `../EraScript` 保持只读，语言支持的语法还需在游戏宿主登记才能生效。

| 源文件 | 当前宿主约定 |
|---|---|
| [星辉城配置](../../../content/projects/starcity/data/) `.erc` | Xmake 风格调用。[PackCatalog](../../../modules/content/PackCatalog.cs) 注册 `story_pack`、`deck`、`rival`、`resident`、`activity`、`reply`、`ui_text`。卡片定义由 [CardBook](../../../modules/cards/CardBook.cs) 单独读取。每张卡、每个角色、每副预组独立一份文件 |
| [发牌规则](../../../content/projects/starcity/scripts/deal.ers) | [DealRule](../../../modules/content/EraScript/DealRule.cs) 调用 `rival_index(selected, seat)`，核对每次选牌后给两名宿敌分配剩余牌组的结果。索引从 0 开始 |
| [场景](../../../content/projects/starcity/scripts/scenes/) `.erk` | [SceneCompiler](../../../modules/content/Dialogue/SceneCompiler.cs) 每个文件调用一个具名 `@EVENT`，产出有顺序的台词。发言人来自宿敌与住民 ID。[Reading](../../../modules/story/Reading.cs) 在显示时处理姓名、称呼和牌组占位符。开局、选牌和回信选择由故事流程管理。场景文件顶层的 `@TEXT greeting`、`@TEXT inscription` 和 `@TEXT reply` 分别提供住民问候、纪念卡题词与回信末句，不计入演出句数。 |
| [决斗口上](../../../content/projects/starcity/scripts/duel/) `.erk` | [DuelDialogueCompiler](../../../modules/content/Dialogue/DuelDialogueCompiler.cs) 每个角色一个与 ERC 同名的文件，按 draw、activate、chain 各自选择一句。纯对白写到最后一句即可，未定义事件使用 `default.erk`。普通场景仍按一个文件一个事件编译。 |
| [住民 Mod](../../../content/mods/ryugu_sisters/) | [ContentAddons](../../../modules/content/ContentAddons.cs) 只读四行字面量 `mod.ers`。清单不执行代码，启用且允许随包的扩展可追加住民、纪念卡、场景、配套 PNG、受限三人联动怪兽和自由预组，参见[可用字段](../../../content/mods/ryugu_sisters/README.md)。游戏构建还有单独白名单，见[装载说明](../egopro-mod/references/loading.md) |
| [卡片效果](../../../content/projects/starcity/scripts/cards/) | 由 OCG 原生 Lua 运行，绑定和验证方式见[决斗模块](../../../modules/duel/README.md) |

新增声明先看 [ResidentConfig](../../../modules/content/Schema/ResidentConfig.cs) 与 [生成器引用](../../../modules/content/EgoPro.Content.csproj)，再同步编译目录、契约、消费逻辑及失败用例。游戏沿用 [ScriptSandbox](../../../modules/content/EraScript/ScriptSandbox.cs) 的独立 VM、步数与时间配额、零内置库和严格文件分离。不要套用后文通用示例里的 `UseCoreStd()`、工作区构建、系统库或未注册钩子。

```powershell
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet test tests/EgoPro.Content.Tests/EgoPro.Content.Tests.csproj -m:1
dotnet test tests/EgoPro.Workbench.Tests/EgoPro.Workbench.Tests.csproj -m:1
```

[归档剧场指令库](../../../legacy/egopro/backend/EgoPro.Backend/Scripting/EraTheaterCommands.cs)与[旧架构](../../../legacy/egopro/docs/ERASCRIPT_ARCHITECTURE.md)仅供历史对照。新版不能直接使用旧 `@CAST`、`@CUE`、资源门槛、`vn_scene` 或归档工具。下文及 references 中的通用语言示例需按当前宿主裁剪。

## Upstream EraScript reference

Start with the project's build script, neighboring content and host registrations. Check which catalog and VM the project uses before introducing new names.

## Choose a file

| File | Use | Important boundary |
| --- | --- | --- |
| `.erc` | Xmake-style configuration calls such as `chara("aria")` and `set_name("艾莉娅")` | Six built-in kinds, plus manifest or host descriptors. Top-level runtime logic triggers `ERA217` |
| `.ers` | Reusable logic, modules and `build.ers` | `StrictFileSeparation` rejects configuration scopes and kojo hooks here (`ERA219`) |
| `.erk` | Indented dialogue, choices, hooks and actions | Keep configuration in `.erc` (`ERA218`). Place character scenes under `kojo/<key>/` |

- Read [syntax and examples](references/syntax-and-generics.md) for inference, arrays, maps, results, defaults and dialogue. Use zero-based array indices and preserve map keys. Prefer `obj.method()`. Native Lua migration syntax may produce `ERA401`. Avoid custom generic declarations and metatable operations (`ERA223`).
- Read [C# bindings and backends](references/csharp-interop-and-backends.md) for the analyzer reference, generated method names, runtime installation and Lua targets. `EraRuntime.CreateStandalone()` is for isolated logic. Use `new EraRuntime()` for game content or `EraEngine` for a pluggable VM. Keep Lua libraries disabled. Opt into the C# `Math`, `Str` and `Rng` modules with `UseCoreStd()`.
- Read [workspace, localization and diagnostics](references/workspace-i18n-diagnostics.md) for build options, `build.ers`, output formats and diagnostic codes. Load all relevant config files before checking dependent scripts.

## Extend the host

1. Reference `EraScript.Generators` as an analyzer. Use `partial` C# declarations. Prefer `[EraModule]`, `[EraGlobal]` or `[EraHostType]` for regular APIs and `[EraSerializable]` for save data.
2. For a new `.erc` scope, use `[EraConfig("recipe", RegistryName = "Recipes")]`, `[EraConfigKey]` and field descriptors. For a new `.erk` event use `[EraKojoHook]`. For an action use `[EraKojoLibrary]` plus `[EraKojoCommand]`. Use `Localized = true` for a player-facing command's text.
3. Apply each generated `RegisterToCatalog` to the compiler, workspace and embedded LSP catalogs that parse this content. Install executable modules and command libraries into the actual VM with `InstallToLua` or `InstallToBackend`. A schema-only command needs a separate implementation. A custom context type also needs a registered type and a runtime value.
4. Verify the feature through the project's real host. Check `compiled.Diagnostics` and `compiled.ParaTranzEntries`. Run `ers check <data-directory>` for self-contained configs. That command cannot reproduce project-specific registrations or execute `build.ers`.

EgoPro 的 `.erk` 指令统一大写。段落自然结束，提前结束用 `@RETURN`。当前宿主采集台词并读取静态文本，尚未安装上游的舞台组件。下文通用示例中的登场、字幕、音乐和选项等指令需宿主单独提供。

单行可写 `@TEXT reply: 在店里等你`，台词用 `「{#reply}」` 引用同文件文案。只修改声明即可同步界面和剧情。见[回信结局](../../../content/projects/starcity/scripts/scenes/reply_wait.erk)。多条短文案可用一个 `@TEXT` 加多行缩进的 `键: 正文`，见[大厅](../../../content/projects/starcity/scripts/text/lobby.erk)。不要把宿主提供的 `{name}` 写成文案引用。

同一角色连续说话时，可以单写 `ryugu_aone:`，下一层每行一句，等同于逐行写 `ryugu_aone.normal:`。见[青音的决斗口上](../../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)。切换角色时退回原缩进。剧情与大厅用[分段播放器](../../../apps/game/features/story/dialogue/playback.gd)处理 `[-]` 确认和 `[WAIT 0.3]` 定时停顿。正文末尾的 `[>]` 自动继续，保留句中的显式确认。活动最后必须手动确认。每行只占一个剧情序号，决斗和预览只用可见正文。`@TEXT` 按字面显示。

剧情和大厅可用 `@CALL sisters` 调用后文段落，按[龙宫初遇](../../../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)的写法合说。`AS` 只改本句显示名。所有角色都要注册，首位提供单人立绘。`LOG: false` 略过当前场景的玩家回看。决斗口上禁用合说和 `AS`。

迁移旧稿时，先把原来的 `[-]` 改成 `[WAIT 0.25]`，再把原来的 `[>]` 改成 `[-]` 或 `[PAUSE]`。


## Core Patterns

### 1. Roslyn Zero-Reflection C# Binding (`[EraModule]` & `[EraHostType]`)

```csharp
using EraScript.Attributes;
using EraScript.Runtime;

[EraModule] // Module name auto-derived as "DuelApi"; methods -> snake_case (Async stripped)
public sealed partial class DuelApiModule
{
    public int CalcDamage(int atk, int def, double mult = 1.0) => // DuelApi.calc_damage
        (int)Math.Max(0, (atk - def) * mult);

    public async ValueTask<string> AskChoiceAsync(string prompt, CancellationToken ct) // DuelApi.ask_choice
    {
        await Task.Delay(10, ct);
        return "accept";
    }

    [EraIgnore]
    public void InternalReset() { }
}

[EraHostType]
public sealed partial class PlayerProfile
{
    public string Name { get; set; } = "Duelist"; // profile.name
    public int Level { get; set; } = 1;           // profile.level
    public int LevelUp(int gain = 1) => Level += gain; // profile.level_up
}

```

In the host async entry point, import `EraScript.Runtime` and register the two types.

```csharp
using var rt = new EraRuntime().UseCoreStd(rngSeed: 42);
var api = new DuelApiModule();
api.InstallToLua(rt.State);
DuelApiModule.RegisterToCatalog(rt.Compiler.Catalog);

PlayerProfile.RegisterToCatalog(rt.Compiler.Catalog);
var profile = new PlayerProfile();
rt.SetGlobal("profile", profile.ToLuaTable());
rt.Compiler.Catalog.RegisterGlobal("profile", rt.Compiler.Catalog.NamedTypes["PlayerProfile"]);
```

### 2. Hooks and dialogue

In a strict project, put the hook in `kojo/aria/opening.erk`. This example assumes the host installed `bgm`, `ask`, the dialogue handler and the character instance.

```erk
@TALK(PRIORITY: 250, ONCE: true)
@KOJO opening
    @BGM "morning_bossa"
    .smile: 欢迎回来，{player}！
    @CHOICE "latte" 点一杯拿铁
        @DO aria.favor += 8
    @CHOICE "later" 稍后再来
        @RETURN false
```

`@BGM "morning_bossa"` calls `bgm("morning_bossa")`. The host supplies `{player}`. Use `${aria.favor}` for an expression evaluated by the script. Keep translatable script text in quoted strings with placeholders. A backtick template in a localized call may trigger `ERA301`.

With strict separation disabled, a hook can also be expressed as an `.ers` function. The following example additionally needs a `camera_zoom` binding and a registered character.

```ers
enum DuelPhase { Draw, Standby, Main1, Battle, Main2, End }
record TurnSummary(actor: string, favor_gain: int)

@Talk(priority: 250, once: true)
function morning_duel(dmg: Chara, phase: DuelPhase) {
    using dmg
    defer camera_zoom(1.0)
    camera_zoom(1.25)

    const phase_label = phase switch #complete {
        DuelPhase.Draw | DuelPhase.Standby => "准备阶段",
        DuelPhase.Main1 | DuelPhase.Main2  => "主要阶段",
        DuelPhase.Battle                   => "战斗阶段",
        DuelPhase.End                      => "结束阶段"
    }

    smile("现在是 {phase}，交给我吧！", { phase: phase_label })

    // Zero-await async call to C# DuelApiModule.AskChoiceAsync
    const choice = DuelApi.ask_choice("发起决斗？")
    const summary = TurnSummary(dmg.name, 20)
    favor = favor + summary.favor_gain
    return choice
}
```

### 3. Switching Lua Targets & Pluggable VM Backends

```csharp
using EraScript.CodeGen;
using EraScript.Runtime.Abstractions;
using EraScript.Runtime.NLua;
using EraScript.Runtime.MoonSharp;

// Native C Lua 5.4 (emits `local x <const>`)
using var nlua = new EraEngine(new NLuaBackend(LuaTarget.Lua54)).UseCoreStd();
var (_, r1) = await nlua.ExecuteAsync("const x = 42; return x", "demo.ers");

// Pure C# MoonSharp (Lua 5.1 mode: continue lowers to repeat..until true)
using var moon = new EraEngine(new MoonSharpBackend(LuaTarget.Lua51)).UseCoreStd();
var (_, r2) = await moon.ExecuteAsync("const x = 42; return x", "demo.ers");
```

### 4. `EraWorkspace` Multi-File Build & Localization Export

```csharp
using EraScript.CodeGen;
using EraScript.Localization;
using EraScript.Workspace;

var ws = EraWorkspace.Create("core_mod", new EraWorkspaceOptions
{
    BaseDirectory = "./content",
    OutputDirectory = "./dist",
    TargetLua = LuaTarget.Lua54,
    EmitLuaFiles = true,
});
ws.Define("MASTER_LP", 8000L);
ws.Options.ExportLocalizationFormats.Add(LocalizationFormat.ParaTranzJson);
ws.Options.ExportLocalizationFormats.Add(LocalizationFormat.GettextPo);
ws.Options.ExportLocalizationFormats.Add(LocalizationFormat.GodotCsv);
ws.AddDataDirectory("data");
ws.AddScriptDirectory("scripts");
ws.AddKojoDirectory("kojo");
var report = await ws.BuildAsync();
```

## Gotchas

- **Missing `partial` on `[EraModule]` / `[EraGlobal]` / `[EraHostType]`** → Roslyn generator
  cannot emit `InstallToLua` / `RegisterToCatalog` / `ToLuaTable`. Always declare `partial class`.
- **Forgot `RegisterToCatalog(catalog)`** → scripts run dynamically but static checks won't know
  host members or produce `InferredTypeHint` / typo errors.
- **Calling `string.sub` / `math.floor` / `os.time` in `.ers`** → fails at runtime because all
  Lua standard libraries are disabled. Call `.UseCoreStd()` and use `Str.sub`, `Math.floor`, `Rng.next_int`.
- **Using backtick template strings inside `dmg.smile(...)`** → triggers `ERA301` warning and
  breaks ParaTranz extraction. Use `"你好，{player}"` with named `{placeholder}` instead.
- **Dynamic object typo warning `ERA214`** → writing `let bag = { hp: 100 }; bag.mp = 50`
  automatically extends the object shape (`{ hp: int, mp: int }`); reading an undeclared key
  (`bag.hpp`) emits non-blocking warning `ERA214`.
- **Accessing nullable `Chara?` directly (`c.favor`)** → compile error `ERA203`. Guard with
  `if (c is null) return` (flow narrowing works both in functions and at top level) or use `c?.favor ?? 0`.
- **Forgetting a member in `switch #complete`** → compile error `ERA212` listing missing enum cases.
- **Using `Map<int, T>` vs `T[]`** → `T[]` is 0-based (emitter shifts `+1` for Lua arrays);
  `Map<K, V>` preserves exact integer keys without `+1` shift.
