-- c90000109: 星光咖啡特调 — ①：自己回复1000基本分，那之后自己从卡组抽1张。
local s, id = {}, 90000109
function c90000109.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x8000 + 0x100) -- CATEGORY_RECOVER + CATEGORY_DRAW
    e1:SetType(0x0010)             -- EFFECT_TYPE_ACTIVATE
    e1:SetCode(1002)               -- EVENT_FREE_CHAIN
    e1:SetTarget(s.target)
    e1:SetOperation(s.activate)
    c:RegisterEffect(e1)
end
function s.target(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 1000)
    Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
end
function s.activate(e, tp, eg, ep, ev, re, r, rp)
    if Duel.Recover(tp, 1000, 0x40) > 0 then
        Duel.Draw(tp, 1, 0x40)
    end
end
