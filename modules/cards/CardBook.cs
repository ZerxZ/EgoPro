using EgoPro.Domain;
using EraScript;
using EraScript.Ast;

namespace EgoPro.Cards;

public sealed class CardBook
{
    private readonly Dictionary<int, CardData> _cards = [];
    private readonly Dictionary<int, ResidentKeepsake> _fullArt = [];
    public ResidentKeepsake? FullArt(int id) => _fullArt.GetValueOrDefault(id);
    public int Count => _cards.Count;
    public IEnumerable<CardData> All => _cards.Values;
    public IEnumerable<int> AddonCards => _cards.Values.Where(c => c.AddonId != null).Select(c => c.Id);
    public bool Contains(int id) => _cards.ContainsKey(id);
    public CardData this[int id] => _cards[id];

    public CardBook(IReadOnlyDictionary<string,string> files, IEnumerable<Deck> decks, IEnumerable<Resident>? residents = null)
    {
        var printCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var compiler = new EraCompiler();
        CardData.RegisterToCatalog(compiler.Catalog);
        foreach (var (path, code) in files.Where(p => p.Key.StartsWith("data/cards/", StringComparison.Ordinal)
                                                   && p.Key.EndsWith(".erc", StringComparison.Ordinal)))
        {
            var result = compiler.Compile(code, path, strictFileSeparation: true);
            if (!result.Success)
                throw new InvalidDataException($"{path} {string.Join(" ", result.Diagnostics.Select(d => d.Message))}");
            if (result.Ast!.Declarations is not [ConfigDecl { Kind: "card" } decl]
                || decl.Entries.Select(e => e.Key).Distinct(StringComparer.Ordinal).Count() != decl.Entries.Count)
                throw new InvalidDataException($"{path} 需要唯一的 card 声明且字段不能重复");
            AddonMonster.ValidateSource(path, decl);
            var card = CardData.FromConfigDecl(decl, null);
            if (string.IsNullOrWhiteSpace(card.Print) || card.Print.Length > 20 ||
                card.Print.Any(char.IsWhiteSpace) || !printCodes.Add(card.Print))
                throw new InvalidDataException($"{path} · invalid or duplicate set_print");
            if (string.IsNullOrWhiteSpace(card.Credit) || card.Credit.Any(char.IsControl))
                throw new InvalidDataException($"{path} · invalid set_credit");
            CardRules.Read(card, decl, path);
            AddonMonster.Bind(path, card);
            if (card.Key != $"c{card.Id}" || Path.GetFileNameWithoutExtension(path) != card.Id.ToString()
                || string.IsNullOrWhiteSpace(card.Name) || card.Gender is not ("male" or "female" or "genderless" or "futanari")
                || !_cards.TryAdd(card.Id, card)) throw new InvalidDataException(path);
        }
        foreach (var id in AddonCards) AddonMonster.CheckPartners(_cards[id], _cards);
        foreach (var deck in decks) Validate(deck);
        foreach (var r in residents ?? [])
        {
            if (r.Keepsake is not { Monster: > 0 } k) continue;
            if (!_cards.TryGetValue(k.Monster, out var monster) || (monster.Type & 1) == 0)
                throw new InvalidDataException($"{r.Id} 找不到关联怪兽 {k.Monster}");
            if (k.FullPortrait.Length == 0) continue;
            if (monster.AddonId == null || !_fullArt.TryAdd(k.Monster, k))
                throw new InvalidDataException($"{r.Id} 全身立绘只能关联未绑定全身图的扩展怪兽 {k.Monster}");
        }
    }

    public static bool IsExtra(CardData card)
    {
        const int extraMask = 0x40 | 0x2000 | 0x800000 | 0x4000000;
        return (card.Type & extraMask) != 0;
    }

    private void Validate(Deck deck)
    {
        var ids = deck.Main.Concat(deck.Extra).ToArray();
        foreach (var group in ids.Where(_cards.ContainsKey).GroupBy(id => id))
        {
            var card = _cards[group.Key];
            if (group.Count() > card.Limit)
                throw new InvalidDataException($"Invalid recipe: {deck.Id} · {card.Name} 最多投入 {card.Limit} 张");
        }
        if (!ids.Contains(deck.Cover) || ids.Any(id => !_cards.ContainsKey(id))
            || deck.Main.Any(id => IsExtra(_cards[id]))
            || deck.Extra.Any(id => !IsExtra(_cards[id]))
            || ids.SelectMany(id => _cards[id].AlsoCode > 0 ? new[] { id, _cards[id].AlsoCode } : [id])
                .GroupBy(code => code).Any(g => g.Count() > 3)
            || ids.GroupBy(id => _cards[id].Name.Trim().Normalize(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 3))
            throw new InvalidDataException($"Invalid recipe: {deck.Id}");
    }
}
