-- @egopro base target
-- Ego·箱庭封锁阵
local id = 90000214
function c90000214.initial_effect(c)
    s.play(c,id,s.remove(DESTROY,0,true))
end
