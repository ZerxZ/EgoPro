-- c90000317: 星咏圣歌姬 · 终焉共鸣体
local s = {}
function c90000317.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x8000 + 0x100)
    e1:SetType(0x0040)
    e1:SetRange(0x04)
    e1:SetCountLimit(1)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 800)
    Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    Duel.Recover(tp, 800, 0x40)
    Duel.Draw(tp, 1, 0x40)
end
