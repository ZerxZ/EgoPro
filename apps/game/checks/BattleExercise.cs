#if TOOLS
using EgoPro.Domain;

namespace EgoPro.Game.Checks;

/// <summary>同名目标分居两侧。只有真实战斗能扣除 LP，发动卡仅负责演练阵形。</summary>
internal static class BattleExercise
{
    private const int Attacker = 90000301;
    private const int Defender = 90000303;

    internal static (Dictionary<string, string> Files, Deck[] Decks) Create() => ControlExercise.PrepareField(
        "战斗演练", "在自己场上特殊召唤3只「破阵龙」，在对方场上特殊召唤2只「演练机兵」。", Formation,
        (Attacker, "破阵龙", 3600, 1800, "三机齐射，贯穿防线。"),
        (Defender, "演练机兵", 1400, 1200, "分列于两翼的训练机兵。"));

    private static readonly string Formation = $$"""
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetOperation(function(e,tp)
            for _,zone in ipairs({2,4,8}) do
                Duel.SpecialSummonStep(Duel.CreateToken(tp,{{Attacker}}),0,tp,tp,false,false,1,zone)
            end
            for _,zone in ipairs({2,8}) do
                Duel.SpecialSummonStep(Duel.CreateToken(1-tp,{{Defender}}),0,tp,1-tp,false,false,1,zone)
            end
            Duel.SpecialSummonComplete()
        end)
        c:RegisterEffect(e)
        """;
}
#endif
