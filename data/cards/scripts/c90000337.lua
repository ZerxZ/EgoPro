-- c90000337: 空白契约卡 · 特异点未定原胚
local s = {}
function c90000337.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x8000 + 0x100)
    e1:SetType(0x0001 + 0x0080)
    e1:SetProperty(0x10000)
    e1:SetCode(1100)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 400)
    Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    Duel.Recover(tp, 400, 0x40)
    Duel.Draw(tp, 1, 0x40)
end
