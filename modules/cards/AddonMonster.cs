using EraScript.Ast;
using EraScript.Config;

namespace EgoPro.Cards;

/// <summary>住民包只可注册使用内建三人联动模板的主卡怪兽。</summary>
internal static class AddonMonster
{
    private const string Root = "data/cards/mods/";

    public static void ValidateSource(string path, ConfigDecl decl)
    {
        if (!path.StartsWith(Root, StringComparison.Ordinal)) return;
        foreach (var entry in decl.Entries)
        {
            if (entry.Key is not ("limit" or "id" or "ot" or "type" or "setcode" or "level" or "attribute" or "race"
                or "atk" or "def" or "also_code" or "first" or "second")) continue;
            if (!EraConfigAstReader.TryReadLong(entry.Value, out long value) || value is < 0 or > int.MaxValue)
                throw new InvalidDataException($"{path} · {entry.Key} 超出范围");
        }
    }

    public static void Bind(string path, CardData card)
    {
        if (!path.StartsWith(Root, StringComparison.Ordinal))
        {
            if (card.Ability != "" || card.AlsoCode != 0 || card.First != 0 || card.Second != 0)
                throw new InvalidDataException($"{path} 联动参数只适用于扩展卡片");
            return;
        }
        if (path[Root.Length..].Split('/') is not [var addon, _] || addon.Length == 0
            || addon.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-')
            || card.Ability is not ("convergence" or "resonance" or "breakthrough")
            || card.Limit is < 1 or > 3 || card.Id is < 90000001 or > 99999999 || card.Type != 0x21 || card.Effects.Count != 3
            || card.AlsoCode is < 1 or > 89999999 || card.Setcode is < 1 or > ushort.MaxValue
            || card.Level is < 1 or > 12 || card.Attribute is not (1 or 2 or 4 or 8 or 16 or 32 or 64)
            || card.Race <= 0 || card.Atk > 9999 || card.Def > 9999)
            throw new InvalidDataException($"{path} 需使用有效的三效果联动怪兽模板、附加卡名和系列字段");
        card.AddonId = addon;
    }

    public static void CheckPartners(CardData card, IReadOnlyDictionary<int, CardData> cards)
    {
        if (card.First == card.Second || card.First == card.Id || card.Second == card.Id
            || !Partner(card.First) || !Partner(card.Second))
            throw new InvalidDataException($"{card.Id} 需要两位同包、同系列和同附加卡名的不同搭档");
        bool Partner(int id) => cards.TryGetValue(id, out var other) && other.AddonId == card.AddonId
            && other.Setcode == card.Setcode && other.AlsoCode == card.AlsoCode;
    }
}
