using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;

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

    public static DeckConfig Read(string path, ConfigDecl cfg)
    {
        var deck = FromConfigDecl(cfg, null);
        deck.Main = CardCodes.Read(path, cfg, "main");
        deck.Extra = CardCodes.Read(path, cfg, "extra", optional: true);
        return deck;
    }
}
