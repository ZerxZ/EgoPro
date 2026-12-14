-- @egopro base deploy
-- 星钢机甲 · 苍穹疾风形态
local id = 90000304
function c90000304.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000303) end,true))
end
