using System.Collections.Immutable;

namespace EgoPro.Decks;

internal readonly record struct DraftRecipe(ImmutableArray<int> Main, ImmutableArray<int> Extra, ImmutableArray<int> Side)
{
    public ImmutableArray<int> Pickups { get; init; } = [];
    public const int MainLimit = 60;
    public const int ExtraLimit = 15;
    public const int SideLimit = 15;

    public ImmutableArray<int> Cards(string zone) => zone switch
    {
        "main" => Main, "extra" => Extra, "side" => Side, _ => default
    };

    public DraftRecipe Replace(string zone, ImmutableArray<int> cards) => zone switch
    {
        "main" => this with { Main = cards },
        "extra" => this with { Extra = cards },
        "side" => this with { Side = cards },
        _ => throw new ArgumentOutOfRangeException(nameof(zone))
    };

    public bool SameAs(DraftRecipe other) => Main.AsSpan().SequenceEqual(other.Main.AsSpan())
        && Extra.AsSpan().SequenceEqual(other.Extra.AsSpan()) && Side.AsSpan().SequenceEqual(other.Side.AsSpan())
        && Pickups.AsSpan().SequenceEqual(other.Pickups.AsSpan());

    public string? Validate(IReadOnlyDictionary<int, DraftCard> pool)
    {
        if (Main.Length > MainLimit || Extra.Length > ExtraLimit || Side.Length > SideLimit)
            return "error.draft_full";
        if (Pickups.Length > 3 || Pickups.Distinct().Count() != Pickups.Length || Pickups.Any(id => !pool.ContainsKey(id)))
            return "error.draft_card";
        var copies = new Dictionary<int, int>();
        var codes = new Dictionary<int, int>();
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return Check(Main, false) ?? Check(Extra, true) ?? Check(Side, null);

        string? Check(ImmutableArray<int> zone, bool? extra)
        {
            foreach (int id in zone)
            {
                if (id <= 0 || !pool.TryGetValue(id, out var card)) return "error.draft_card";
                if (extra.HasValue && card.Extra != extra.Value) return "error.draft_zone";
                // 与 CardBook 一致。龙宫三人各限一张，同时共享附加卡名的三张上限。
                if (Count(copies, id) > card.Limit || Count(codes, id) > 3 ||
                    card.AlsoCode > 0 && Count(codes, card.AlsoCode) > 3 ||
                    Count(names, card.Name.Trim().Normalize()) > 3)
                    return "error.draft_limit";
            }
            return null;
        }
    }

    private static int Count<T>(Dictionary<T, int> counts, T key) where T : notnull =>
        counts[key] = counts.GetValueOrDefault(key) + 1;
}
