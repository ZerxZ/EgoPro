using EgoPro.Cards;
using EgoPro.Domain;

namespace EgoPro.Duel;

/// <summary>仅在选择 YGOPro2 观战时读取。选牌不加载脚本，各场开始时用同一安装重新核对卡库。</summary>
public sealed class YgoPro2Decks
{
    private readonly Dictionary<string, Deck> _recipes = new(StringComparer.Ordinal);
    private readonly CardBook _book;
    public string Root { get; }
    public LocalCardCollection Catalog { get; }
    public IReadOnlyCollection<Deck> Decks => _recipes.Values;
    public int Skipped { get; private set; }

    private YgoPro2Decks(LocalClientFiles files, CancellationToken token)
    {
        Root = files.Root;
        Catalog = LocalCardCollection.Load([("ygopro2", Root)], token);
        if (Catalog.Cards.Count == 0) throw new InvalidDataException("YGOPro2 卡库不可用");
        _book = CardBook.FromLocal(Catalog.Cards, []);
        string batch = Guid.NewGuid().ToString("N");
        var labels = WindBotDecks.Labels(files.Client, Root, files.Locale);
        ReadFolder(false);
        ReadFolder(true);

        void ReadFolder(bool bot)
        {
            token.ThrowIfCancellationRequested();
            IEnumerable<string> paths;
            try
            {
                string folder = bot ? LocalClientFiles.Subfolder(Root, "WindBot", "Decks")
                    : LocalClientFiles.Subfolder(Root, "deck");
                paths = LocalDeckLibrary.Files(folder, ".ydk");
            }
            catch (Exception ex) when (LocalClientFiles.Unreadable(ex)) { return; }
            foreach (string path in paths)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var recipe = WindBotDecks.Read(LocalDeckLibrary.ReadText(path, 64 << 10));
                    var stem = Path.GetFileNameWithoutExtension(path);
                    if (stem.Length == 0 || stem.Any(char.IsControl) ||
                        !Deck.ValidDuelSize(recipe.Main, recipe.Extra) || !Deck.ValidCopies(recipe.Main, recipe.Extra))
                    {
                        Skipped++;
                        continue;
                    }
                    // 单局无换副。仅保留实际入场的主卡和额外，原始分区及副本数不变。
                    var deck = new Deck($"ygopro2:{batch}:{_recipes.Count}",
                        bot ? WindBotDecks.Title(labels, stem) : stem, bot ? stem : "", "",
                        "69a5d3", recipe.Pickups.FirstOrDefault(recipe.Main[0]), recipe.Main, recipe.Extra, []);
                    _book.ValidateDeck(deck);
                    _recipes.Add(deck.Id, deck);
                }
                catch (Exception ex) when (LocalClientFiles.Unreadable(ex)) { Skipped++; }
            }
        }
    }

    public static YgoPro2Decks Load(string directory, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return new YgoPro2Decks(LocalClientFiles.Resolve("ygopro2", directory), token);
    }

    public CardData? Card(int id) => _book.Contains(id) ? _book[id] : null;

    public LocalDuelSource Prepare(IEnumerable<string> selected, CancellationToken token)
    {
        var ids = selected.Select(id => _recipes[id]).SelectMany(deck => deck.Main.Concat(deck.Extra)).Distinct();
        return LocalDuelSource.Load("ygopro2", Root, Catalog.Cards, ids, token);
    }
}
