-- c90000208: Ego·终焉箱庭龙 — ①：1回合1次，自己主要阶段才能发动。自己从卡组抽1张，这张卡的攻击力直到回合结束时上升500。
local s = {}
function c90000208.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x100 + 0x2000)
    e1:SetType(0x0040)
    e1:SetRange(0x04)
    e1:SetCountLimit(1)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
    if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
    Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    if Duel.Draw(tp, 1, 0x40) > 0 then
        local c = e:GetHandler()
        if c:IsRelateToEffect(e) and c:IsFaceup() then
            local e1 = Effect.CreateEffect(c)
            e1:SetType(0x0001)
            e1:SetCode(100)
            e1:SetValue(500)
            e1:SetReset(0x1fe0000 + 0x00400000)
            c:RegisterEffect(e1)
        end
    end
end
