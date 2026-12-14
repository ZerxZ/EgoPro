using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace EgoPro.Backend.Duel.Modern;

internal enum ModernEngine { Edo, Kcg }

/// <summary>服务器按轮次创建会话。MR5 和洗牌规则须在首次查牌前确定。</summary>
internal sealed class ModernRuntime(ModernEngine engine, bool noShuffle, Func<uint, uint>? readCardOt = null)
    : IOcgRuntime, IDuelFactory
{
    private OcgRuntimeOptions? _options;
    public IDuelFactory DuelFactory => this;

    public void Initialize(OcgRuntimeOptions options)
    {
        OcgNativeResolver.EnsureInitialized();
        // 在加入房间前解析对应的原生库。缺失时直接报告，不能悄悄改用另一个规则核心。
        _ = engine == ModernEngine.Edo ? EdoDuelSession.GetVersion() : KcgDuelSession.GetVersion();
        _options = options;
    }

    public IDuelSession Create(uint seed) => Create([seed]);
    public IDuelSession CreateLegacy(uint seed) => Create(seed);

    public IDuelSession Create(ReadOnlySpan<uint> seedSequence)
    {
        var options = _options ?? throw new InvalidOperationException("OCG runtime is not initialized.");
        return new ModernSession(engine, options, ExpandSeed(seedSequence), noShuffle, readCardOt);
    }

    // SplitMix64 将房间的短种子扩展为两个原生核心所需的四个非全零随机状态字。
    private static ulong[] ExpandSeed(ReadOnlySpan<uint> values)
    {
        ulong state = 0;
        foreach (uint value in values)
            state = unchecked(state * 0x9E3779B97F4A7C15UL + value);
        var seed = new ulong[4];
        for (int i = 0; i < seed.Length; i++)
        {
            ulong z = unchecked(state += 0x9E3779B97F4A7C15UL);
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            seed[i] = z ^ (z >> 31);
        }
        return seed;
    }

    public void Dispose() => _options = null;
}
