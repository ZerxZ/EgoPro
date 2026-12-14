-- @egopro base deploy utility
-- 星咏魔女 · 晨光咏唱形态
local id = 90000314
function c90000314.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.refill(0,500,0)))
end
