using System.Globalization;
using EgoGui.Core;
using EraScript;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend;

/// <summary>
/// Zero-Lua-stdlib EraScript sandbox host for custom Mod UIs!
/// Directly compiles and executes <c>.ers</c> UI modules
/// inside <see cref="EraRuntime"/> with strict <see cref="EraSandboxLimits"/>, driving a real <see cref="EgoUi"/> DOD Arena.
/// </summary>
public sealed class EraGuiSandboxHost
{
    private readonly EraRuntime _runtime;
    private readonly LuaTable _uiTable;
    private EgoUi? _activeUi;

    public EraGuiSandboxHost(int maxStepsPerFrame = 50_000)
    {
        _runtime = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: maxStepsPerFrame, ExecutionTimeout: TimeSpan.FromMilliseconds(200)));

        _uiTable = BuildUiLuaTable();
        _runtime.SetGlobal("ui", _uiTable);
        _runtime.Compiler.Catalog.RegisterGlobal("ui", EraType.Any);
    }

    public EraRuntime Runtime => _runtime;

    /// <summary>
    /// Compiles and loads an <c>.ers</c> UI module, returning its exported table/value.
    /// Throws <see cref="InvalidOperationException"/> if EraScript reports compile errors.
    /// </summary>
    public async ValueTask<LuaValue> LoadScriptModuleAsync(string ersSource, string virtualPath = "mod_ui.ers", CancellationToken ct = default)
    {
        var compiled = _runtime.Compiler.Compile(ersSource, virtualPath);
        if (!compiled.Success)
        {
            var errors = string.Join("; ", compiled.Diagnostics.Select(d => d.ToString()));
            throw new InvalidOperationException($"EraScript UI compile failed ({virtualPath}): {errors}");
        }

        var results = await _runtime.ExecuteCompiledAsync(compiled, virtualPath, ct).ConfigureAwait(false);
        return results.Length > 0 ? results[0] : LuaValue.Nil;
    }

    /// <summary>
    /// Executes an exported EraScript render function (e.g. <c>render_battle_banner(ui, props, handlers)</c>)
    /// directly onto the active <see cref="EgoUi"/> frame!
    /// </summary>
    public async ValueTask RenderModuleAsync(
        EgoUi ui,
        LuaValue moduleOrFunction,
        string? exportFunctionName,
        IReadOnlyDictionary<string, object?>? props = null,
        Action<string>? onHandlerInvoked = null,
        IEnumerable<string>? handlerNames = null,
        CancellationToken ct = default)
    {
        LuaFunction? renderFn = null;
        if (moduleOrFunction.TryRead<LuaFunction>(out var directFn))
        {
            renderFn = directFn;
        }
        else if (moduleOrFunction.TryRead<LuaTable>(out var modTable) && !string.IsNullOrEmpty(exportFunctionName))
        {
            var val = modTable[exportFunctionName];
            val.TryRead(out renderFn);
        }

        if (renderFn is null)
            throw new InvalidOperationException($"Exported EraScript render function '{exportFunctionName}' not found.");

        var propsTable = new LuaTable();
        if (props is not null)
        {
            foreach (var (k, v) in props)
                propsTable[k] = ToLuaValue(v);
        }

        var handlersTable = new LuaTable();
        if (handlerNames is not null && onHandlerInvoked is not null)
        {
            foreach (var hName in handlerNames)
            {
                var captured = hName;
                handlersTable[captured] = new LuaFunction((_, _) =>
                {
                    onHandlerInvoked(captured);
                    return ValueTask.FromResult(0);
                });
            }
        }

        _activeUi = ui;
        try
        {
            await _runtime.State.CallAsync(renderFn, new LuaValue[] { _uiTable, propsTable, handlersTable }, ct).ConfigureAwait(false);
        }
        finally
        {
            _activeUi = null;
        }
    }

    private LuaTable BuildUiLuaTable()
    {
        var tbl = new LuaTable();

        tbl["div"] = MakeContainerFunc(UiNodeKind.Box, EgoFlexDirection.Column);
        tbl["column"] = MakeContainerFunc(UiNodeKind.Box, EgoFlexDirection.Column);
        tbl["row"] = MakeContainerFunc(UiNodeKind.Box, EgoFlexDirection.Row);
        tbl["grid"] = MakeContainerFunc(UiNodeKind.Box, EgoFlexDirection.Column, forceGrid: true);
        tbl["scroll"] = MakeContainerFunc(UiNodeKind.Scroll, EgoFlexDirection.Column);

        tbl["label"] = new LuaFunction((ctx, _) =>
        {
            if (_activeUi is null) return ValueTask.FromResult(0);
            var id = ctx.ArgumentCount > 0 ? ctx.GetArgument<string>(0) : "lbl";
            var text = ctx.ArgumentCount > 1 ? FormatLuaArg(ctx.GetArgument(1)) : string.Empty;
            var opts = ctx.ArgumentCount > 2 && ctx.GetArgument(2).TryRead<LuaTable>(out var t) ? t : null;

            var leaf = _activeUi.Label(id, text);
            if (opts is not null)
                ApplyOpts(ref _activeUi.Arena.Get(leaf.NodeIndex).Style, opts, _activeUi.Theme);
            return ValueTask.FromResult(0);
        });

        tbl["button"] = new LuaFunction((ctx, _) =>
        {
            if (_activeUi is null)
                return ValueTask.FromResult(ctx.Return(false));

            var id = ctx.ArgumentCount > 0 ? ctx.GetArgument<string>(0) : "btn";
            var label = ctx.ArgumentCount > 1 ? FormatLuaArg(ctx.GetArgument(1)) : "Button";
            var opts = ctx.ArgumentCount > 2 && ctx.GetArgument(2).TryRead<LuaTable>(out var t) ? t : null;

            var btn = _activeUi.Button(id, label);
            if (opts is not null)
                ApplyOpts(ref _activeUi.Arena.Get(btn.NodeIndex).Style, opts, _activeUi.Theme);

            return ValueTask.FromResult(ctx.Return(btn.Clicked()));
        });

        tbl["progress_bar"] = new LuaFunction((ctx, _) =>
        {
            if (_activeUi is null) return ValueTask.FromResult(0);
            var id = ctx.ArgumentCount > 0 ? ctx.GetArgument<string>(0) : "bar";
            var val = ctx.ArgumentCount > 1 ? (float)ctx.GetArgument<double>(1) : 0.5f;
            var opts = ctx.ArgumentCount > 2 && ctx.GetArgument(2).TryRead<LuaTable>(out var t) ? t : null;

            var bar = _activeUi.ProgressBar(id, val);
            if (opts is not null)
                ApplyOpts(ref _activeUi.Arena.Get(bar.NodeIndex).Style, opts, _activeUi.Theme);
            return ValueTask.FromResult(0);
        });

        tbl["image"] = new LuaFunction((ctx, _) =>
        {
            if (_activeUi is null) return ValueTask.FromResult(0);
            var id = ctx.ArgumentCount > 0 ? ctx.GetArgument<string>(0) : "img";
            var opts = ctx.ArgumentCount > 2 && ctx.GetArgument(2).TryRead<LuaTable>(out var t) ? t : null;
            var img = _activeUi.Image(id, 1UL);
            if (opts is not null)
                ApplyOpts(ref _activeUi.Arena.Get(img.NodeIndex).Style, opts, _activeUi.Theme);
            return ValueTask.FromResult(0);
        });

        return tbl;
    }

    private LuaFunction MakeContainerFunc(UiNodeKind kind, EgoFlexDirection defaultDir, bool forceGrid = false) =>
        new(async (ctx, ct) =>
        {
            if (_activeUi is null) return 0;

            var id = ctx.ArgumentCount > 0 ? ctx.GetArgument<string>(0) : "box";
            LuaTable? opts = null;
            LuaFunction? body = null;

            if (ctx.ArgumentCount >= 2)
            {
                if (ctx.GetArgument(1).TryRead<LuaTable>(out var t)) opts = t;
                else if (ctx.GetArgument(1).TryRead<LuaFunction>(out var fn)) body = fn;
            }
            if (ctx.ArgumentCount >= 3 && ctx.GetArgument(2).TryRead<LuaFunction>(out var fn2))
                body = fn2;

            int nodeIdx;
            if (kind == UiNodeKind.Scroll)
            {
                nodeIdx = _activeUi.Scroll(id).NodeIndex;
            }
            else if (forceGrid)
            {
                nodeIdx = _activeUi.Grid(id, EgoGridTemplate.RepeatFr(2)).NodeIndex;
            }
            else
            {
                nodeIdx = (defaultDir == EgoFlexDirection.Row ? _activeUi.Row(id) : _activeUi.Column(id)).NodeIndex;
            }

            if (opts is not null)
                ApplyOpts(ref _activeUi.Arena.Get(nodeIdx).Style, opts, _activeUi.Theme);

            try
            {
                if (body is not null)
                    await ctx.State.CallAsync(body, ReadOnlySpan<LuaValue>.Empty, ct).ConfigureAwait(false);
            }
            finally
            {
                _activeUi.CloseOpenScope();
            }

            return 0;
        });

    private static void ApplyOpts(ref EgoNodeStyle style, LuaTable opts, EgoThemeVars theme)
    {
        if (TryReadStr(opts, "display", out var disp) && disp.Equals("grid", StringComparison.OrdinalIgnoreCase))
            style.Display = EgoDisplay.Grid;
        if (TryReadStr(opts, "flex_direction", out var dir) || TryReadStr(opts, "dir", out dir))
            style.FlexDirection = dir.Equals("row", StringComparison.OrdinalIgnoreCase) ? EgoFlexDirection.Row : EgoFlexDirection.Column;
        if (TryReadFloat(opts, "gap", out var gap)) style.Gap = gap;
        if (TryReadFloat(opts, "padding", out var pad) || TryReadFloat(opts, "pad", out pad)) style.Padding = EgoEdges.All(pad);
        if (TryReadFloat(opts, "width", out var w) || TryReadFloat(opts, "w", out w)) style.Width = EgoLength.Px(w);
        if (TryReadFloat(opts, "height", out var h) || TryReadFloat(opts, "h", out h)) style.Height = EgoLength.Px(h);
        if (TryReadFloat(opts, "flex_grow", out var g) || TryReadFloat(opts, "grow", out g)) style.FlexGrow = g;
        if (TryReadFloat(opts, "border_radius", out var r) || TryReadFloat(opts, "radius", out r)) style.Radius = EgoCornerRadii.All(r);
        if (TryReadFloat(opts, "font_size", out var fs)) style.FontSize = fs;
        if (TryReadStr(opts, "font_weight", out var fw) && fw.Equals("bold", StringComparison.OrdinalIgnoreCase)) style.Bold = true;
        if (TryReadStr(opts, "background", out var bg))
        {
            style.Background = bg.StartsWith("var(", StringComparison.OrdinalIgnoreCase) && bg.EndsWith(')')
                ? theme.GetColor(bg[4..^1].Trim())
                : EgoColor.FromHex(bg);
        }
    }

    private static bool TryReadStr(LuaTable tbl, string key, out string val)
    {
        var v = tbl[key];
        if (v.TryRead<string>(out var s) && !string.IsNullOrEmpty(s))
        {
            val = s;
            return true;
        }
        val = string.Empty;
        return false;
    }

    private static bool TryReadFloat(LuaTable tbl, string key, out float val)
    {
        var v = tbl[key];
        if (v.TryRead<double>(out var d))
        {
            val = (float)d;
            return true;
        }
        if (v.TryRead<string>(out var s))
        {
            var clean = s.EndsWith("px", StringComparison.OrdinalIgnoreCase) ? s[..^2].Trim() : s.Trim();
            if (float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
            {
                val = f;
                return true;
            }
        }
        val = 0f;
        return false;
    }

    private static string FormatLuaArg(LuaValue v)
    {
        if (v.TryRead<string>(out var s)) return s;
        if (v.TryRead<double>(out var d)) return d.ToString(CultureInfo.InvariantCulture);
        if (v.TryRead<bool>(out var b)) return b ? "true" : "false";
        return string.Empty;
    }

    private static LuaValue ToLuaValue(object? val) => val switch
    {
        null => LuaValue.Nil,
        string s => s,
        bool b => b,
        int i => i,
        long l => l,
        float f => f,
        double d => d,
        _ => val.ToString() ?? string.Empty,
    };
}
