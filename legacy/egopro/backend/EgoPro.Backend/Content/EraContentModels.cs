using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 一次完整编译加载后的外部 EraScript 内容快照（本体 <c>data/</c> + 按序增量合并的全部已启用 <c>mods/*/data/</c>）。
/// </summary>
public sealed partial class EraGameContentSnapshot
{
    public EraProjectDef? Project { get; init; }
    public IReadOnlyList<EraCityDef> Cities { get; init; } = [];
    public IReadOnlyList<EraDistrictDef> Districts { get; init; } = [];
    public IReadOnlyList<EraRoomDef> Rooms { get; init; } = [];
    public IReadOnlyList<EraCharaDef> Characters { get; init; } = [];
    public IReadOnlyList<EraCardDef> Cards { get; init; } = [];
    public IReadOnlyList<EraStarterDeckDef> StarterDecks { get; init; } = [];
    public IReadOnlyList<EraStoryEventDef> StoryEvents { get; init; } = [];
    public IReadOnlyList<EraCgDef> Cgs { get; init; } = [];
    public IReadOnlyList<EraFieldTileDef> FieldTiles { get; init; } = [];
    public IReadOnlyList<EraFieldReactionDef> FieldReactions { get; init; } = [];
    public IReadOnlyList<EraCommandCategoryDef> CommandCategories { get; init; } = [];
    public IReadOnlyList<EraCommandDef> Commands { get; init; } = [];
    public IReadOnlyList<EraStorytellerDef> Storytellers { get; init; } = [];
    public IReadOnlyList<EraIncidentTemplateDef> IncidentTemplates { get; init; } = [];
    public IReadOnlyList<EraDungeonRelicDef> DungeonRelics { get; init; } = [];
    public IReadOnlyList<EraDungeonMysteryDef> DungeonMysteries { get; init; } = [];
    public IReadOnlyList<EraDungeonEnemyDef> DungeonEnemies { get; init; } = [];
    public IReadOnlyList<EraShopPackDef> ShopPacks { get; init; } = [];
    public IReadOnlyList<EraShopTierDef> ShopTiers { get; init; } = [];
    public IReadOnlyList<EraShopFacilityDef> ShopFacilities { get; init; } = [];
    public IReadOnlyList<EraShopCustomerDef> ShopCustomers { get; init; } = [];
    public IReadOnlyList<EraBiomeAffixDef> BiomeAffixes { get; init; } = [];
    public IReadOnlyList<EraDuelWagerDef> DuelWagers { get; init; } = [];
    public IReadOnlyList<EraCardSpiritDef> CardSpirits { get; init; } = [];
    public IReadOnlyList<EraMaterialComboDef> MaterialCombos { get; init; } = [];
    public IReadOnlyList<EraCosmeticDef> Cosmetics { get; init; } = [];
    public IReadOnlyList<EraSoloGateDef> SoloGates { get; init; } = [];
    public IReadOnlyList<EraSoloNodeDef> SoloNodes { get; init; } = [];
    public IReadOnlyList<EraUiThemeDef> UiThemes { get; init; } = [];
    public IReadOnlyList<EraUiEntryDef> UiEntries { get; init; } = [];
    public IReadOnlyList<EraMissionDef> Missions { get; init; } = [];
    public IReadOnlyList<EraSchemaCategoryDef> SchemaCategories { get; init; } = [];
    public IReadOnlyList<EraTalentSchemaDef> TalentSchemas { get; init; } = [];
    public IReadOnlyList<EraAbilitySchemaDef> AbilitySchemas { get; init; } = [];
    public IReadOnlyList<EraStatSchemaDef> StatSchemas { get; init; } = [];
    public IReadOnlyList<string> LoadedFiles { get; init; } = [];
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    public bool HasWorldContent => Cities.Count > 0 && Districts.Count > 0 && Rooms.Count > 0;
    public bool HasCardContent => Cards.Count > 0;
    public bool HasCharacterContent => Characters.Count > 0;
}
