using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using Lua;

namespace EgoPro.Backend;

public sealed record EraCutinMessage(
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string Text,
    int AriaFavor,
    int FavorDelta);

/// <summary>
/// 封装独立上游库 <see cref="EraRuntime"/>（零内置库 LuaCSharp 沙箱 + <see cref="EraSandboxLimits"/>），
/// 在决斗关键节点执行 <c>.erk</c> / <c>.ers</c> 角色联动钩子并产出前端特写气泡。
/// </summary>
public sealed class EraDuelCutinEngine : IDisposable
{
    private const string FallbackKojoSource = """
        @EVENT("duel_start")
        @KOJO on_duel_start
            aria.excited: 决斗盘投影展开完毕！这一局也请多指教啦！
            leon.smirk: 别大意了，用真正的实力一决胜负吧。
            @RETURN true

        @EVENT("duel_ace_summon")
        @KOJO on_ace_summon
            aria.smile: 星芒回路全开——交给我来开辟胜利的道路吧！
            @DO aria.favor += 3
            @RETURN true

        @EVENT("duel_heavy_damage")
        @KOJO on_heavy_damage
            aria.surprised: 唔……冲击力好强！但还没结束，我们还能反击！
            @RETURN true

        @EVENT("duel_victory")
        @KOJO on_duel_victory
            aria.excited: 太棒啦！漂亮的决胜一击，好感与默契又提升了不少呢！
            @DO aria.favor += 5
            @RETURN true

        @EVENT("duel_defeat")
        @KOJO on_duel_defeat
            leon.smirk: 还差一点火候，调整好构筑随时再来挑战我吧。
            aria.normal: 没关系，复盘一下刚才的连锁时点，下一局一定赢回来！
            @DO aria.favor += 1
            @RETURN true
        """;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly EraRuntime _runtime;
    private readonly LuaTable _ariaTable;
    private readonly LuaTable _leonTable;
    private readonly List<(string SpeakerKey, string SpeakerName, string Expr, string Text)> _stagedSays = new();
    private bool _disposed;

    public EraDuelCutinEngine(string? kojoFilePath = null)
    {
        _runtime = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 50_000, ExecutionTimeout: TimeSpan.FromMilliseconds(300)));

        _ariaTable = new LuaTable
        {
            ["key"] = "aria",
            ["name"] = "艾莉娅",
            ["call_name"] = "艾莉娅",
            ["favor"] = 50,
        };
        _leonTable = new LuaTable
        {
            ["key"] = "leon",
            ["name"] = "雷欧",
            ["call_name"] = "雷欧",
            ["favor"] = 20,
        };

        _runtime.SetCharacter("aria", _ariaTable);
        _runtime.SetCharacter("leon", _leonTable);
        _runtime.SetCharacter("self", _ariaTable);
        _runtime.UseSayHandler((req, _) =>
        {
            string speakerKey = "aria";
            string speakerName = "艾莉娅";
            if (req.Speaker.TryRead<LuaTable>(out LuaTable? tbl))
            {
                if (tbl["key"].TryRead<string>(out string? k) && !string.IsNullOrWhiteSpace(k))
                    speakerKey = k;
                if (tbl["name"].TryRead<string>(out string? n) && !string.IsNullOrWhiteSpace(n))
                    speakerName = n;
            }
            else if (req.Speaker.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
            {
                speakerKey = s;
                speakerName = s == "leon" ? "雷欧" : s;
            }

            _stagedSays.Add((speakerKey, speakerName, req.Expression, req.Text));
            return ValueTask.CompletedTask;
        });

        string source = !string.IsNullOrWhiteSpace(kojoFilePath) && File.Exists(kojoFilePath)
            ? File.ReadAllText(kojoFilePath)
            : FallbackKojoSource;
        string virtualName = !string.IsNullOrWhiteSpace(kojoFilePath) ? kojoFilePath : "kojo/aria/duel_cutin.erk";

        _runtime.ExecuteAsync(source, virtualName).GetAwaiter().GetResult();
    }

    public int CurrentAriaFavor => ReadIntField(_ariaTable, "favor", 50);

    public async Task<IReadOnlyList<EraCutinMessage>> TriggerEventAsync(string eventName, CancellationToken ct = default)
    {
        if (_disposed)
            return [];

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _stagedSays.Clear();
            int beforeFavor = CurrentAriaFavor;
            await _runtime.Hooks.InvokeAsync(
                _runtime.State,
                "Event",
                args: [],
                predicate: entry => entry.PositionalArgs.Count > 0 &&
                                    entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                    string.Equals(ev, eventName, StringComparison.Ordinal),
                stopOnHandled: true,
                ct: ct).ConfigureAwait(false);
            int afterFavor = CurrentAriaFavor;
            int delta = afterFavor - beforeFavor;

            if (_stagedSays.Count == 0)
                return [];

            List<EraCutinMessage> list = new(_stagedSays.Count);
            for (int i = 0; i < _stagedSays.Count; i++)
            {
                var item = _stagedSays[i];
                int itemDelta = (i == _stagedSays.Count - 1) ? delta : 0;
                list.Add(new EraCutinMessage(item.SpeakerKey, item.SpeakerName, item.Expr, item.Text, afterFavor, itemDelta));
            }

            return list;
        }
        catch
        {
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    private static int ReadIntField(LuaTable tbl, string key, int fallback)
    {
        LuaValue v = tbl[key];
        if (v.TryRead<double>(out double d))
            return (int)Math.Round(d);
        return fallback;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _runtime.Dispose();
        _gate.Dispose();
    }
}
