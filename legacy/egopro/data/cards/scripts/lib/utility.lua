-- 可独立使用的资源、战斗与反击效果。
function s.refill(draw,heal,burn)
    local a = {category=(draw > 0 and DRAW or 0) + (heal > 0 and RECOVER or 0) + (burn > 0 and DAMAGE or 0)}
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk)
        if chk == 0 then return draw == 0 or Duel.IsPlayerCanDraw(tp,draw) end
        if heal > 0 then Duel.SetOperationInfo(0,RECOVER,nil,0,tp,heal) end
        if draw > 0 then Duel.SetOperationInfo(0,DRAW,nil,0,tp,draw) end
        if burn > 0 then Duel.SetOperationInfo(0,DAMAGE,nil,0,1-tp,burn) end
    end
    function a.resolve(e,tp)
        if heal > 0 and Duel.Recover(tp,heal,EFFECT) == 0 then return end
        if draw > 0 then Duel.Draw(tp,draw,EFFECT) end
        if burn > 0 then Duel.Damage(1-tp,burn,EFFECT) end
    end
    return a
end

function s.overdrive(value)
    local a = s.refill(1,0,0)
    a.category = DRAW + ATK
    function a.resolve(e,tp)
        local c = e:GetHandler()
        if Duel.Draw(tp,1,EFFECT) > 0 and c:IsRelateToEffect(e) then s.gain(c,c,value) end
    end
    return a
end

function s.intercept(c,id,heal,burn)
    local a = s.refill(0,heal,burn)
    function a.condition(e,tp)
        local attacker = Duel.GetAttacker()
        return attacker ~= nil and attacker:IsControler(1-tp)
    end
    local reward = a.resolve
    function a.resolve(e,tp)
        if Duel.NegateAttack() then reward(e,tp) end
    end
    s.bind(c,id,ACTIVATE,ANNOUNCE,nil,a)
end
