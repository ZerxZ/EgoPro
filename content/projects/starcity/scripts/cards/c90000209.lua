-- @egopro base utility
-- Ego·箱庭展开
local id = 90000209
function c90000209.initial_effect(c)
    local expand=s.refill(2,0,0)
    expand.cost=s.pay(600)
    s.play(c,id,expand)
end
