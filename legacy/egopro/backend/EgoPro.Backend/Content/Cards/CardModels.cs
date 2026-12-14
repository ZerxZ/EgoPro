using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 原创 / Mod 卡片定义（来自 <c>data/cards/**/*.erc</c> 的 <c>card("id")</c> 块）。
/// 遵循 AGENTS.md 第 3.5 节：全部怪兽卡片默认性别为 <see cref="EraGender.Genderless"/>。
/// </summary>
public sealed record EraCardDef(
    int Id,
    int Ot,
    long Setcode,
    int Type,
    int Level,
    int Race,
    int Attribute,
    int Attack,
    int Defense,
    string Name,
    string Desc,
    EraGender Gender = EraGender.Genderless,
    string EffectScriptFile = "",
    string SourceFile = "")
{
    public DiyCardEntry ToDiyCardEntry() => new()
    {
        Id = Id,
        Ot = Ot,
        Setcode = Setcode,
        Type = Type,
        Level = Level,
        Race = Race,
        Attribute = Attribute,
        Attack = Attack,
        Defense = Defense,
        Name = Name,
        Desc = Desc,
    };
}

/// <summary>
/// 初始构筑 / 预设卡组定义（来自 <c>data/cards/**/*.erc</c> 的 <c>deck("id")</c> 块）。
/// </summary>
public sealed record EraStarterDeckDef(
    string Id,
    string Title,
    string ShortTag,
    string Description,
    int BonusStartDp,
    string AccentHex,
    IReadOnlyList<int> MainCardCodes,
    IReadOnlyList<int> ExtraCardCodes,
    IReadOnlyList<int> SideCardCodes,
    string SourceFile = "");
