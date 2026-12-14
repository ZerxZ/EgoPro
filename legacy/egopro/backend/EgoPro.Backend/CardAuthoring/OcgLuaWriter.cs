namespace EgoPro.Backend.CardAuthoring;

/// <summary>仅展开已验证的枚举和数字。标题、效果原文不拼接到 Lua。</summary>
internal static class OcgLuaWriter
{
    internal static string Generate(CardDefinition card)
    {
        string category = card.Draw ? "CATEGORY_DRAW" : "CATEGORY_RECOVER";
        string timing = card.Monster
            ? "e:SetType(EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O)\n    e:SetProperty(EFFECT_FLAG_DELAY)\n    e:SetCode(EVENT_SUMMON_SUCCESS)"
            : "e:SetType(EFFECT_TYPE_ACTIVATE)\n    e:SetCode(EVENT_FREE_CHAIN)";
        string limit = card.OncePerTurn ? "\n    e:SetCountLimit(1,id)" : "";
        string check = card.Draw ? $"Duel.IsPlayerCanDraw(tp,{card.Amount})" : "true";
        string action = card.Draw ? "Draw" : "Recover";
        return $$"""
            -- c{{card.Code}}.lua
            local s,id=GetID()
            function s.initial_effect(c)
                local e=Effect.CreateEffect(c)
                e:SetDescription(aux.Stringid(id,0))
                e:SetCategory({{category}})
                {{timing}}{{limit}}
                e:SetTarget(s.target)
                e:SetOperation(s.operation)
                c:RegisterEffect(e)
            end
            function s.target(e,tp,eg,ep,ev,re,r,rp,chk)
                if chk==0 then return {{check}} end
                Duel.SetOperationInfo(0,{{category}},nil,0,tp,{{card.Amount}})
            end
            function s.operation(e,tp,eg,ep,ev,re,r,rp)
                Duel.{{action}}(tp,{{card.Amount}},REASON_EFFECT)
            end
            """.ReplaceLineEndings("\n") + "\n";
    }
}
