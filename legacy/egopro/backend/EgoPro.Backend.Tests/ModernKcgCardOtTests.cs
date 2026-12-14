using Xunit;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class ModernKcgCardOtTests
{
    private const int Code = 90001249;

    [Fact]
    public void KcgScriptReadsAllOtBitsFromItsOwnRoom()
    {
        const uint combined = 0x80000024u;
        var first = new CompositeCardRepository(Cards(combined), Cards(1));
        var second = Cards(2);
        using var a = Runtime(first, first, combined);
        using var b = Runtime(second, second, 2);
        // 两个房间用同一卡号，并在初始化第二个房间后才从第一个房间查牌。
        CheckCard(a);
        CheckCard(b);
    }

    [Fact]
    public void ProviderOnlyCardHasNoImplicitOt()
    {
        using var runtime = Runtime(EmptyCardRepository.Instance, Cards(4), 0);
        CheckCard(runtime);
    }

    private static InMemoryCardRepository Cards(uint ot) =>
        new([new DiyCardEntry { Id = Code, Type = 0x21, Ot = unchecked((int)ot) }.ToCard()]);

    private static IOcgRuntime Runtime(ICardRepository cards, ICardRepository providerCards, uint expected)
    {
        var scripts = new InMemoryScriptProvider();
        scripts.RegisterText($"c{Code}.lua", $"""
            function c{Code}.initial_effect(c)
                local observed = 0
                for bit = 0, 31 do
                    local mask = 1 << bit
                    if c:IsOType(mask) then observed = observed | mask end
                end
                c{Code}.observed = observed
            end
            """);
        scripts.RegisterText("verify_ot.lua", $"assert(c{Code}.observed == {expected})");
        var runtime = DuelBackendService.CreateOcgRuntime("kcg", true, cards);
        runtime.Initialize(new OcgRuntimeOptions("", "", "", new RepositoryCardDataProvider(providerCards), scripts));
        return runtime;
    }

    private static void CheckCard(IOcgRuntime runtime)
    {
        using var duel = runtime.DuelFactory.Create(1234u);
        var errors = new List<string>();
        duel.SetErrorHandler(errors.Add);
        duel.InitPlayers(8000, 5, 1);
        duel.AddCard(Code, 0, CardLocation.Deck);
        int verified = duel.PreloadScript("verify_ot.lua");
        Assert.Empty(errors);
        Assert.Equal(1, verified);
    }
}
