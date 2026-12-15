using EgoPro.Cards;
using Deck = EgoPro.Domain.Deck;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.NativeApi;

namespace EgoPro.Duel.Cards;

internal sealed class ArenaCatalog
{
    public CardBook Book { get; }
    public InMemoryCardRepository Cards { get; }
    public InMemoryNamedCardRepository Named { get; }
    private readonly InMemoryScriptProvider _scripts;

    public ArenaCatalog(IReadOnlyDictionary<string, string> files, IEnumerable<Deck> decks)
    {
        Book = new CardBook(files, decks);
        var cards = new List<NamedCard>(Book.Count);
        foreach (var path in files.Keys.Where(p => p.StartsWith("data/cards/", StringComparison.Ordinal)
                                                   && p.EndsWith(".erc", StringComparison.Ordinal)))
        {
            int id = int.Parse(Path.GetFileNameWithoutExtension(path), System.Globalization.CultureInfo.InvariantCulture);
            CardData card = Book[id];
            cards.Add(new NamedCard(id, card.Ot, 0, card.Setcode, card.Type, card.Level,
                card.LeftScale, card.RightScale, card.Race, card.Attribute, card.Atk, card.Def,
                card.LinkMarkers, card.Name, card.Desc));
        }
        Cards = new InMemoryCardRepository(cards);
        Named = new InMemoryNamedCardRepository(cards);
        _scripts = ScriptLibrary.Bind(cards.Select(c => c.Id), files, Book);
    }

    public void Initialize(NativeOcgRuntime runtime, string scratch) =>
        runtime.Initialize(new OcgRuntimeOptions(scratch, "scripts", "",
            new RepositoryCardDataProvider(Cards), _scripts));

    public void VerifyScripts(IDuelFactory factory)
    {
        // 独立检查局只负责加载所有卡片，开局和胜负必须来自下面实际运行的房间。
        using var validation = factory.Create(42U);
        var errors = new List<string>();
        validation.SetErrorHandler(errors.Add);
        validation.InitPlayers(8000, 5, 1);
        int extra = 0;
        foreach (var card in Named.GetAllCards())
        {
            bool isExtra = card.IsExtraCard();
            if (isExtra) extra++;
            validation.AddCard(card.Id, 0, isExtra ? CardLocation.Extra : CardLocation.Deck);
        }
        if (errors.Count != 0) throw new InvalidDataException($"OCGCore 注册卡片失败，首条错误为 {errors[0]}");
        if (validation.QueryFieldCount(0, CardLocation.Extra) != extra ||
            validation.QueryFieldCount(0, CardLocation.Deck) != Named.GetAllCards().Count - extra)
            throw new InvalidDataException("OCGCore 注册卡片数量与目录不符");
    }
}
