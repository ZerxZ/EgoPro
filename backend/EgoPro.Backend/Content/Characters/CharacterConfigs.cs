using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("chara", BuiltIn = true, Description = "声明角色或卡灵档案配置块（严格遵循四性别规范）。")]
public sealed partial class EgoCharaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["call_name"])]
    public string ShortName { get; set; } = "";

    public string Monogram { get; set; } = "";
    public string Title { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Gender { get; set; } = "genderless";

    public string Avatar { get; set; } = "";

    [EraConfigField(Aliases = ["color"])]
    public string Accent { get; set; } = "#38E1FF";

    public string Deck { get; set; } = "";
    public string DeckName { get; set; } = "";
    public string HomeCity { get; set; } = "";
    public string HomeDistrict { get; set; } = "";
    public string HomeRoom { get; set; } = "";
    public int Favor { get; set; } = 20;
    public int Mood { get; set; } = 78;
    public bool IsSpirit { get; set; }
    public int CardCode { get; set; }
    public int SignatureCard { get; set; }
    public string UnlockHint { get; set; } = "";
    public string Personality { get; set; } = "";

    [EraConfigField(Aliases = ["desc", "description"])]
    public string Bio { get; set; } = "";

    [EraConfigField(IsArray = true, Symbolic = true, RecurseSymbolicObject = true, AllowRemoveVerb = true)]
    [EraConfigMapVerb("set_talent", KeyParam = "key", ValueParam = "value", OptionalBoolDefault = true, SymbolicValue = true)]
    public Dictionary<string, object?> Talents { get; set; } = new(StringComparer.Ordinal);

    public string Outfit { get; set; } = "";
    public string Kojo { get; set; } = "";
    public string SpawnRoom { get; set; } = "";
    public int SpawnOrder { get; set; }
    public string Archetype { get; set; } = "";
    public int DuelDrive { get; set; } = 48;
    public int ShopCuriosity { get; set; } = 40;
    public string StartThought { get; set; } = "";
    public bool InitiallyUnlocked { get; set; }
    public bool InitiallyFavorite { get; set; }
    public int OpeningRank { get; set; }
    public bool ScriptOnly { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCharaDef? ToDef()
    {
        string id = ResolvedId.Trim();
        if (string.IsNullOrEmpty(id) || EraCharaDef.IsReservedId(id)) return null;
        string name = string.IsNullOrWhiteSpace(Name) ? id : Name;
        string shortName = string.IsNullOrWhiteSpace(ShortName) ? name : ShortName;
        string mono = !string.IsNullOrWhiteSpace(Monogram) ? Monogram : (shortName.Length > 0 ? shortName[..1] : "?");
        EraGender gender = EraGenderRules.Parse(Gender, EraGender.Genderless);

        var talentList = new List<string>(Talents.Count);
        foreach (var (tk, tv) in Talents)
        {
            if (tv is false) continue;
            talentList.Add(tk);
        }

        return new EraCharaDef(
            Id: id,
            Name: name,
            ShortName: shortName,
            Monogram: mono,
            Title: Title,
            Gender: gender,
            AvatarKey: string.IsNullOrWhiteSpace(Avatar) ? id : Avatar,
            AccentHex: Accent,
            PreferredDeckId: Deck,
            PreferredDeckName: DeckName,
            HomeCityId: HomeCity,
            HomeDistrictId: HomeDistrict,
            HomeRoomId: HomeRoom,
            StartFavor: Math.Clamp(Favor, 0, 100),
            StartMood: Math.Clamp(Mood, 0, 100),
            IsCardSpirit: IsSpirit,
            LinkedCardCode: CardCode,
            UnlockHint: UnlockHint,
            Personality: Personality,
            Bio: Bio,
            Talents: talentList,
            OutfitLabel: Outfit,
            KojoScript: Kojo,
            SourceFile: SourceFile)
        {
            SpawnRoom = SpawnRoom,
            SignatureCard = Math.Max(0, SignatureCard),
            SpawnOrder = SpawnOrder,
            Archetype = Archetype,
            DuelDrive = Math.Clamp(DuelDrive, 0, 100),
            ShopCuriosity = Math.Clamp(ShopCuriosity, 0, 100),
            StartThought = StartThought,
            InitiallyUnlocked = InitiallyUnlocked,
            InitiallyFavorite = InitiallyFavorite,
            OpeningRank = Math.Max(0, OpeningRank),
            ScriptOnly = ScriptOnly,
        };
    }
}
