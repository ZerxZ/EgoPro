using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

/// <summary>直接编译游戏所用的原件。每例在测试输出目录内拥有独立档案。</summary>
public abstract class StarCityCase : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"journey-{Guid.NewGuid():N}");
    private static readonly Lazy<StarCity> Content = new(StarCity.Load);
    protected static StoryPack LivePack => Content.Value.Pack;
    // 交易、排班和失败路径以 600 DP 为固定预算。正式签约档位由 EstateTests 直接读取星辉城配置。
    protected static StoryPack Pack { get; } = LivePack with { StartingDp = 600, BusinessDp = 0, VentureDp = 0 };
    protected static CardBook Cards => Content.Value.Cards;
    protected static IReadOnlyDictionary<string, string> Files => Content.Value.Files;

    private sealed record StarCity(StoryPack Pack, CardBook Cards, IReadOnlyDictionary<string, string> Files)
    {
        public static StarCity Load()
        {
            string root = Path.Combine(AppContext.BaseDirectory, "starcity");
            var files = new[] { "data", "scripts" }
                .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
                .Where(file => Path.GetExtension(file) is ".erc" or ".ers" or ".erk")
                .ToDictionary(file => Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText,
                    StringComparer.Ordinal);
            var pack = PackReader.Load(files);
            return new StarCity(pack, new CardBook(files, pack.Decks), files);
        }
    }

    protected EgoPro.Lobby.FrontDesk NewLobby() => new(NewGame(), _root);
    protected string ProfileRoot => _root;

    protected Prologue NewGame() => new(Pack, Cards, _root);

    protected Prologue StartDay(StoryPack? content = null)
    {
        var game = new Prologue(content ?? Pack, Cards, _root);
        Do(game, "new");
        Do(game, "register", "决斗者", "genderless");
        Do(game, "skip");
        Do(game, "choose", Pack.Decks[0].Id);
        Do(game, "skip");
        Assert.Equal(Page.City, game.Screen);
        return game;
    }

    protected static void FollowLead(Prologue game, string id)
    {
        if (id == "shiori") Do(game, "district_wait");
        Do(game, "district_move", id == "hayate" ? "street" : "shop");
        Do(game, "visit", id);
        while (game.Screen == Page.Dialogue) Do(game, "advance");
        Do(game, "rest");
        Do(game, "confirm");
    }

    protected static void Do(Prologue game, string action, string value = "", string gender = "")
    {
        long revision = game.Revision;
        game.Act(revision, action, value, gender);
        Assert.Equal(revision + 1, game.Revision);
    }

    protected static void Reject(Prologue game, string key, string action,
        string value = "", string gender = "", long? revision = null)
    {
        long before = game.Revision;
        var page = game.Screen;
        var error = Assert.Throws<CampaignException>(() => game.Act(revision ?? before, action, value, gender));
        Assert.Equal($"error.{key}", error.Key);
        Assert.Equal(before, game.Revision);
        Assert.Equal(page, game.Screen);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        GC.SuppressFinalize(this);
    }
}
