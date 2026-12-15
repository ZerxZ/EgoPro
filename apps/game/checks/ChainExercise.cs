#if TOOLS || EGOPRO_CHAIN_TESTS
using EgoPro.Domain;

namespace EgoPro.Game.Checks;

/// <summary>原生测试和编辑器共用的独立牌库。仅在内存构造，卡号用于定位随包插画。</summary>
internal static class ChainExercise
{
    internal static (Dictionary<string, string> Files, Deck[] Decks) Create()
    {
        var files = new Dictionary<string, string>();
        Deck Recipe(string key, string name, int[] codes, string script)
        {
            for (int i = 0; i < codes.Length; i++)
            {
                int id = codes[i];
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("{name} · {i+1:D2}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type(0x20002)
                        set_effects([{(script.Length == 0 ? PassiveRules : Rules)}])
                    """;
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{script}\nend";
            }
            return new Deck(key, name, "", "", "", codes[0],
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }
        var player = Recipe("player", "连锁演练", [
            90000110, 90000209, 90000210, 90000211, 90000212, 90000307, 90000308,
            90000309, 90000319, 90000320, 90000321, 90000331, 90000332, 90000333
        ], Triggers);
        var passive = Recipe("passive", "演练对手", [
            .. Enumerable.Range(90000101, 9), .. Enumerable.Range(90000201, 5)
        ], "");
        return (files, [player, passive]);
    }

    private const string PassiveRules = "\"演练用卡，无可发动效果。\"";
    private const string Rules = """
        "此卡发动后，其余五个效果同时触发。","使连锁 2 的发动无效。","使连锁 3 的效果无效。","自己受到 300 点伤害。","自己受到 400 点伤害。","对方受到 8000 点伤害。"
        """;

    private const string Triggers = """
        local event=0x10000001
        local function register(index,kind,code,operation)
            local e=Effect.CreateEffect(c)
            e:SetDescription(c:GetOriginalCode()*16+index)
            e:SetType(kind)
            e:SetCode(code)
            e:SetOperation(operation)
            c:RegisterEffect(e)
        end
        register(0,16,1002,function(e,tp) Duel.RaiseSingleEvent(c,event,e,0x40,tp,tp,0) end)
        -- 同一张表侧永续魔法的 5 个必发诱发效果。依次选择末项，使第 2、3 环应有的伤害都不发生。
        register(1,0x201,event,function() Duel.NegateActivation(2) end)
        register(2,0x201,event,function() Duel.NegateEffect(3) end)
        register(3,0x201,event,function(e,tp) Duel.Damage(tp,300,0x40) end)
        register(4,0x201,event,function(e,tp) Duel.Damage(tp,400,0x40) end)
        register(5,0x201,event,function(e,tp) Duel.Damage(1-tp,8000,0x40) end)
        """;
}
#endif
