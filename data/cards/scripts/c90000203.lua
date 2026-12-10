-- c90000203: Ego·箱庭守望者 — ①：这张卡召唤成功时才能发动。给与对方500伤害。
local s = {}
function c90000203.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x4000)
    e1:SetType(0x0001 + 0x0080)
    e1:SetProperty(0x10000)
    e1:SetCode(1100)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return true end
    Duel.SetOperationInfo(0, 0x4000, nil, 0, 1 - tp, 500)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    Duel.Damage(1 - tp, 500, 0x40)
end
