-- @egopro base deploy
-- 星咏魔女 · 绯月剑舞形态
local id = 90000315
function c90000315.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000316) end,true))
end
