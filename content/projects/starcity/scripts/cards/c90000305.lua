-- @egopro base pair synchro utility target
-- 星钢合体巨神 · 黎明裁决者
local id = 90000305
function c90000305.initial_effect(c)
    s.synchro(c)
    s.arrive(c,id,s.refill(1,0,0))
    local weaken=s.weaken(1200)
    weaken.condition=function(e,tp) return Duel.GetTurnPlayer()~=tp end
    s.once(c,id+1000000,s.numbered(2,weaken))
end
