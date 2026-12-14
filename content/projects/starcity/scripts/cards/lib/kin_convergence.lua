-- ① 空场先行。② 寻找同系列其他怪兽。③ 搭档提供效果破坏抗性。
function s.register(c,id,first,second,series)
    s.extend(c,id,function(e,tp) return Duel.GetFieldGroupCount(tp,MZONE,0)==0 end)
    local search=s.find(function(tc)
        return tc:GetOriginalCode()~=id and tc:IsType(MONSTER) and tc:IsSetCard(series)
    end,false)
    s.arrive(c,id+1000000,s.numbered(2,search))
    s.passive(c,3,41,1,function(e)
        return s.present(e:GetHandlerPlayer(),first)
    end)
end
