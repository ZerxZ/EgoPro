-- c90000213: Ego·逆转障壁 — ①：对方怪兽的攻击宣言时才能发动。那次攻击无效，给与对方600伤害。
local s = {}
function c90000213.initial_effect(c)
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
        Duel.Damage(1 - tp, 600, 0x40)
    end
end
