-- @egopro base deploy utility
-- Ego·星摆灵狐。怪兽效果为 ①，灵摆区的卡片发动单独编号。
local id = 90000216
function c90000216.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000209) end,false))
    s.play(c,id+1000000,s.numbered(2,s.refill(1,0,0)))
end
