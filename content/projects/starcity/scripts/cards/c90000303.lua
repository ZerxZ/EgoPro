-- @egopro base deploy utility
-- 星钢机甲 · 重炮形态
local id = 90000303
function c90000303.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.refill(0,0,400)))
end
