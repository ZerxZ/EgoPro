-- @egopro base deploy
-- 星钢合体指令 · 全域武装
local id = 90000309
function c90000309.initial_effect(c)
    s.play(c,id,s.find(function(tc) return tc:IsSetCard(0x0e61) and tc:IsType(TUNER) and tc:GetLevel()<=4 end,false))
end
