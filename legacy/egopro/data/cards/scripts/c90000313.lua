-- @egopro base deploy
-- 星咏少女 · 契约初响
local id = 90000313
function c90000313.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000314) end,true))
end
