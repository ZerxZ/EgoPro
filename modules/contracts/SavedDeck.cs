namespace EgoPro.Domain;

/// <summary>存档中的实际牌序。名称、立绘与可翻译的卡文由当前故事包提供。</summary>
public sealed record SavedDeck(string Id, int[] Main, int[] Extra)
{
    public bool Matches(SavedDeck? saved) => saved?.Id == Id &&
        saved.Main is not null && saved.Extra is not null &&
        saved.Main.SequenceEqual(Main) && saved.Extra.SequenceEqual(Extra);
}
