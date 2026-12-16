using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string NormalPrices = "data/singles/01_normal.erc";
    private const string UltraPrices = "data/singles/04_ultra.erc";

    [Fact]
    public void SinglePricesCoverEachBaseCardOnceAndUseTheHighestPrintRarity()
    {
        var files = Sample();
        // 同一张卡又以 N 收录到主题包时，主包的 UR 价仍然有效。
        files[AstralPath] = files[AstralPath].Replace("set_ultra([90000305])", "set_ultra([90000329])")
            .Replace("90000301", "90000305");
        files["data/cards/mods/example/90001111.erc"] = "card(\"c90001111\")";
        var pack = PackReader.Load(files);
        var prices = pack.SinglePrices.ToDictionary(item => item.Code);
        var sold = pack.ShopDecks.SelectMany(deck => deck.Main.Concat(deck.Extra)).Distinct().Order();
        Assert.Equal(sold, prices.Keys.Order());
        Assert.DoesNotContain(90001111, pack.BaseCardCodes.AsEnumerable());
        Assert.Equal(new SinglePrice(90000102, "N", 20, 1), prices[90000102]);
        Assert.Equal(new SinglePrice(90000205, "R", 48, 2), prices[90000205]);
        Assert.Equal(new SinglePrice(90000319, "SR", 100, 3), prices[90000319]);
        Assert.Equal(new SinglePrice(90000305, "UR", 180, 4), prices[90000305]);

        foreach (string path in files.Keys.Where(p => p.StartsWith("data/singles/")).ToArray()) files.Remove(path);
        var retired = PackReader.Load(files);
        Assert.Empty(retired.SinglePrices);
        Assert.Equal(pack.BaseCardCodes.Order(), retired.BaseCardCodes.Order());
    }

    [Theory]
    [InlineData("set_buy(180)", "set_buy(4)")]
    [InlineData("set_buy(180)", "set_buy(4294967476)")]
    [InlineData("set_sell(4)", "")]
    [InlineData("set_sell(4)", "set_sell(5)")]
    [InlineData("90000305", "90000317")]
    [InlineData("90000305", "90000102")]
    [InlineData("90000305", "90001111")]
    [InlineData("90000305", "4294967297")]
    [InlineData("UR", "SSR")]
    public void InvalidSinglePriceReportsItsSource(string before, string after)
    {
        var files = Sample();
        files["data/cards/mods/example/90001111.erc"] = "card(\"c90001111\")";
        files[UltraPrices] = files[UltraPrices].Replace(before, after);
        Assert.Contains(UltraPrices, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void SinglePriceRejectsWrongTierAndNestedAddonPaths()
    {
        var files = Sample();
        files[NormalPrices] = files[NormalPrices].Replace("90000102", "90000305");
        Assert.Contains(NormalPrices, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files = Sample();
        const string nested = "data/singles/mods/example/normal.erc";
        files[nested] = files[NormalPrices];
        files.Remove(NormalPrices);
        Assert.Contains(nested, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
