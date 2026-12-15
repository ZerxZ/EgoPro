#if TOOLS || EGOPRO_CHAIN_TESTS
using EgoPro.Domain;

namespace EgoPro.Game.Checks;

/// <summary>仅在演练房内注册两只同名场怪。插画按卡号复用，脚本和牌库不读取或覆盖正式卡包。</summary>
internal static class ControlExercise
{
    internal const int Monster = 90000303;

    internal static (Dictionary<string, string> Files, Deck[] Decks) Create() => PrepareField(
        "控制权演练", "双方场上各特殊召唤1只「演练机兵」。直到下个准备阶段结束时，获得对方那只怪兽的控制权。归还后，对方受到8000伤害。",
        Transfer, (Monster, "演练机兵", 1600, 2000, "同型机兵中，只有守备表示的一只会暂时换边。"));

    // 场面演练共用同一组起手魔法与无主动效果的对手。实际铺场由 OCG 在魔法处理时执行。
    internal static (Dictionary<string, string> Files, Deck[] Decks) PrepareField(
        string title, string instructions, string activation,
        params (int Code, string Name, int Attack, int Defense, string Text)[] monsters)
    {
        var files = new Dictionary<string, string>();
        foreach (var monster in monsters)
        {
            files[$"data/cards/{monster.Code}.erc"] = $"""
                card("c{monster.Code}")
                    set_id({monster.Code})
                    set_name("{monster.Name}")
                    set_print("TEST-{monster.Code}")
                    set_credit("EgoPro")
                    set_ot(4)
                    set_type(17)
                    set_level(4)
                    set_race(0x20)
                    set_attribute(0x10)
                    set_atk({monster.Attack})
                    set_def({monster.Defense})
                    set_effects(["{monster.Text}"])
                """;
            files[$"scripts/cards/c{monster.Code}.lua"] = $"function c{monster.Code}.initial_effect(c) end";
        }

        Deck Recipe(string key, string name, int[] codes, string rules, string script)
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
                        set_effects(["{rules}"])
                    """;
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{script}\nend";
            }
            return new Deck(key, name, "", "", "", codes[0],
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }

        // 任意起手都能完成演练，电脑没有可以发动的效果。
        var player = Recipe("player", title, [
            90000110, 90000209, 90000210, 90000211, 90000212, 90000307, 90000308,
            90000309, 90000319, 90000320, 90000321, 90000331, 90000332, 90000333
        ], instructions, activation);
        var passive = Recipe("passive", "演练对手", [
            .. Enumerable.Range(90000101, 9), .. Enumerable.Range(90000201, 5)
        ], "演练用卡，无可发动效果。", "");
        return (files, [player, passive]);
    }

    private static readonly string Transfer = $"""
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetOperation(function(e,tp)
            local own=Duel.CreateToken(tp,{Monster})
            local other=Duel.CreateToken(1-tp,{Monster})
            -- 攻击表示留在我方 1 号格。守备表示从对方 2 号格转到我方 3 号格。
            Duel.SpecialSummon(own,0,tp,tp,false,false,1,0x02)
            Duel.SpecialSummon(other,0,tp,1-tp,false,false,4,0x04)
            Duel.GetControl(other,tp,0x02,1,0x08)
            -- 让核心在准备阶段结束时自行归还。对方主要阶段开始后确认原实例的控制者。
            local finish=Effect.CreateEffect(c)
            finish:SetType(0x802)
            finish:SetCode(0x2004)
            finish:SetOperation(function()
                if Duel.GetTurnPlayer()==1-tp and other:IsControler(1-tp) then
                    Duel.Damage(1-tp,8000,0x40)
                end
            end)
            Duel.RegisterEffect(finish,tp)
        end)
        c:RegisterEffect(e)
        """;
}
#endif
