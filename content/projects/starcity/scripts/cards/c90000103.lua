-- @egopro base deploy
-- 星光见习生 琥珀
local id = 90000103
function c90000103.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000101) end,false),true)
end
