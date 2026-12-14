-- ① 与光属性同台。② 对方回合压低攻击力。③ 联动时从卡组叫出第三位。
function s.register(c,id,first,second)
    s.extend(c,id,function(e,tp)
        return Duel.IsExistingMatchingCard(function(tc)
            return tc:IsFaceup() and tc:IsAttribute(0x10)
        end,tp,MZONE,0,1,nil)
    end)
    local slow=s.weaken(1500)
    slow.condition=function(e,tp) return Duel.GetTurnPlayer()~=tp end
    s.once(c,id+1000000,s.numbered(2,slow))
    local join=s.find(function(tc) return tc:GetOriginalCode()==second end,true)
    join.condition=function(e,tp) return Duel.GetTurnPlayer()~=tp and s.present(tp,first) end
    s.once(c,id+2000000,s.numbered(3,join))
end
