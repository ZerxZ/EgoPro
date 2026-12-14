-- @egopro base utility
-- 宙隙时龙 · 未来观测形态
local id = 90000328
function c90000328.initial_effect(c)
    local vision=s.refill(1,0,0)
    vision.condition=function(e) return e:GetHandler():IsReason(0x40000) end
    s.bind(c,id,SINGLE + TRIGGER,1014,nil,vision)
end
