using EgoPro.Domain;
using Xunit;

namespace EgoPro.World.Tests;

public abstract class WorldCase : IDisposable
{
    protected readonly string Root = Path.Combine(AppContext.BaseDirectory, $"world-{Guid.NewGuid():N}");

    protected Campaign NewCampaign(StoryPack? pack = null) => new(pack ?? MakePack(), Root);
    protected string SavePath(Guid id) => Path.Combine(Root, $"{id:N}.json");

    protected static StoryPack MakePack()
    {
        static Deck Deck(string id, int first, string a, string b) =>
            new(id, id, "", "", "", first + 100, Enumerable.Range(first, 40).ToArray(),
                [first + 100, first + 100, first + 101, first + 101], [a, b]);
        return new StoryPack(
            "port", 10,
            [Deck("red", 90000001, "green", "blue"), Deck("green", 90001001, "blue", "red"),
                Deck("blue", 90002001, "red", "green")],
            [new Rival("one", "甲", ""), new Rival("two", "乙", "")],
            [new Activity("work", "", "", "cash", 5), new Activity("play", "", "", "ticket", -12),
                new Activity("rest", "", "", "sunset", 0)],
            new Dictionary<string, string>(), new Dictionary<string, StoryLine[]>());
    }

    protected static void Reject(string key, Action action) =>
        Assert.Equal("error." + key, Assert.Throws<CampaignException>(action).Key);

    public void Dispose()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        GC.SuppressFinalize(this);
    }
}
