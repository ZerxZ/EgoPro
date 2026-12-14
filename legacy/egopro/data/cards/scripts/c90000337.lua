-- @egopro base deploy
-- 空白契约卡 · 特异点未定原胚
local id = 90000337
function c90000337.initial_effect(c)
    s.extend(c,id,function(e,tp) return Duel.GetFieldGroupCount(tp,MZONE,0)==0 end)
end
