-- @egopro base target
-- Ego·规则仲裁
local id = 90000210
function c90000210.initial_effect(c)
    s.play(c,id,s.remove(DESTROY,0))
end
