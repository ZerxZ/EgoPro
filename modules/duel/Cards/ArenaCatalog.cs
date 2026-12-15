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
    private readonly IScriptProvider _scripts;
    private readonly HashSet<int> _verify;

    // 观战只接收本次确认的单一来源。同号卡、衍生物和运行时脚本查找都不会回退到本体。
    public ArenaCatalog(LocalDuelSource local, IEnumerable<Deck> decks)
    {
        CheckSource(decks, local);
        Book = CardBook.FromLocal(local.Cards, decks);
        _verify = [.. local.Selected];
        _scripts = local.Scripts;
        var cards = local.Cards.Select(card => LocalCard(local, card)).ToArray();
        Cards = new InMemoryCardRepository(cards);
        Named = new InMemoryNamedCardRepository(cards);
    }

    public ArenaCatalog(IReadOnlyDictionary<string, string> files, IEnumerable<Deck> decks, LocalDuelSource? local = null)
    {
        Book = new CardBook(files, local == null ? decks : []);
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
        _verify = cards.Select(c => c.Id).ToHashSet();
        var builtIn = ScriptLibrary.Bind(_verify, files, Book);
        _scripts = builtIn;
        if (local != null)
        {
            CheckSource(decks, local, Book);
            foreach (var card in local.Cards)
            {
                if (Book.Contains(card.Id)) continue;
                cards.Add(LocalCard(local, card));
            }
            Book = Book.WithLocalCards(local.Cards, decks);
            _verify.UnionWith(local.Selected);
            _scripts = new CompositeScriptProvider(builtIn, local.Scripts);
        }
        Cards = new InMemoryCardRepository(cards);
        Named = new InMemoryNamedCardRepository(cards);
    }

    private static void CheckSource(IEnumerable<Deck> decks, LocalDuelSource local, CardBook? builtIn = null)
    {
        if (decks.SelectMany(d => d.Main.Concat(d.Extra)).Any(id => builtIn?.Contains(id) != true && !local.Selected.Contains(id)))
            throw new InvalidDataException("卡组与确认的本地来源不符");
    }

    private static NamedCard LocalCard(LocalDuelSource local, CardData card) =>
        new(card.Id, card.Ot, card.AlsoCode, card.Setcode, card.Type, card.Level,
            card.LeftScale, card.RightScale, card.Race, card.Attribute, card.Atk, card.Def,
            card.LinkMarkers, card.Name, card.Effects.FirstOrDefault() ?? "", local.EffectStrings(card.Id));

    // 卡片与脚本由本局内存提供者读取。原生侧不需要安装目录或可写的工作目录。
    public void Initialize(NativeOcgRuntime runtime) =>
        runtime.Initialize(new OcgRuntimeOptions("", "", "",
            new RepositoryCardDataProvider(Cards), _scripts));

    public void VerifyScripts(IDuelFactory factory)
    {
        // 独立检查局只加载内置卡和本次实际投入的卡片，开局和胜负必须来自下面实际运行的房间。
        using var validation = factory.Create(42U);
        var errors = new List<string>();
        validation.SetErrorHandler(errors.Add);
        validation.InitPlayers(8000, 5, 1);
        int extra = 0;
        foreach (var card in Named.GetAllCards())
        {
            if (!_verify.Contains(card.Id)) continue;
            bool isExtra = card.IsExtraCard();
            if (isExtra) extra++;
            validation.AddCard(card.Id, 0, isExtra ? CardLocation.Extra : CardLocation.Deck);
        }
        if (errors.Count != 0) throw new InvalidDataException($"OCGCore 注册卡片失败，首条错误为 {errors[0]}");
        if (validation.QueryFieldCount(0, CardLocation.Extra) != extra ||
            validation.QueryFieldCount(0, CardLocation.Deck) != _verify.Count - extra)
            throw new InvalidDataException("OCGCore 注册卡片数量与目录不符");
    }
}
