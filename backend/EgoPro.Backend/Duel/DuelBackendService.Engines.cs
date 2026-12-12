using EgoPro.Backend.Duel.Modern;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Core.Cards;
using YGOProSharp.NativeApi;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
    public static string NormalizeOcgEngine(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "edo" or "edo_ocg" or "ocgcore_edo" => "edo",
        "kcg" or "kcg_ocg" or "ocgcore_kcg" => "kcg",
        "ego_ocg" or "egoocg" or "ego" or "csharp" or "managed" => "ego_ocg",
        _ => "native"
    };

    public static string ResolveOcgEngine(string? raw, bool developerMode)
    {
        string engine = NormalizeOcgEngine(raw);
        return engine == "ego_ocg" && !developerMode ? "native" : engine;
    }

    public static string FormatOcgEngineLabel(string? engine) => NormalizeOcgEngine(engine) switch
    {
        "edo" => "EDO OCG",
        "kcg" => "KCG OCG",
        "ego_ocg" => "EgoOCG [实验性] (纯 C# 规则引擎)",
        _ => "OCGCore (原生 C++)"
    };

    internal static IOcgRuntime CreateOcgRuntime(string engine, bool noShuffle, ICardRepository cards) => engine switch
    {
        "edo" => new ModernRuntime(ModernEngine.Edo, noShuffle),
        // 通用 OcgCardData 没有 Ot。使用与本局服务器相同的卡库，保留完整 32 位归属掩码。
        "kcg" => new ModernRuntime(ModernEngine.Kcg, noShuffle,
            code => cards.TryGetCard(unchecked((int)code), out var card) ? unchecked((uint)card.Ot) : 0u),
        "ego_ocg" => new EgoOcgCompatRuntime(),
        "native" => new NativeOcgRuntime(),
        _ => throw new ArgumentOutOfRangeException(nameof(engine))
    };
}
