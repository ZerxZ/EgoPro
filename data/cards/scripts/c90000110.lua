-- c90000110: 棱镜增幅矩阵 — ①：以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力直到回合结束时上升700。
local s, id = {}, 90000110
function c90000110.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x2000)         -- CATEGORY_ATKCHANGE
    e1:SetType(0x0010)             -- EFFECT_TYPE_ACTIVATE
    e1:SetProperty(0x0010)         -- EFFECT_FLAG_CARD_TARGET
    e1:SetCode(1002)               -- EVENT_FREE_CHAIN
    e1:SetTarget(s.target)
    e1:SetOperation(s.activate)
    c:RegisterEffect(e1)
end
function s.filter(c)
    return c:IsFaceup()
end
function s.target(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
    if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(tp) and s.filter(chkc) end
    if chk == 0 then return Duel.IsExistingTarget(s.filter, tp, 0x04, 0, 1, nil) end
    Duel.Hint(3, tp, 511)
    Duel.SelectTarget(tp, s.filter, tp, 0x04, 0, 1, 1, nil)
end
function s.activate(e, tp, eg, ep, ev, re, r, rp)
    local tc = Duel.GetFirstTarget()
    if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
        local e1 = Effect.CreateEffect(e:GetHandler())
        e1:SetType(0x0001)         -- EFFECT_TYPE_SINGLE
        e1:SetCode(100)            -- EFFECT_UPDATE_ATTACK
        e1:SetValue(700)
        e1:SetReset(0x1fe0000 + 0x00400000)
        tc:RegisterEffect(e1)
    end
end
