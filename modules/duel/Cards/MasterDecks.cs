using System.Text.Json;
using EgoPro.Cards;

namespace EgoPro.Duel;

/// <summary>仅支持 YgoMaster 的公共结构预组。内部编号可能对应多张异画，只从已加载卡表还原。</summary>
internal sealed class MasterDecks
{
    private readonly Dictionary<int, CardData> _mapped = [];
    private readonly HashSet<int> _ambiguous = [];

    internal MasterDecks(string map, IReadOnlyList<CardData> cards, CancellationToken token)
    {
        var available = cards.ToDictionary(c => c.Id);
        var seen = new Dictionary<int, int>();
        using var reader = new StringReader(map);
        int count = 0;
        while (reader.ReadLine() is { } line)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.Length > 64) throw new InvalidDataException();
            var pair = line.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
            if (++count > 100_000 || pair.Length != 2 || !LocalClientFiles.Number(pair[0], out int code) ||
                !LocalClientFiles.Number(pair[1], out int master)) throw new InvalidDataException();
            if (!seen.TryAdd(code, master) && seen[code] != master) throw new InvalidDataException();
            if (!available.TryGetValue(code, out var card)) continue;
            if (!_mapped.TryGetValue(master, out var previous)) _mapped.Add(master, card);
            else if (Original(card) != Original(previous)) _ambiguous.Add(master);
            else if (card.AlsoCode == 0 || (previous.AlsoCode != 0 && code < previous.Id)) _mapped[master] = card;
        }
        if (count == 0) throw new InvalidDataException();
    }

    private static int Original(CardData card) => card.AlsoCode > 0 ? card.AlsoCode : card.Id;

    internal LocalDeckEntry Read(int product, string text)
    {
        using var json = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false });
        var root = json.RootElement;
        if (Id(Field(root, "structure_id")) != product) throw new InvalidDataException();
        var contents = Field(root, "contents");
        int missing = 0;
        bool ambiguous = false;
        string? name = null;
        if (root.TryGetProperty("focus", out var focus))
        {
            foreach (var item in Ids(focus, 15).EnumerateArray())
            {
                int id = Id(item);
                if (!_ambiguous.Contains(id) && _mapped.TryGetValue(id, out var card))
                {
                    name = card.Name;
                    break;
                }
            }
        }

        int[] Zone(string zone, int limit)
        {
            var ids = Ids(Field(contents, zone), limit);
            var codes = new int[ids.GetArrayLength()];
            int index = 0;
            foreach (var item in ids.EnumerateArray())
            {
                int id = Id(item);
                if (_ambiguous.Contains(id)) { ambiguous = true; missing++; }
                else if (_mapped.TryGetValue(id, out var card))
                {
                    codes[index] = card.Id;
                    name ??= card.Name;
                }
                else missing++;
                index++;
            }
            return codes;
        }

        var recipe = new LocalRecipe(Zone("m", 60), Zone("e", 15), Zone("s", 15));
        if (recipe.Main.Length == 0) throw new InvalidDataException();
        string title = string.IsNullOrEmpty(name) ? $"{product}" : $"{product} · {name}";
        return recipe.Entry(title, "master", missing, ambiguous);
    }

    private static JsonElement Field(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var field)
            ? field : throw new InvalidDataException();

    private static int Id(JsonElement item) =>
        item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out int id) && id > 0
            ? id : throw new InvalidDataException();

    private static JsonElement Ids(JsonElement zone, int limit)
    {
        var ids = Field(zone, "ids");
        return ids.ValueKind == JsonValueKind.Array && ids.GetArrayLength() <= limit
            ? ids : throw new InvalidDataException();
    }
}
