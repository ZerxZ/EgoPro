-- c90000310: 机神紧急护盾 · 过载防壁
local s = {}
function c90000310.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x4000)
    e1:SetType(0x0010)
    e1:SetCode(1110)
    e1:SetCondition(s.cond)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.cond(e, tp, eg, ep, ev, re, r, rp)
    return tp ~= Duel.GetTurnPlayer()
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    if Duel.NegateAttack() then
        Duel.Damage(1 - tp, 700, 0x40)
    end
end
