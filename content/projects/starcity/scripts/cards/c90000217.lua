-- @egopro base pair link utility
-- Ego·双轨巡隼
local id = 90000217
function c90000217.initial_effect(c)
    s.link_pair(c,function(tc) return tc:GetLevel()==4 end)
    local draw = s.refill(1,0,0)
    draw.condition = function(e) return e:GetHandler():IsSummonType(s.LINK_SUMMON) end
    s.arrive(c,id,draw)
end
