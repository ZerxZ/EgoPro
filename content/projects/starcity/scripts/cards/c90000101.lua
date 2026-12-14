-- @egopro base deploy
-- 星光魔导士 艾莉娅
local id = 90000101
function c90000101.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.find(function(tc) return tc:IsCode(90000109) end,false)))
end
