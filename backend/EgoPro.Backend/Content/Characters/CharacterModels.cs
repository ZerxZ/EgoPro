using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 角色 / 卡灵档案定义（来自 <c>data/characters/**/*.erc</c> 的 <c>chara("id")</c> 块）。
/// 严格遵循四性别体系（<see cref="EraGender"/>），且可由外部 Mod 通过同名 <c>id</c> 增量覆盖扩展。
/// </summary>
public sealed record EraCharaDef(
    string Id,
    string Name,
    string ShortName,
    string Monogram,
    string Title,
    EraGender Gender,
    string AvatarKey,
    string AccentHex,
    string PreferredDeckId,
    string PreferredDeckName,
    string HomeCityId,
    string HomeDistrictId,
    string HomeRoomId,
    int StartFavor = 20,
    int StartMood = 78,
    bool IsCardSpirit = false,
    int LinkedCardCode = 0,
    string UnlockHint = "",
    string Personality = "",
    string Bio = "",
    IReadOnlyList<string>? Talents = null,
    string OutfitLabel = "",
    string KojoScript = "",
    string SourceFile = "")
{
    // 这些名字指向独立玩家和即时焦点，不能被外部角色表占用。
    public static bool IsReservedId(string id) =>
        string.Equals(id, "player", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(id, "self", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(id, "target", StringComparison.OrdinalIgnoreCase);

    // 静态档案和建档初值独立。读档、重载时不使用这些初值覆盖玩家进度。
    public string SpawnRoom { get; init; } = "";
    public int SignatureCard { get; init; }
    public int SpawnOrder { get; init; }
    public string Archetype { get; init; } = "";
    public int DuelDrive { get; init; } = 48;
    public int ShopCuriosity { get; init; } = 40;
    public string StartThought { get; init; } = "";
    public bool InitiallyUnlocked { get; init; }
    public bool InitiallyFavorite { get; init; }
    public int OpeningRank { get; init; }
    public bool ScriptOnly { get; init; }
}
