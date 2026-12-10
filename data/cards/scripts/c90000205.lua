-- c90000205: Ego·共鸣调律者 — ①：这张卡召唤成功时，以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力直到回合结束时上升600。
local s = {}
function c90000205.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x2000)
    e1:SetType(0x0001 + 0x0080)
    e1:SetProperty(0x0010 + 0x10000)
    e1:SetCode(1100)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.flt(c) return c:IsFaceup() end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
    if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(tp) and s.flt(chkc) end
    if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0x04, 0, 1, nil) end
    Duel.SelectTarget(tp, s.flt, tp, 0x04, 0, 1, 1, nil)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    local tc = Duel.GetFirstTarget()
    if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
        local e1 = Effect.CreateEffect(e:GetHandler())
        e1:SetType(0x0001)
        e1:SetCode(100)
        e1:SetValue(600)
        e1:SetReset(0x1fe0000 + 0x00400000)
        tc:RegisterEffect(e1)
    end
end
