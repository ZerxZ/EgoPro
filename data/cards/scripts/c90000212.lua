-- c90000212: Ego·星辉苏生回路 — ①：以自己墓地1只怪兽为对象才能发动。那只怪兽在自己场上特殊召唤。
local s = {}
function c90000212.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x200)
    e1:SetType(0x0010)
    e1:SetProperty(0x0010)
    e1:SetCode(1002)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.flt(c, e, tp) return c:IsCanBeSpecialSummoned(e, 0, tp, false, false) end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
    if chkc then return chkc:IsLocation(0x10) and chkc:IsControler(tp) and s.flt(chkc, e, tp) end
    if chk == 0 then return Duel.GetLocationCount(tp, 0x04) > 0 and Duel.IsExistingTarget(s.flt, tp, 0x10, 0, 1, nil, e, tp) end
    local g = Duel.SelectTarget(tp, s.flt, tp, 0x10, 0, 1, 1, nil, e, tp)
    Duel.SetOperationInfo(0, 0x200, g, 1, 0, 0)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    local tc = Duel.GetFirstTarget()
    if tc and tc:IsRelateToEffect(e) then
        Duel.SpecialSummon(tc, 0, tp, tp, false, false, 0x5)
    end
end
