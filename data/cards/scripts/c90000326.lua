-- c90000326: 宙隙时龙 · 过去回溯形态
local s = {}
function c90000326.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x8000)
    e1:SetType(0x0001 + 0x0080)
    e1:SetProperty(0x10000)
    e1:SetCode(1100)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return true end
    Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 900)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    Duel.Recover(tp, 900, 0x40)
end
