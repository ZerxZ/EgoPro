-- @egopro base deploy
-- Ego·方晶构筑师
local id = 90000202
function c90000202.initial_effect(c)
    s.enter(c,id,s.find(function(tc) return tc:IsCode(90000212) end,false),true)
end
