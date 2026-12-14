-- @egopro base deploy
-- 星光司书 鸢尾
local id = 90000104
function c90000104.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000109) end,false),true)
end
