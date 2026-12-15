using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>还原本次 WindBot 回答中的场上卡。无法完整描述所有选项时，改由玩家自行作答。</summary>
internal static class PartnerSelection
{
    public static ImmutableArray<int> Resolve(GameMessage message, PlayerPrompt prompt, ReadOnlySpan<byte> response)
    {
        string kind = (message, prompt.Type) switch
        {
            (GameMessage.SelectCard, "select_card") => "card",
            (GameMessage.SelectTribute, "select_tribute") => "tribute_card",
            (GameMessage.SelectSum, "select_sum") when prompt.Sum != null => "sum_card",
            _ => ""
        };
        if (kind.Length == 0 || response.Length is < 2 or > 64 || response[0] != response.Length - 1) return [];

        // 固定素材由核心持有。AgentBridge 提交时会重新写入这些占位，不能当作第 0 项。
        int locked = prompt.Sum?.Fixed.Length ?? 0;
        if (locked >= response[0] || response.Slice(1, locked).ContainsAnyExcept((byte)0)) return [];
        var proposed = response[(1 + locked)..];
        if (proposed.Length > prompt.Max || !prompt.Multi && proposed.Length > 1) return [];
        var picks = ImmutableArray.CreateBuilder<int>(proposed.Length);
        HashSet<(string Zone, int Slot)> positions = [];
        int weight = 0;
        foreach (byte id in proposed)
        {
            if (id >= prompt.Choices.Length) return [];
            var card = prompt.Choices[id];
            if (card.Index != id || card.Kind != kind || card.Code <= 0 || card.Side != "A" ||
                card.Zone is not ("MonsterZone" or "SpellZone") || card.Slot < 0 ||
                card.Slot >= (card.Zone == "MonsterZone" ? 7 : 8) || !positions.Add((card.Zone, card.Slot)))
                return [];
            weight += kind == "tribute_card" ? card.Value : 1;
            picks.Add(id);
        }
        if (weight < prompt.Min) return [];
        var result = picks.MoveToImmutable();
        return prompt.Sum == null || prompt.AnalyzeSum(result).CanSubmit ? result : [];
    }
}
