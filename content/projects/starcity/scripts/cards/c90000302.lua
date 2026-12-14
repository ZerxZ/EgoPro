-- @egopro base deploy
-- 星钢机甲 · 突击形态
local id = 90000302
function c90000302.initial_effect(c)
    local salvage=s.find(function(tc) return tc:IsCode(90000308) end,false)
    salvage.condition=function(e) return e:GetHandler():IsReason(0x80000) end
    s.bind(c,id,SINGLE + TRIGGER,1014,nil,salvage)
end
