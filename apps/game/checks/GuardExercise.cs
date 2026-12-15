#if TOOLS || EGOPRO_CHAIN_TESTS
using EgoPro.Domain;

namespace EgoPro.Game.Checks;

/// <summary>仅在编辑器演练和原生测试中使用。三个独立卡池按卡号借用已有插画。</summary>
internal static class GuardExercise
{
    internal static (Dictionary<string, string> Files, Deck[] Decks) Create()
    {
        var files = new Dictionary<string, string>();
        Deck Recipe(string key, string name, int[] codes, bool active = false)
        {
            foreach (int id in codes)
            {
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("{name} · {id % 1000:D3}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type(2)
                        set_keeps_field(true)
                        set_activation_lp_half({(active ? "true" : "false")})
                        set_effects(["{(active ? Rules : "演练用卡，无可发动效果。")}"])
                    """;
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{(active ? Effect : "")}\nend";
            }
            return new Deck(key, name, "", "", "", codes[0],
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }

        var player = Recipe("player", "守望", [
            .. Enumerable.Range(90000101, 9), .. Enumerable.Range(90000201, 5)
        ]);
        var ally = Recipe("ally", "星辉共鸣", [
            90000110, 90000209, 90000210, 90000211, 90000212, 90000307, 90000308,
            90000309, 90000319, 90000320, 90000321, 90000331, 90000332, 90000333
        ], active: true);
        var passive = Recipe("passive", "演练对手", [
            .. Enumerable.Range(90000301, 6), .. Enumerable.Range(90000313, 6), 90000325, 90000326
        ]);
        return (files, [player, ally, passive]);
    }

    private const string Rules = "支付我方一半基本分才能发动。宣言6000、8000或10000，给予对方该数值的伤害。每回合只能发动1张。";
    // 全部 14 种通常魔法共用一次发动机会。即使起手不同，也要等下次换到 A2 才能再次支付。
    private const string Effect = """
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetCountLimit(1,90000110)
        e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
            local amount=math.floor(Duel.GetLP(tp)/2)
            if chk==0 then return Duel.CheckLPCost(tp,amount) end
            Duel.PayLPCost(tp,amount)
        end)
        e:SetOperation(function(e,tp)
            local amount=Duel.AnnounceNumber(tp,6000,8000,10000)
            Duel.Damage(1-tp,amount,0x40)
        end)
        c:RegisterEffect(e)
        """;
}
#endif
