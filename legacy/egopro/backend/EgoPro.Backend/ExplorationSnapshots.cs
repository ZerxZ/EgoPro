namespace EgoPro.Backend;

/// <summary>Categorized eraOCG2 trait row inside Character Intelligence Dossier.</summary>
public sealed record NpcTraitGroupSnapshot(
    string CategoryLabel,
    string AccentHex,
    IReadOnlyList<string> Tags);

/// <summary>Single ranked capability entry (Rank F~Ex + numeric Lv) in eraOCG2 PRINT_STATE ability matrix.</summary>
public sealed record NpcAbilityRatingSnapshot(
    string Key,
    string Label,
    int Level,
    string RankLetter,
    string RankColorHex);

/// <summary>Affinity-gated deep dossier note / personal story chapter entry.</summary>
public sealed record NpcSecretNoteSnapshot(
    string Title,
    int RequiredFavor,
    bool Unlocked,
    string Text);

/// <summary>
/// Immutable snapshot of a character present in the current room or traveling in the player's companion party.
/// Pure C# 14 record with zero Godot dependencies.
/// </summary>
public sealed record TargetNpcSnapshot(
    string Id,
    string Name,
    string ShortName,
    string Monogram,
    string Title,
    string GenderLabel,
    string AvatarKey,
    string AccentHex,
    string PreferredDeckId,
    string PreferredDeckName,
    string RoomId,
    string RoomName,
    int Favorability,
    float FavorabilityRatio,
    int FavorabilityPercent,
    string FavorRank,
    int Mood,
    string MoodIconKey,
    string StatusText,
    int DuelsFought,
    bool IsSelected,
    bool IsFollowing,
    int CompanionOrder,
    bool IsLeadPartner,
    bool IsCardSpirit = false,
    bool IsUnlocked = true,
    bool IsFavorite = false,
    bool AssignedToShop = false,
    string OutfitTag = "BODY",
    int LinkedCardCode = 0,
    string CityId = "city_starlight",
    string CityName = "星辉主城",
    string DistrictName = "",
    string Personality = "",
    string Bio = "",
    IReadOnlyList<string>? Talents = null,
    string OutfitLabel = "日常常服",
    string KojoScript = "",
    string UnlockHint = "",
    int NumericId = 1001,
    int FavoriteSlot = 0,
    int DuelRating = 3200,
    double HeightCm = 162.0,
    string Origin = "星辉主城",
    int Stamina = 1500,
    int MaxStamina = 1500,
    int Energy = 1200,
    int MaxEnergy = 1200,
    string SpeechStyleKey = "元气轻盈",
    string CustomDialogColorHex = "",
    int StoryStageCompleted = 1,
    int StoryStageTotal = 4,
    IReadOnlyList<string>? OutfitTags = null,
    IReadOnlyList<NpcTraitGroupSnapshot>? TraitGroups = null,
    IReadOnlyList<NpcAbilityRatingSnapshot>? Abilities = null,
    IReadOnlyList<NpcAbilityRatingSnapshot>? Specialties = null,
    IReadOnlyList<NpcSecretNoteSnapshot>? SecretNotes = null,
    string DistrictId = "");

/// <summary>
/// Immutable snapshot of one Era-numbered exploration command pill (<c>[100]</c>–<c>[400]</c>).
/// </summary>
public sealed record CommandButtonSnapshot(
    int Code,
    string CodeText,
    string ActionId,
    string Label,
    string SubLabel,
    string IconKey,
    bool Enabled,
    bool IsDuelPrimary,
    string AccentHex,
    bool ShowInRadial);

/// <summary>
/// Categorized tab containing 12 themed Era/OCG exploration commands (日常互动 / 决斗竞技 / 探索移动 / 卡店与卡灵 / 常用).
/// </summary>
public sealed record CommandCategorySnapshot(
    string Key,
    string Label,
    string IconKey,
    string AccentHex,
    IReadOnlyList<CommandButtonSnapshot> Commands);

/// <summary>
/// Immutable snapshot of one location node inside the District Room Node-Graph Minimap (supports arbitrary N nodes &amp; Fog of War).
/// </summary>
public sealed record MinimapCellSnapshot(
    int GridX,
    int GridY,
    bool Exists,
    string RoomId,
    string RoomName,
    string MarkerGlyph,
    bool IsVisited,
    bool IsRevealed,
    bool IsCurrent,
    bool IsAdjacent,
    int NpcCount,
    bool HasIncident,
    bool IsUrgentIncident,
    string IncidentShortLabel,
    string AccentHex,
    float NodeX = 0.5f,
    float NodeY = 0.5f,
    IReadOnlyList<string>? ConnectedRoomIds = null);

/// <summary>
/// Immutable snapshot of one Open-World City node (authored in <c>data/world/**/*.erc</c> or added by Mods).
/// </summary>
public sealed record OpenWorldCitySnapshot(
    string CityId,
    string Name,
    string Subtitle,
    string RegionTag,
    string AccentHex,
    string IconKey,
    bool IsCurrent,
    int DistrictCount,
    int NpcCount,
    int IncidentCount,
    int TravelMinutes,
    string Description,
    float NodeX = 0.5f,
    float NodeY = 0.5f,
    IReadOnlyList<string>? ConnectedCityIds = null,
    int GridX = 1,
    int GridY = 1);

/// <summary>
/// Immutable snapshot of one sector inside the GoRogue-generated 3×3 Nine-Grid (九宫格) Overworld Map.
/// </summary>
public sealed record TransitDistrictSnapshot(
    string DistrictId,
    string Name,
    string Subtitle,
    string AccentHex,
    float NodeX,
    float NodeY,
    string EntryRoomId,
    bool IsCurrent,
    bool IsConnected,
    int NpcCount,
    int IncidentCount,
    IReadOnlyList<string> ConnectedDistrictIds,
    int GridX = 1,
    int GridY = 1,
    bool LinkNorth = false,
    bool LinkSouth = false,
    bool LinkEast = false,
    bool LinkWest = false,
    int AStarHops = 0,
    int TransitMinutes = 0,
    string BiomeTag = "",
    string BiomeAccentHex = "#38BDF8",
    bool IsDiscovered = true,
    int VisitedRooms = 0,
    int TotalRooms = 5,
    string MicroGridMask = "010111010",
    string CityId = "city_starlight",
    string BackgroundKey = "");

/// <summary>
/// Immutable snapshot of one structured narrative log entry in the Exploration Narrative Feed.
/// </summary>
public sealed record ExplorationLogEntrySnapshot(
    int Seq,
    string Kind,
    string Timestamp,
    string SpeakerId,
    string SpeakerName,
    string AccentHex,
    int Favorability,
    string Text,
    string HighlightQuote,
    string TagLabel);

/// <summary>
/// Immutable snapshot of an active city dispatch / storyteller event bound to a concrete room.
/// </summary>
public sealed record ExplorationIncidentSnapshot(
    string IncidentId,
    string Title,
    string ShortLabel,
    string Body,
    string Urgency,
    string AccentHex,
    string RoomId,
    string RoomName,
    string DistrictId,
    string DistrictName,
    bool IsInCurrentRoom,
    bool RequiresDuel,
    string OpponentName,
    string BotDeckId,
    int RewardDp,
    int RewardReputation,
    string RewardCardName,
    string RewardCardRarity,
    string ActionLabel);

/// <summary>
/// Immutable complete snapshot of the Roguelike Exploration + SLG Daily Life + Multi-Character Interaction UI.
/// Strictly omits Duel LP (never displayed during daily exploration).
/// </summary>
public sealed record ExplorationUiSnapshot(
    int Revision,
    int Day,
    string Weekday,
    string ClockText,
    string TimeSlotLabel,
    float DayCycleRatio,
    string WeatherLabel,
    string WeatherIconKey,
    bool IsNight,
    string PlayerName,
    string PlayerGenderLabel,
    int Stamina,
    int MaxStamina,
    int Spirit,
    int MaxSpirit,
    int Mood,
    int DpCoins,
    int Reputation,
    bool ShopIsOpen,
    int ShopCustomerCount,
    int DuelsWon,
    int DuelsPlayed,
    string DistrictId,
    string DistrictName,
    string DistrictSubtitle,
    string DistrictAccentHex,
    string RoomId,
    string RoomName,
    string RoomDescription,
    int GridX,
    int GridY,
    bool CanSleepHere,
    bool HasShopHere,
    bool IsGroupInteractionMode,
    string SelectedTargetId,
    int PartyCount,
    int MaxPartySize,
    string StorytellerId,
    string StorytellerName,
    string StorytellerShortLabel,
    int ResonanceBuffSeconds,
    TargetNpcSnapshot? FocusedTarget,
    TargetNpcSnapshot? LeadCompanion,
    IReadOnlyList<TargetNpcSnapshot> PresentNpcs,
    IReadOnlyList<TargetNpcSnapshot> PartyCompanions,
    IReadOnlyList<CommandButtonSnapshot> Commands,
    IReadOnlyList<CommandButtonSnapshot> RadialCommands,
    IReadOnlyList<MinimapCellSnapshot> MinimapCells,
    IReadOnlyList<TransitDistrictSnapshot> TransitDistricts,
    IReadOnlyList<ExplorationLogEntrySnapshot> NarrativeLogs,
    IReadOnlyList<ExplorationIncidentSnapshot> Incidents,
    string LastStatusMessage,
    IReadOnlyList<TargetNpcSnapshot>? SpiritRoster = null,
    IReadOnlyList<TargetNpcSnapshot>? AllRosterNpcs = null,
    int UnlockedSpiritCount = 0,
    int TotalSpiritCount = 0,
    int ShopStaffCount = 0,
    IReadOnlyList<CommandCategorySnapshot>? CommandCategories = null,
    int OverworldSeed = 0,
    string CurrentCityId = "city_starlight",
    string CurrentCityName = "星辉主城",
    string CurrentCityRegion = "中央星轨环带",
    IReadOnlyList<OpenWorldCitySnapshot>? Cities = null,
    IReadOnlyList<TransitDistrictSnapshot>? AllCityTransitDistricts = null,
    string ActiveDeckName = "Ego · 自我共鸣构筑",
    string DuelistRankTitle = "星辉决斗新星",
    IReadOnlyList<string>? PlayerTalents = null,
    int VisitedRoomCount = 1,
    int TotalRoomCount = 45,
    IReadOnlyList<string>? PlayerKeyItems = null,
    IReadOnlyList<string>? PlayerOutfitTags = null,
    string PlayerPortraitId = "",
    string ActiveCgId = "",
    string ActiveCgTitle = "",
    string ActiveCgCaption = "",
    string ActiveCgImagePath = "",
    int UnlockedCgCount = 0,
    int TotalCgCount = 0,
    IReadOnlyList<string>? InteractionMemberIds = null);

/// <summary>
/// Pure C# duel handoff descriptor emitted when an exploration command launches a 1v1 or 2v2 YGOProSharp duel.
/// </summary>
public sealed record PendingExplorationDuelLaunch(
    string ModeKey,
    string OpponentName,
    string BotDeckId,
    string PartnerName,
    string PartnerDeckId,
    string Opp2DeckId,
    string NpcId,
    string PartnerNpcId,
    string IncidentId,
    string ShopCustomerId,
    string WagerKind = "friendly",
    string DungeonNodeId = "");

/// <summary>
/// Immutable result of executing an exploration interaction or numbered command.
/// </summary>
public sealed record ExplorationActionOutcome(
    bool Success,
    string Message,
    ExplorationUiSnapshot Snapshot,
    PendingExplorationDuelLaunch? DuelLaunch = null,
    string OpenPanelKey = "");
