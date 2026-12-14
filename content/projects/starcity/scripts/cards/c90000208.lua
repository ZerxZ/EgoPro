-- @egopro base deploy utility
-- Ego·终焉箱庭龙
local id = 90000208
function c90000208.initial_effect(c)
    s.extend(c,id,function(e,tp) return Duel.IsExistingMatchingCard(Card.IsType,tp,GRAVE,0,3,nil,MONSTER) end)
    s.ignition(c,id+1000000,s.numbered(2,s.overdrive(400)))
end
