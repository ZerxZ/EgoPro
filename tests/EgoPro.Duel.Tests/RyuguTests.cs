using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Duel.Cards;
using YGOProSharp.NativeApi;
using YGOProSharp.Abstractions.Ocg.Enums;
using Xunit;

namespace EgoPro.Duel.Tests;

public sealed partial class NativeArenaTests
{
    [Fact]
    public void RyuguUsesOriginalNamesAndBlueEyesInNativeFusionChecks()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "starcity");
        var mod = Path.Combine(AppContext.BaseDirectory, "ryugu_sisters");
        var files = ReadFiles(root);
        ContentAddons.Include(files, "ryugu_sisters", File.ReadAllText(Path.Combine(mod, "mod.ers")), ReadFiles(mod));
        var deck = DeckReader.Read(files).Single(d => d.Id == "ryugu_oath");
        var book = new CardBook(files, [deck]);
        foreach (var id in new[] { 90001001, 90001002, 90001003 })
        {
            Assert.Single(deck.Main, c => c == id);
            Assert.Equal(3, book[id].Effects.Count);
            var duplicate = deck with { Main = [.. deck.Main.Take(39), id] };
            Assert.Contains("最多投入 1 张", Assert.Throws<InvalidDataException>(() =>
                new CardBook(files, [duplicate])).Message);
        }
        // initial_effect 早于控制者和区域分配。用第四张检查前三张已入区的卡。
        files["scripts/cards/c90000325.lua"] = """
            function c90000325.initial_effect(c)
                local function white(tc)
                    return tc:IsCode(tc:GetOriginalCode()) and tc:IsCode(89631139)
                        and tc:IsFusionCode(89631139) and tc:IsSetCard(0xdd)
                end
                for _,zone in ipairs({1,2,16}) do
                    local count=Duel.GetMatchingGroupCount(white,0,zone,0,nil)
                    if count~=3 then error("Blue-Eyes count "..count.." in zone "..zone) end
                end
            end
            """;
        var catalog = new ArenaCatalog(files, [deck]);
        using var runtime = new NativeOcgRuntime();
        catalog.Initialize(runtime, AppContext.BaseDirectory);
        using var session = runtime.DuelFactory.Create(42U);
        var errors = new List<string>();
        session.SetErrorHandler(errors.Add);
        session.InitPlayers(8000, 5, 1);
        foreach (var zone in new[] { CardLocation.Deck, CardLocation.Hand, CardLocation.Grave })
            foreach (var id in book.AddonCards) session.AddCard(id, 0, zone);
        session.AddCard(90000325, 0, CardLocation.Deck);
        Assert.Empty(errors);
        Assert.Equal(4, session.QueryFieldCount(0, CardLocation.Deck));

        static Dictionary<string, string> ReadFiles(string folder) =>
            Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f) is ".erc" or ".lua")
                .ToDictionary(f => Path.GetRelativePath(folder,f).Replace('\\','/'), File.ReadAllText);
    }
}
