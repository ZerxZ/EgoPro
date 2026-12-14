-- 从手牌起动的展开、从卡组调度与苏生。
function s.extend(c,id,condition)
    local a = {category=SPECIAL,condition=condition}
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk)
        local tc=e:GetHandler()
        if chk == 0 then return Duel.GetLocationCount(tp,MZONE)>0 and tc:IsCanBeSpecialSummoned(e,0,tp,false,false) end
        Duel.SetOperationInfo(0,SPECIAL,tc,1,tp,HAND)
    end
    function a.resolve(e,tp)
        local tc=e:GetHandler()
        if tc:IsRelateToEffect(e) and Duel.GetLocationCount(tp,MZONE)>0 then
            Duel.SpecialSummon(tc,0,tp,tp,false,false,FACEUP)
        end
    end
    s.bind(c,id,IGNITION,nil,HAND,a)
end

function s.ally(e,tp)
    return Duel.IsExistingMatchingCard(Card.IsFaceup,tp,MZONE,0,1,nil)
end

function s.find(filter,summon)
    local a = {category=summon and SPECIAL or SEARCH + TOHAND}
    local function valid(c,e,tp)
        if not filter(c) then return false end
        if summon then return c:IsCanBeSpecialSummoned(e,0,tp,false,false) end
        return c:IsAbleToHand()
    end
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk)
        if chk == 0 then
            return (not summon or Duel.GetLocationCount(tp,MZONE)>0)
                and Duel.IsExistingMatchingCard(valid,tp,DECK,0,1,nil,e,tp)
        end
        Duel.SetOperationInfo(0,summon and SPECIAL or TOHAND,nil,1,tp,DECK)
    end
    function a.resolve(e,tp)
        if summon and Duel.GetLocationCount(tp,MZONE)<=0 then return end
        Duel.Hint(HINT_SELECT,tp,summon and 509 or 506)
        local g=Duel.SelectMatchingCard(tp,valid,tp,DECK,0,1,1,nil,e,tp)
        if g:GetCount() == 0 then return end
        if summon then
            Duel.SpecialSummon(g,0,tp,tp,false,false,DEFENSE)
        elseif Duel.SendtoHand(g,nil,EFFECT)>0 then
            Duel.ConfirmCards(1-tp,g)
        end
    end
    return a
end

function s.revive(limit)
    local a={category=SPECIAL,flags=TARGET}
    local function valid(c,e,tp)
        return (not limit or (c:GetLevel()>0 and c:GetLevel()<=limit))
            and c:IsCanBeSpecialSummoned(e,0,tp,false,false)
    end
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk,chkc)
        if chkc then return chkc:IsLocation(GRAVE) and chkc:IsControler(tp) and valid(chkc,e,tp) end
        if chk == 0 then return Duel.GetLocationCount(tp,MZONE)>0 and Duel.IsExistingTarget(valid,tp,GRAVE,0,1,nil,e,tp) end
        Duel.Hint(HINT_SELECT,tp,509)
        local g=Duel.SelectTarget(tp,valid,tp,GRAVE,0,1,1,nil,e,tp)
        Duel.SetOperationInfo(0,SPECIAL,g,1,tp,GRAVE)
    end
    function a.resolve(e,tp)
        local tc=Duel.GetFirstTarget()
        if tc and tc:IsRelateToEffect(e) and Duel.GetLocationCount(tp,MZONE)>0 then
            Duel.SpecialSummon(tc,0,tp,tp,false,false,FACEUP)
        end
    end
    return a
end
