-- @egopro base deploy
-- 星咏共鸣咏叹调
local id = 90000319
function c90000319.initial_effect(c)
    s.play(c,id,s.find(function(tc) return tc:IsSetCard(0x0e62) and tc:IsType(MONSTER) and tc:GetLevel()<=4 end,false))
end
