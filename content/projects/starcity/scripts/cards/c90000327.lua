-- @egopro base deploy target
-- 宙隙时龙 · 现世斩界形态
local id = 90000327
function c90000327.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.weaken(700)))
end
