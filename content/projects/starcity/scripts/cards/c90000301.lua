-- @egopro base deploy
-- 星钢机师 · 素体核心
local id = 90000301
function c90000301.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000302) end,true))
end
