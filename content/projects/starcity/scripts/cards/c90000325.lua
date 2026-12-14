-- @egopro base deploy
-- 宙隙雏龙 · 时序观测体
local id = 90000325
function c90000325.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000331) end,false),true)
end
