using EgoPro.Domain;

namespace EgoPro.Content;

/// <summary>独立对局与剧情加载复用预组校验，独立对局无需剧情、宿敌和发牌规则。</summary>
public static class DeckReader
{
    internal static bool IsFree(string path) => path.StartsWith("data/free_decks/", StringComparison.Ordinal);
    internal static bool IsRecipe(string path) =>
        path.EndsWith(".erc", StringComparison.Ordinal) &&
        (path.StartsWith("data/decks/", StringComparison.Ordinal) || IsFree(path));

    public static Deck[] Read(IReadOnlyDictionary<string, string> files)
    {
        var config = new PackCatalog();
        foreach (var path in files.Keys.Where(IsRecipe).Order(StringComparer.Ordinal))
            config.Read(path, files[path]);
        return [.. config.Decks.Select(d => d.ToDeck([])), .. config.FreeDecks];
    }
}
