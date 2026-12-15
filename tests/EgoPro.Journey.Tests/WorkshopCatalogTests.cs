using EgoPro.Cards;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class WorkshopCatalogTests
{
    [Fact]
    public void OneOrderingSpansPackageAndMountedCardsAndFollowsTheSelectedLimitTable()
    {
        var original = new CardData { Id = 90000099, Type = 0x21, Level = 4, Atk = 1700, Name = "雨夜" };
        var spell = new CardData { Id = 11, Type = 2, Name = "晴天", Effects = ["雨夜让星光亮起"] };
        var monster = new CardData { Id = 12, Type = 0x21, Level = 8, Atk = 1700, Race = 8192, Name = "远行" };
        var cards = new LocalCardSearch(CardCatalog.InDeckOrder([original, spell, monster]).ToArray());
        var limits = new Dictionary<int, int> { [monster.Id] = 1 };
        static string Traits(CardData card) => card.Race == 8192 ? "龙族" : "";

        Assert.Equal([monster, original, spell], cards.Find(new(), limits, Traits));
        Assert.Equal([original, spell], cards.Find(new("雨夜"), limits, Traits));
        Assert.Equal([monster], cards.Find(new("龙族"), limits, Traits));
        Assert.Equal([spell], cards.Find(new("00000011"), limits, Traits));
        Assert.Equal([monster, original], cards.Find(new(Sort: "atk", Type: "monster"), limits, Traits));
        var limited = new CatalogFilter(Limit: 1);
        var matches = cards.Find(limited, limits, Traits);
        Assert.Equal([monster], matches);
        Assert.Same(matches, cards.Find(limited, limits, Traits));
        Assert.Empty(cards.Find(limited, new Dictionary<int, int>(), Traits));
    }

    [Fact]
    public void DefenseExcludesLinkMonstersAndScaleAcceptsEitherSide()
    {
        var pendulum = new CardData { Id = 1, Type = 0x1000021, LeftScale = 1, RightScale = 8 };
        var link = new CardData { Id = 2, Type = 0x4000021, Def = 0 };
        var trap = new CardData { Id = 3, Type = 4 };
        var cards = new LocalCardSearch([pendulum, link, trap]);
        var limits = new Dictionary<int, int>();
        static string Traits(CardData _) => "";
        Assert.Equal([pendulum], cards.Find(new(Defense: new(0, 0)), limits, Traits));
        Assert.Equal([pendulum], cards.Find(new(Scale: new(8, 8)), limits, Traits));
        Assert.Empty(cards.Find(new(Type: "link", Scale: new(0)), limits, Traits));
        Assert.Equal([link], cards.Find(new(Type: "link"), limits, Traits));
    }
}
