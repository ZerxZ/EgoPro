-- @egopro base pair xyz target
-- 蚀月堕咏 · 镜面反噬体
local id = 90000318
function c90000318.initial_effect(c)
    s.xyz(c)
    s.once(c,id,s.detach(s.remove(TOHAND,0)))
end
