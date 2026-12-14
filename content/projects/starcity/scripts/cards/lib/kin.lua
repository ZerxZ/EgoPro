-- 附加卡名永远保留原始卡号，区别于改名或无效时会消失的场上效果。
function s.alias(c,code)
    local e=Effect.CreateEffect(c)
    e:SetType(SINGLE)
    e:SetCode(113) -- EFFECT_ADD_CODE
    e:SetProperty(0x40000 + 0x400)
    e:SetValue(code)
    c:RegisterEffect(e)
end

function s.present(tp,id)
    return Duel.IsExistingMatchingCard(function(tc)
        return tc:IsFaceup() and tc:GetOriginalCode()==id
    end,tp,MZONE,0,1,nil)
end

function s.passive(c,number,code,value,condition)
    local e=Effect.CreateEffect(c)
    e:SetDescription(c:GetOriginalCode()*16+number-1)
    e:SetType(SINGLE)
    e:SetProperty(0x20000) -- EFFECT_FLAG_SINGLE_RANGE
    e:SetRange(MZONE)
    e:SetCode(code)
    e:SetValue(value)
    if condition then e:SetCondition(condition) end
    c:RegisterEffect(e)
end
