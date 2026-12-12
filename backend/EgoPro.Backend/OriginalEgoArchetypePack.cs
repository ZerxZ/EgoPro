using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 100% 原创「Ego（自我）」及多变形态原创三本家卡包加载门面（卡号段 90000201–90000340，零科乐美版权素材）。
/// 卡片属性与卡组均从 <c>data/cards/**/*.erc</c> 读取，卡片效果脚本全部外置于 <c>data/cards/scripts/c90000xxx.lua</c>。
/// </summary>
public static class OriginalEgoArchetypePack
{
    public const int EgoSetcode = 0x0E60;
    public const int AstralMechaSetcode = 0x0E61;
    public const int LyraMagicaSetcode = 0x0E62;
    public const int ChronoDragonSetcode = 0x0E63;

    public const int EgoAceDragonCode = 90000208;
    public const int AstralMechaAceCode = 90000305;
    public const int LyraMagicaAceCode = 90000317;
    public const int ChronoDragonAceCode = 90000329;

    public static IReadOnlyList<DiyCardEntry> Entries
    {
        get
        {
            EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
            return snap.Cards
                .Where(static c => c.Id >= 90000201 && c.Id <= 90000215)
                .Select(static c => c.ToDiyCardEntry())
                .ToList();
        }
    }

    public static IReadOnlyList<DiyCardEntry> TriadEntries
    {
        get
        {
            EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
            return snap.Cards
                .Where(static c =>
                    c.Setcode == AstralMechaSetcode ||
                    c.Setcode == LyraMagicaSetcode ||
                    c.Setcode == ChronoDragonSetcode ||
                    (c.Id >= 90000301 && c.Id <= 90000399))
                .Select(static c => c.ToDiyCardEntry())
                .ToList();
        }
    }

    public static YdkDeckData CreateEgoResonanceDeck(EraGameContentSnapshot? content = null) =>
        OriginalStarlightPack.CreateDeckFromContent("builtin:ego_resonance", "Ego_Resonance", EgoAceDragonCode, content);

    public static YdkDeckData CreateAstralMechaDeck(EraGameContentSnapshot? content = null) =>
        OriginalStarlightPack.CreateDeckFromContent("builtin:astral_mecha", "Astral_Mecha", AstralMechaAceCode, content);

    public static YdkDeckData CreateLyraMagicaDeck(EraGameContentSnapshot? content = null) =>
        OriginalStarlightPack.CreateDeckFromContent("builtin:lyra_magica", "Lyra_Magica", LyraMagicaAceCode, content);

    public static YdkDeckData CreateChronoDragonDeck(EraGameContentSnapshot? content = null) =>
        OriginalStarlightPack.CreateDeckFromContent("builtin:chrono_dragon", "Chrono_Dragon", ChronoDragonAceCode, content);
}
