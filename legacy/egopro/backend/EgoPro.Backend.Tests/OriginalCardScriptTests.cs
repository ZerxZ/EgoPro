using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;
using YGOProSharp.NativeApi;

namespace EgoPro.Backend.Tests;

public sealed class OriginalCardScriptTests
{
    [Fact]
    public void NativeOcg_RegistersEveryOriginalCardWithoutLuaErrors()
    {
        var content = EraGameContentRegistry.GetOrLoadDefault();
        var cards = content.Cards.Where(c => c.Id is >= 90000101 and <= 90000340).ToArray();
        var scripts = OriginalStarlightPack.CreateScriptProvider(content);
        var data = new RepositoryCardDataProvider(OriginalStarlightPack.CreateCardRepository(content));
        using var runtime = new NativeOcgRuntime();
        runtime.Initialize(new OcgRuntimeOptions(".", ".", "", data, scripts));
        using var duel = runtime.DuelFactory.Create(42U);
        List<string> errors = [];
        duel.SetErrorHandler(errors.Add);
        duel.InitPlayers(8000, 5, 1);
        const CardType extra = CardType.Synchro | CardType.Xyz | CardType.Fusion | CardType.Link;
        foreach (var card in cards)
        {
            Assert.Equal($"c{card.Id}.lua", card.EffectScriptFile);
            duel.AddCard(card.Id, 0, (card.Type & (int)extra) != 0 ? CardLocation.Extra : CardLocation.Deck);
        }
        Assert.Empty(errors);
        Assert.Equal(53, duel.QueryFieldCount(0, CardLocation.Deck));
        Assert.Equal(6, duel.QueryFieldCount(0, CardLocation.Extra));
    }

    [Fact]
    public void Loader_PreservesPlainLuaAndRejectsInvalidFragmentNames()
    {
        var temp = Directory.CreateTempSubdirectory("egopro-card-");
        try
        {
            var path = Path.Combine(temp.FullName, "c1.lua");
            const string plain = "function c1.initial_effect(c) end";
            File.WriteAllText(path, plain);
            Assert.Equal(plain, CardLuaSource.Read(path));
            var lib = temp.CreateSubdirectory("lib");
            File.WriteAllText(Path.Combine(lib.FullName, "base.lua"), "local s = {}");
            File.WriteAllText(path, $"-- @egopro base\n{plain}");
            Assert.Equal("local s = {}" + Environment.NewLine + plain, CardLuaSource.Read(path));
            foreach (string part in new[] { "../other", "base base", "missing", "base.lua", " " })
            {
                File.WriteAllText(path, $"-- @egopro {part}\n{plain}");
                Assert.Throws<InvalidDataException>(() => CardLuaSource.Read(path));
            }
        }
        finally { temp.Delete(true); }
    }

    [Theory]
    [InlineData("builtin:astral_mecha")]
    [InlineData("unlisted:example-no-strategy")]
    public void ADeckIdIsNotAnExecutorName(string id) =>
        Assert.Equal("Lucky", DuelBotStrategy.Resolve(null, id, null));
}
