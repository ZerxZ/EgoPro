-- 指定一张表侧怪兽。发动时确定对象，连锁处理时重新检查关联。
local function faceup(ours,category,hint,resolve,filter)
    filter = filter or Card.IsFaceup
    local a = {flags=TARGET,category=category}
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk,chkc)
        local side = ours and tp or 1-tp
        if chkc then return chkc:IsLocation(MZONE) and chkc:IsControler(side) and filter(chkc) end
        local mine,theirs = ours and MZONE or 0, ours and 0 or MZONE
        if chk == 0 then return Duel.IsExistingTarget(filter,tp,mine,theirs,1,nil) end
        Duel.Hint(HINT_SELECT,tp,hint)
        local g = Duel.SelectTarget(tp,filter,tp,mine,theirs,1,1,nil)
        Duel.SetOperationInfo(0,category,g,1,0,0)
    end
    function a.resolve(e,tp)
        local tc = Duel.GetFirstTarget()
        if tc and tc:IsRelateToEffect(e) then resolve(tc,e,tp) end
    end
    return a
end

function s.boost(value,combat)
    local a = faceup(true,ATK,514,function(tc,e) s.gain(tc,e:GetHandler(),value) end)
    if combat then a.flags = TARGET + STEP end
    return a
end

function s.remove(category,burn,attack_only)
    local filter = attack_only and function(c) return c:IsPosition(ATTACK) end or Card.IsFaceup
    local a = faceup(false,category,category == DESTROY and 502 or (category == BANISH and 503 or 505),function(tc,e,tp)
        local moved
        if category == BANISH then moved = Duel.Remove(tc,FACEUP,EFFECT)
        elseif category == TOHAND then moved = Duel.SendtoHand(tc,nil,EFFECT)
        else moved = Duel.Destroy(tc,EFFECT) end
        if moved > 0 and burn > 0 then Duel.Damage(1-tp,burn,EFFECT) end
    end,filter)
    if burn > 0 then
        a.category = category + DAMAGE
        local choose = a.target
        function a.target(e,tp,eg,ep,ev,re,r,rp,chk,chkc)
            local ok = choose(e,tp,eg,ep,ev,re,r,rp,chk,chkc)
            if chk ~= 0 and not chkc then Duel.SetOperationInfo(0,DAMAGE,nil,0,1-tp,burn) end
            return ok
        end
    end
    return a
end

function s.weaken(value)
    return faceup(false,ATK,514,function(tc,e) s.gain(tc,e:GetHandler(),-value) end)
end
