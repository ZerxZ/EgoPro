-- c90000305: 星钢合体巨神 · 黎明裁决者
local s = {}
function c90000305.initial_effect(c)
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
            e1:SetValue(700)
            e1:SetReset(0x1fe0000 + 0x00400000)
            c:RegisterEffect(e1)
        end
    end
end
