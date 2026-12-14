-- @egopro base pair synchro target
-- 失控黑钢 · 噬星暴走体
local id = 90000306
function c90000306.initial_effect(c)
    s.synchro(c)
    local overload=s.remove(DESTROY,400)
    overload.cost=s.pay(600)
    s.arrive(c,id,overload)
end
