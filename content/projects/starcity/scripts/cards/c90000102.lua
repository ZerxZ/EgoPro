-- @egopro base deploy target
-- 苍雷战骑 雷欧
local id = 90000102
function c90000102.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.weaken(600)))
end
