-- ① 后攻展开。② 贯穿。③ 两位搭档同时在场时持续强化，离场即失去加成。
function s.register(c,id,first,second)
    s.extend(c,id,function(e,tp) return Duel.GetFieldGroupCount(tp,0,MZONE)>0 end)
    s.passive(c,2,203,1) -- EFFECT_PIERCE
    s.passive(c,3,100,1500,function(e)
        local tp=e:GetHandlerPlayer()
        return s.present(tp,first) and s.present(tp,second)
    end)
end
