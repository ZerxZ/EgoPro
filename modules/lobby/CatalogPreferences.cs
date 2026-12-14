using EgoPro.Cards;
using EgoPro.Profiles;

namespace EgoPro.Lobby;

public sealed class CatalogPreferences
{
    private readonly RecipeFiles _files;
    private readonly CardBook _cards;
    private int[] _favorites;
    private string[] _searches;
    public int[] Favorites => [.. _favorites.Where(_cards.Contains)];
    public string[] Searches => [.. _searches];

    internal CatalogPreferences(RecipeFiles files, CardBook cards)
    {
        _files = files;
        _cards = cards;
        var lines = files.ReadPreferences();
        _favorites = lines.FirstOrDefault()?.Split(',').Select(s => int.TryParse(s, out int id) ? id : 0)
            .Where(id => id > 0).Distinct().ToArray() ?? [];
        _searches = [.. lines.Skip(1).Where(ValidQuery).Distinct(StringComparer.OrdinalIgnoreCase).Take(20)];
    }

    public string? Edit(string action, int code, string text)
    {
        int[] favorites = _favorites;
        string[] queries = _searches;
        if (action == "favorite")
        {
            if (!_cards.Contains(code)) return "error.draft_card";
            favorites = favorites.Contains(code) ? [.. favorites.Where(id => id != code)] : [code, .. favorites];
        }
        else if (action == "search")
        {
            var query = text.Trim();
            if (query.Length > 0 && !ValidQuery(query)) return "error.search_length";
            queries = query.Length == 0 ? [] : [.. queries.Prepend(query).Distinct(StringComparer.OrdinalIgnoreCase).Take(20)];
        }
        else return "error.draft_action";
        _files.SavePreferences([string.Join(',', favorites), .. queries]);
        _favorites = favorites;
        _searches = queries;
        return null;
    }

    private static bool ValidQuery(string text) => text.Length is > 0 and <= 100 && !text.Any(char.IsControl);
}
