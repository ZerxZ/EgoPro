-- @egopro base deploy
-- 疾风侦察机 隼影
local id = 90000106
function c90000106.initial_effect(c)
    s.extend(c,id,function(e,tp) return Duel.GetFieldGroupCount(tp,0,MZONE)>0 end)
end
