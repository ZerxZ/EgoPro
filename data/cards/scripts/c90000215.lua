-- c90000215: Ego·共鸣反击波 — ①：自己回复1200基本分，那之后自己从卡组抽1张。
local s = {}
function c90000215.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x8000 + 0x100)
    e1:SetType(0x0010)
    e1:SetCode(1002)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 1200)
    Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    if Duel.Recover(tp, 1200, 0x40) > 0 then
        Duel.Draw(tp, 1, 0x40)
    end
end
