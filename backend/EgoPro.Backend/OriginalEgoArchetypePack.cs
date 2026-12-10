using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 100% 原创「Ego（自我）」系列卡包加载门面（卡号段 90000201–90000215，零科乐美版权素材）。
/// 卡片属性与卡组均从 <c>data/cards/*.erc</c> 读取，卡片效果脚本全部外置于 <c>data/cards/scripts/c90000xxx.lua</c>。
/// </summary>
public static class OriginalEgoArchetypePack
{
    public const int EgoSetcode = 0x0E60;
    public const int EgoAceDragonCode = 90000208;

    public static IReadOnlyList<DiyCardEntry> Entries
    {
        get
        {
            EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
            return snap.Cards
                .Where(static c => c.Setcode == EgoSetcode || (c.Id >= 90000201 && c.Id <= 90000299))
                .Select(static c => c.ToDiyCardEntry())
                .ToList();
        }
    }

    public static YdkDeckData CreateEgoResonanceDeck(EraGameContentSnapshot? content = null) =>
        OriginalStarlightPack.CreateDeckFromContent("builtin:ego_resonance", "Ego_Resonance", EgoAceDragonCode, content);
}
