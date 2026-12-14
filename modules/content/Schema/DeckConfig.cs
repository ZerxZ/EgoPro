using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("deck")]
public sealed partial class DeckConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string ShortTag { get; set; } = "";
    public string Desc { get; set; } = "";
    public string Accent { get; set; } = "";
    public int Cover { get; set; }
    [EraConfigField(IsArray = true)] public List<int> Main { get; set; } = [];
    [EraConfigField(IsArray = true)] public List<int> Extra { get; set; } = [];

    internal Deck ToDeck(string[] rivalDeckIds) =>
        new(Key, Title, ShortTag, Desc, Accent, Cover, [.. Main], [.. Extra], rivalDeckIds);

    // 上游生成器注册整数数组的语法，卡号顺序和同名复数须从已编译的数组字面量逐项读取。
    public static DeckConfig Read(string path, ConfigDecl cfg)
    {
        var deck = FromConfigDecl(cfg, null);
        deck.Main = ReadCards("main");
        deck.Extra = ReadCards("extra");
        return deck;

        List<int> ReadCards(string key)
        {
            var fields = cfg.Entries.Where(entry => entry.Key == key).ToArray();
            if (fields.Length == 0 && key == "extra") return [];
            if (fields.Length != 1 || fields[0].Value is not ArrayLiteralExpr array)
                throw new InvalidDataException($"{path} 请提供一份 set_{key} 卡号数组");
            var cards = new List<int>(array.Elements.Count);
            foreach (var item in array.Elements)
            {
                if (item.IsSpread || !EraConfigAstReader.TryReadLong(item.Expression, out long code)
                    || code is <= 0 or > int.MaxValue)
                    throw new InvalidDataException($"{path} {key} 的卡号须为有效正整数");
                cards.Add((int)code);
            }
            return cards;
        }
    }
}
