namespace EgoPro.Domain;

public sealed record Deck(
    string Id,
    string Name,
    string Tag,
    string Description,
    string Accent,
    int Cover,
    int[] Main,
    int[] Extra,
    string[] RivalDeckIds)
{
    public static bool ValidSize(IReadOnlyCollection<int>? main, IReadOnlyCollection<int>? extra) =>
        main is { Count: 40 } && extra is { Count: <= 15 };

    // 开局配方仍固定 40 张。自由组卡按原生单局的范围校验。
    public static bool ValidDuelSize(IReadOnlyCollection<int>? main, IReadOnlyCollection<int>? extra) =>
        main is { Count: >= 40 and <= 60 } && extra is { Count: <= 15 };

    public static bool ValidCopies(IEnumerable<int> main, IEnumerable<int> extra) =>
        !main.Intersect(extra).Any() &&
        main.Concat(extra).CountBy(id => id).All(pair => pair.Key > 0 && pair.Value <= 3);
}
