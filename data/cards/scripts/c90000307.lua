-- c90000307: 星钢必杀 · 苍穹爆裂斩
local s = {}
function c90000307.initial_effect(c)
    local e1 = Effect.CreateEffect(c)
    e1:SetCategory(0x1 + 0x4000)
    e1:SetType(0x0010)
    e1:SetProperty(0x0010)
    e1:SetCode(1002)
    e1:SetTarget(s.tg)
    e1:SetOperation(s.op)
    c:RegisterEffect(e1)
end
function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
    if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(1 - tp) and chkc:IsFaceup() end
    if chk == 0 then return Duel.IsExistingTarget(Card.IsFaceup, tp, 0, 0x04, 1, nil) end
    local g = Duel.SelectTarget(tp, Card.IsFaceup, tp, 0, 0x04, 1, 1, nil)
    Duel.SetOperationInfo(0, 0x1, g, 1, 0, 0)
end
function s.op(e, tp, eg, ep, ev, re, r, rp)
    local tc = Duel.GetFirstTarget()
    if tc and tc:IsRelateToEffect(e) then
        if Duel.Destroy(tc, 0x40) > 0 then
            Duel.Damage(1 - tp, 500, 0x40)
        end
    end
end
